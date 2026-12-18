using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PipelineInspector.Core.Parsing
{
    /// <summary>Columns read and written by a classic workflow, a business rule or a calculated column definition.</summary>
    public class XamlAnalysis
    {
        /// <summary>Columns read on the primary table (conditions, GetEntityProperty).</summary>
        public HashSet<string> Reads { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Columns written per table by "Update record" steps / "Set value" actions.</summary>
        public Dictionary<string, HashSet<string>> Updates { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Tables where a record is created, with the columns set.</summary>
        public Dictionary<string, HashSet<string>> Creates { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Child workflows started by the workflow.</summary>
        public HashSet<Guid> ChildWorkflows { get; } = new HashSet<Guid>();

        /// <summary>Custom workflow activities used (type names).</summary>
        public HashSet<string> CustomActivities { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Business rules: SetAttributeValue / SetDefaultValue targets (written on the primary table).</summary>
        public HashSet<string> BusinessRuleSets { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool ParseFailed { get; set; }
    }

    /// <summary>
    /// Static reading of workflow XAML. Workflows and business rules use the same activities:
    /// GetEntityProperty (read), SetEntityProperty (assign a column of an entity variable), UpdateEntity / CreateEntity (persist).
    /// </summary>
    public static class WorkflowXamlParser
    {
        private static readonly Regex GuidRegex = new Regex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);
        private static readonly Regex InputEntityRegex = new Regex(@"InputEntities\(\s*""([^""]+)""\s*\)", RegexOptions.Compiled);

        public static XamlAnalysis Parse(string xaml, string primaryEntity)
        {
            var result = new XamlAnalysis();
            if (string.IsNullOrWhiteSpace(xaml)) return result;

            XDocument doc;
            try
            {
                doc = XDocument.Parse(xaml);
            }
            catch (Exception)
            {
                result.ParseFailed = true;
                return result;
            }

            // Variables assigned by SetEntityProperty: variable name → (entity, attributes).
            var pendingByVariable = new Dictionary<string, (string Entity, HashSet<string> Attributes)>(StringComparer.OrdinalIgnoreCase);

            foreach (var el in doc.Descendants())
            {
                var local = el.Name.LocalName;
                switch (local)
                {
                    case "GetEntityProperty":
                    {
                        var entity = Attr(el, "EntityName");
                        var attribute = Attr(el, "Attribute");
                        if (attribute != null && (entity == null || Same(entity, primaryEntity)) && IsPrimaryInput(Attr(el, "Entity")))
                            result.Reads.Add(attribute.ToLowerInvariant());
                        break;
                    }
                    case "SetEntityProperty":
                    {
                        var entity = Attr(el, "EntityName");
                        var attribute = Attr(el, "Attribute");
                        var variable = VariableName(Attr(el, "Entity"));
                        if (attribute == null || entity == null) break;
                        if (!pendingByVariable.TryGetValue(variable ?? entity, out var pending))
                        {
                            pending = (entity, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                            pendingByVariable[variable ?? entity] = pending;
                        }
                        pending.Attributes.Add(attribute.ToLowerInvariant());
                        break;
                    }
                    case "UpdateEntity":
                    case "CreateEntity":
                    {
                        var entity = Attr(el, "EntityName");
                        var variable = VariableName(Attr(el, "Entity"));
                        if (entity == null) break;
                        var target = local == "UpdateEntity" ? result.Updates : result.Creates;
                        if (!target.TryGetValue(entity, out var cols))
                            target[entity] = cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        if ((variable != null && pendingByVariable.TryGetValue(variable, out var pending))
                            || pendingByVariable.TryGetValue(entity, out pending))
                        {
                            cols.UnionWith(pending.Attributes);
                        }
                        break;
                    }
                    case "StartChildWorkflow":
                    {
                        var id = Attr(el, "WorkflowId");
                        var match = id == null ? null : GuidRegex.Match(id);
                        if (match != null && match.Success) result.ChildWorkflows.Add(Guid.Parse(match.Value));
                        break;
                    }
                    case "SetAttributeValue":
                    case "SetDefaultValue":
                    {
                        // Business rule "Set field value" / "Set default value".
                        var entity = Attr(el, "EntityName");
                        var attribute = Attr(el, "Attribute") ?? Attr(el, "AttributeName");
                        if (attribute != null && (entity == null || Same(entity, primaryEntity)))
                            result.BusinessRuleSets.Add(attribute.ToLowerInvariant());
                        break;
                    }
                    case "EvaluateCondition":
                    case "EvaluateExpression":
                    {
                        var attribute = Attr(el, "Attribute");
                        if (attribute != null) result.Reads.Add(attribute.ToLowerInvariant());
                        break;
                    }
                    default:
                        if (el.Name.NamespaceName.StartsWith("clr-namespace:", StringComparison.Ordinal)
                            && !el.Name.NamespaceName.Contains("clr-namespace:Microsoft.")
                            && !el.Name.NamespaceName.Contains("clr-namespace:System")
                            && char.IsUpper(local[0]) && !local.Contains("."))
                        {
                            result.CustomActivities.Add(el.Name.NamespaceName.Replace("clr-namespace:", "").Split(';')[0] + "." + local);
                        }
                        break;
                }
            }

            // Business rules write with SetEntityProperty on the primary entity without an UpdateEntity: the form/server applies them.
            if (result.BusinessRuleSets.Count == 0 && result.Updates.Count == 0)
            {
                foreach (var pending in pendingByVariable.Values.Where(p => Same(p.Entity, primaryEntity)))
                    result.BusinessRuleSets.UnionWith(pending.Attributes);
            }

            return result;
        }

        private static string Attr(XElement el, string name)
        {
            var a = el.Attributes().FirstOrDefault(x => x.Name.LocalName == name);
            if (a == null) return null;
            var v = a.Value.Trim();
            if (v.StartsWith("{x:Null}", StringComparison.Ordinal) || v.Length == 0) return null;
            if (v.StartsWith("[\"", StringComparison.Ordinal) && v.EndsWith("\"]", StringComparison.Ordinal)) v = v.Substring(2, v.Length - 4);
            return v;
        }

        /// <summary>Extracts the variable name from "[CreatedEntities(&quot;primaryEntity#Temp&quot;)]".</summary>
        private static string VariableName(string expression)
        {
            if (expression == null) return null;
            var m = Regex.Match(expression, @"\(\s*""([^""]+)""\s*\)");
            return m.Success ? m.Groups[1].Value : expression.Trim('[', ']');
        }

        private static bool IsPrimaryInput(string entityExpression)
        {
            if (entityExpression == null) return true;
            var m = InputEntityRegex.Match(entityExpression);
            return !m.Success || m.Groups[1].Value.StartsWith("primaryEntity", StringComparison.OrdinalIgnoreCase);
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}

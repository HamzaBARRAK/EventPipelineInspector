using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>Columns read and written by a classic workflow, a business rule or a calculated column definition.</summary>
    public class XamlAnalysis
    {
        /// <summary>Columns read on the primary table (conditions, GetEntityProperty).</summary>
        public HashSet<string> Reads { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Every write with the condition of its branch (null = always).</summary>
        public List<WriteGroup> WriteGroups { get; } = new List<WriteGroup>();

        /// <summary>Columns written per table by "Update record" steps (whatever the branch).</summary>
        public Dictionary<string, HashSet<string>> Updates { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Tables where a record is created, with the columns set.</summary>
        public Dictionary<string, HashSet<string>> Creates { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Child workflows started, with the condition of their branch.</summary>
        public List<(Guid Id, string Entity, ConditionNode Condition)> ChildWorkflowCalls { get; } = new List<(Guid, string, ConditionNode)>();

        public HashSet<Guid> ChildWorkflows => new HashSet<Guid>(ChildWorkflowCalls.Select(c => c.Id));

        /// <summary>Custom workflow activities used (type names), with the condition of their branch.</summary>
        public List<(string TypeName, ConditionNode Condition)> CustomActivityCalls { get; } = new List<(string, ConditionNode)>();

        public HashSet<string> CustomActivities => new HashSet<string>(CustomActivityCalls.Select(c => c.TypeName), StringComparer.OrdinalIgnoreCase);

        /// <summary>Business rules: SetAttributeValue / SetDefaultValue targets (written on the primary table).</summary>
        public HashSet<string> BusinessRuleSets { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool ParseFailed { get; set; }
    }

    /// <summary>
    /// Static reading of workflow XAML. Workflows and business rules use the same activities:
    /// GetEntityProperty (read), SetEntityProperty (assign a column of an entity variable), UpdateEntity / CreateEntity (persist),
    /// EvaluateCondition / EvaluateLogicalCondition (conditions) and ConditionBranch (Then / Else).
    /// </summary>
    public static class WorkflowXamlParser
    {
        private static readonly Regex GuidRegex = new Regex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);
        private static readonly Regex InputEntityRegex = new Regex(@"InputEntities\(\s*""([^""]+)""\s*\)", RegexOptions.Compiled);
        private static readonly Regex LiteralRegex = new Regex(@"""((?:[^""]|"""")*)""|(?<![\w.])(-?\d+(?:\.\d+)?)[DMFLR]?\b|\b(True|False)\b", RegexOptions.Compiled);

        private class Context
        {
            public string PrimaryEntity;
            public readonly Dictionary<string, string> VariableColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, ConditionNode> Conditions = new Dictionary<string, ConditionNode>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, (string Entity, HashSet<string> Attributes)> PendingByVariable
                = new Dictionary<string, (string, HashSet<string>)>(StringComparer.OrdinalIgnoreCase);
        }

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

            var ctx = new Context { PrimaryEntity = primaryEntity };
            var elements = doc.Descendants().ToList();

            // Pass 1: variables holding columns of the primary record, then the conditions computed from them.
            foreach (var el in elements.Where(e => e.Name.LocalName == "GetEntityProperty"))
            {
                var entity = Attr(el, "EntityName");
                var attribute = Attr(el, "Attribute");
                var variable = VariableName(Attr(el, "Value"));
                if (attribute == null) continue;
                var primary = (entity == null || Same(entity, primaryEntity)) && IsPrimaryInput(Attr(el, "Entity"));
                if (primary) result.Reads.Add(attribute.ToLowerInvariant());
                if (variable != null) ctx.VariableColumns[variable] = primary ? attribute.ToLowerInvariant() : null;
            }
            foreach (var el in elements)
            {
                var kind = ActivityKind(el);
                if (kind == "EvaluateCondition") ReadCondition(el, ctx, result);
            }
            // Logical conditions may reference each other: resolve until stable.
            for (var pass = 0; pass < 5; pass++)
                foreach (var el in elements.Where(e => ActivityKind(e) == "EvaluateLogicalCondition"))
                    ReadLogicalCondition(el, ctx);

            // Pass 2: writes, each with the condition of the branches containing it.
            foreach (var el in elements)
            {
                var local = el.Name.LocalName;
                switch (local)
                {
                    case "SetEntityProperty":
                    {
                        var entity = Attr(el, "EntityName");
                        var attribute = Attr(el, "Attribute");
                        var variable = VariableName(Attr(el, "Entity"));
                        if (attribute == null || entity == null) break;
                        if (!ctx.PendingByVariable.TryGetValue(variable ?? entity, out var pending))
                        {
                            pending = (entity, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                            ctx.PendingByVariable[variable ?? entity] = pending;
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
                        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        if ((variable != null && ctx.PendingByVariable.TryGetValue(variable, out var pending))
                            || ctx.PendingByVariable.TryGetValue(entity, out pending))
                        {
                            written.UnionWith(pending.Attributes);
                            pending.Attributes.Clear();
                        }
                        cols.UnionWith(written);
                        result.WriteGroups.Add(new WriteGroup
                        {
                            Entity = entity.ToLowerInvariant(),
                            Operation = local == "UpdateEntity" ? "Update" : "Create",
                            Columns = written.Select(c => c.ToLowerInvariant()).ToList(),
                            Condition = ConditionOf(el, ctx)
                        });
                        break;
                    }
                    case "SetState":
                    case "SetStateEntity":
                    {
                        var entity = Attr(el, "EntityName") ?? primaryEntity;
                        result.WriteGroups.Add(new WriteGroup { Entity = entity.ToLowerInvariant(), Operation = "SetState", Columns = { "statecode", "statuscode" }, Condition = ConditionOf(el, ctx) });
                        break;
                    }
                    case "AssignEntity":
                    {
                        var entity = Attr(el, "EntityName") ?? primaryEntity;
                        result.WriteGroups.Add(new WriteGroup { Entity = entity.ToLowerInvariant(), Operation = "Assign", Columns = { "ownerid" }, Condition = ConditionOf(el, ctx) });
                        break;
                    }
                    case "StartChildWorkflow":
                    {
                        var id = Attr(el, "WorkflowId");
                        var match = id == null ? null : GuidRegex.Match(id);
                        if (match != null && match.Success)
                            result.ChildWorkflowCalls.Add((Guid.Parse(match.Value), (Attr(el, "EntityName") ?? primaryEntity)?.ToLowerInvariant(), ConditionOf(el, ctx)));
                        break;
                    }
                    case "SetAttributeValue":
                    case "SetDefaultValue":
                    {
                        // Business rule "Set field value" / "Set default value".
                        var entity = Attr(el, "EntityName");
                        var attribute = Attr(el, "Attribute") ?? Attr(el, "AttributeName");
                        if (attribute != null && (entity == null || Same(entity, primaryEntity)))
                        {
                            result.BusinessRuleSets.Add(attribute.ToLowerInvariant());
                            result.WriteGroups.Add(new WriteGroup { Entity = primaryEntity?.ToLowerInvariant(), Columns = { attribute.ToLowerInvariant() }, Condition = ConditionOf(el, ctx) });
                        }
                        break;
                    }
                    default:
                        if (el.Name.NamespaceName.StartsWith("clr-namespace:", StringComparison.Ordinal)
                            && !el.Name.NamespaceName.Contains("clr-namespace:Microsoft.")
                            && !el.Name.NamespaceName.Contains("clr-namespace:System")
                            && char.IsUpper(local[0]) && !local.Contains("."))
                        {
                            result.CustomActivityCalls.Add((el.Name.NamespaceName.Replace("clr-namespace:", "").Split(';')[0] + "." + local, ConditionOf(el, ctx)));
                        }
                        break;
                }
            }

            // Business rules write with SetEntityProperty on the primary entity without an UpdateEntity: the platform applies them.
            if (result.BusinessRuleSets.Count == 0 && result.Updates.Count == 0)
            {
                foreach (var kv in ctx.PendingByVariable.Where(p => Same(p.Value.Entity, primaryEntity) && p.Value.Attributes.Count > 0))
                {
                    result.BusinessRuleSets.UnionWith(kv.Value.Attributes);
                    var setter = elements.FirstOrDefault(e => e.Name.LocalName == "SetEntityProperty" && Same(VariableName(Attr(e, "Entity")) ?? Attr(e, "EntityName"), kv.Key));
                    result.WriteGroups.Add(new WriteGroup { Entity = primaryEntity?.ToLowerInvariant(), Columns = kv.Value.Attributes.ToList(), Condition = setter == null ? null : ConditionOf(setter, ctx) });
                }
            }

            return result;
        }

        /// <summary>EvaluateCondition: operand (variable of a column), operator, parameters → result variable.</summary>
        private static void ReadCondition(XElement el, Context ctx, XamlAnalysis result)
        {
            var args = Arguments(el);
            var resultVar = VariableName(Get(args, "Result"));
            if (resultVar == null) return;
            var operand = VariableName(Get(args, "Operand"));
            var op = Get(args, "ConditionOperator");
            if (operand == null || op == null || !ctx.VariableColumns.TryGetValue(operand, out var column) || column == null)
            {
                ctx.Conditions[resultVar] = ConditionNode.Unknown(op);
                return;
            }
            var values = Literals(Get(args, "Parameters"));
            ctx.Conditions[resultVar] = ConditionNode.Compare(column, NormalizeOperator(op), values.ToArray());
            result.Reads.Add(column);
        }

        private static void ReadLogicalCondition(XElement el, Context ctx)
        {
            var args = Arguments(el);
            var resultVar = VariableName(Get(args, "Result"));
            if (resultVar == null) return;
            var left = VariableName(Get(args, "LeftOperand"));
            var right = VariableName(Get(args, "RightOperand"));
            var l = left != null && ctx.Conditions.TryGetValue(left, out var lc) ? lc : ConditionNode.Unknown(left);
            var r = right != null && ctx.Conditions.TryGetValue(right, out var rc) ? rc : ConditionNode.Unknown(right);
            var op = Get(args, "LogicalOperator");
            ctx.Conditions[resultVar] = string.Equals(op, "Or", StringComparison.OrdinalIgnoreCase)
                ? ConditionNode.Or(new[] { l, r })
                : ConditionNode.And(new[] { l, r });
        }

        /// <summary>Conditions of every ConditionBranch (Then / Else) and wait step containing the element.</summary>
        private static ConditionNode ConditionOf(XElement el, Context ctx)
        {
            var conditions = new List<ConditionNode>();
            for (var child = el; child.Parent != null; child = child.Parent)
            {
                var key = Key(child);
                if (key != "Then" && key != "Else") continue;
                // child is the Then / Else activity; its owner is the ConditionBranch activity.
                var branch = child.Ancestors().FirstOrDefault(a => ActivityKind(a) == "ConditionBranch");
                if (branch == null) continue;
                var conditionVar = VariableName(Get(Arguments(branch), "Condition"));
                var condition = conditionVar != null && ctx.Conditions.TryGetValue(conditionVar, out var c) ? c : ConditionNode.Unknown(conditionVar);
                conditions.Add(key == "Then" ? condition : ConditionNode.Not(condition));
            }
            foreach (var sequence in el.Ancestors().Where(a => ActivityKind(a) == "ConditionSequence"))
                if (string.Equals(Get(Arguments(sequence), "Wait"), "True", StringComparison.OrdinalIgnoreCase))
                    conditions.Add(ConditionNode.Unknown("wait"));
            return ConditionNode.And(conditions);
        }

        /// <summary>Kind of an activity: element name, or the class of an ActivityReference.</summary>
        private static string ActivityKind(XElement el)
        {
            if (el.Name.LocalName == "ActivityReference")
            {
                var aqn = Attr(el, "AssemblyQualifiedName");
                if (aqn == null) return null;
                var type = aqn.Split(',')[0];
                return type.Substring(type.LastIndexOf('.') + 1);
            }
            return el.Name.LocalName;
        }

        /// <summary>Arguments of an activity: attributes, or ActivityReference.Arguments children keyed by x:Key.</summary>
        private static Dictionary<string, string> Arguments(XElement el)
        {
            var args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in el.Attributes()) args[a.Name.LocalName] = a.Value;
            var container = el.Elements().FirstOrDefault(e => e.Name.LocalName.EndsWith(".Arguments", StringComparison.Ordinal));
            if (container != null)
                foreach (var arg in container.Elements())
                {
                    var key = Key(arg);
                    if (key != null) args[key] = arg.Value.Trim();
                }
            return args;
        }

        private static string Key(XElement el) => el.Attributes().FirstOrDefault(a => a.Name.LocalName == "Key")?.Value;

        private static string Get(Dictionary<string, string> args, string key) => args.TryGetValue(key, out var v) ? v : null;

        /// <summary>Values of "[New Object() { New Money(1000000D), &quot;x&quot;, True }]".</summary>
        internal static List<string> Literals(string parameters)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(parameters)) return result;
            var inner = parameters;
            var brace = inner.IndexOf('{');
            if (brace >= 0) inner = inner.Substring(brace + 1);
            foreach (Match m in LiteralRegex.Matches(inner))
            {
                if (m.Groups[1].Success) result.Add(m.Groups[1].Value.Replace("\"\"", "\""));
                else if (m.Groups[2].Success) result.Add(m.Groups[2].Value);
                else if (m.Groups[3].Success) result.Add(m.Groups[3].Value.ToLowerInvariant());
            }
            return result;
        }

        private static string NormalizeOperator(string op)
        {
            switch (op)
            {
                case "Equal": case "NotEqual": case "GreaterThan": case "LessThan": case "Null": case "NotNull":
                case "Contains": case "DoesNotContain": case "BeginsWith": case "EndsWith": case "In": case "NotIn":
                    return op;
                case "GreaterEqual": case "GreaterThanOrEqual": return "GreaterEqual";
                case "LessEqual": case "LessThanOrEqual": return "LessEqual";
                case "Like": return "Contains";
                case "NotLike": return "DoesNotContain";
                default: return op;
            }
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

        /// <summary>Extracts the variable name from "[CreatedEntities(&quot;primaryEntity#Temp&quot;)]" or "[ConditionBranchStep2_1]".</summary>
        private static string VariableName(string expression)
        {
            if (expression == null) return null;
            var m = Regex.Match(expression, @"\(\s*""([^""]+)""\s*\)");
            return m.Success ? m.Groups[1].Value : expression.Trim().Trim('[', ']');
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

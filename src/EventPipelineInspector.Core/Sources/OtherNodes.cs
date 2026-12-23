using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;

namespace EventPipelineInspector.Core.Sources
{
    /// <summary>Main operation (stage 30) of Custom APIs bound to a table.</summary>
    public static class CustomApiNodes
    {
        public static IEnumerable<EventNode> Build(IEnumerable<CustomApiRecord> apis, IEnumerable<PluginTypeRecord> types)
        {
            var typesById = types.ToDictionary(t => t.Id);
            foreach (var api in apis)
            {
                var entity = api.BoundEntityLogicalName;
                var typeRef = api.PluginType;
                var node = new EventNode
                {
                    Id = api.Id,
                    Kind = EventKind.CustomApiMain,
                    Name = api.DisplayName ?? api.UniqueName,
                    Description = api.Description,
                    Entity = string.IsNullOrEmpty(entity) ? "none" : entity.ToLowerInvariant(),
                    Message = api.UniqueName,
                    Stage = Stages.MainOperation,
                    RegisteredStage = Stages.MainOperation,
                    Mode = ExecutionMode.Sync,
                    Rank = 1,
                    State = NodeState.Active,
                    IsManaged = api.IsManaged,
                    RunAs = Localization.L.T("RunAs.Caller"),
                    PluginTypeId = typeRef?.Id,
                    TypeName = typeRef != null && typesById.TryGetValue(typeRef.Id, out var t) ? t.TypeName : typeRef?.Name,
                    WritesSource = WritesSource.Unknown,
                    Detail = string.Join(Environment.NewLine, new[]
                    {
                        $"Binding: {api.BindingType}",
                        $"Function: {api.IsFunction}",
                        $"Custom steps: {api.AllowedCustomProcessingStepType}",
                        string.IsNullOrEmpty(api.ExecutePrivilegeName) ? null : $"Privilege: {api.ExecutePrivilegeName}"
                    }.Where(s => s != null))
                };
                node.IsMicrosoft = Columns.IsMicrosoftName(node.Message);
                yield return node;
            }
        }
    }

    /// <summary>Informational elements (duplicate detection rules, SLA, routing rules) and form scripts.</summary>
    public static class InformationalNodes
    {
        /// <summary>Duplicate detection rules (informational: evaluated on Create / Update when duplicate detection is enabled).</summary>
        public static IEnumerable<EventNode> DuplicateRules(IEnumerable<DuplicateRuleRecord> rules, IEnumerable<DuplicateRuleConditionRecord> conditions, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            var byRule = (conditions ?? Enumerable.Empty<DuplicateRuleConditionRecord>()).GroupBy(c => c.RuleId).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var rule in rules)
            {
                var published = (rule.StateCode ?? 0) == 1;
                if (!published && !query.IncludeDisabled) continue;
                byRule.TryGetValue(rule.Id, out var ruleConditions);
                var node = new EventNode
                {
                    Id = rule.Id,
                    Kind = EventKind.DuplicateDetectionRule,
                    Name = rule.Name,
                    Description = rule.Description,
                    Entity = rule.BaseEntityName?.ToLowerInvariant(),
                    Mode = ExecutionMode.Informational,
                    Stage = Stages.PreOperation,
                    State = published ? NodeState.Active : NodeState.Disabled,
                    IsManaged = rule.IsManaged,
                    Reads = (ruleConditions ?? new List<DuplicateRuleConditionRecord>()).Select(c => c.BaseAttributeName?.ToLowerInvariant()).Where(s => s != null).Distinct().ToList(),
                    Detail = $"{Localization.L.T("Detail.MatchingEntity")}: {rule.MatchingEntityName}"
                };
                foreach (var m in Columns.MessagesOf(query, "Create", "Update")) yield return node.CloneFor(m);
            }
        }

        /// <summary>Service level agreements (informational).</summary>
        /// <param name="objectTypeCodes">Object type code → logical name of the tables.</param>
        public static IEnumerable<EventNode> Slas(IEnumerable<SlaRecord> slas, IReadOnlyDictionary<int, string> objectTypeCodes, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            var otc = objectTypeCodes ?? new Dictionary<int, string>();
            foreach (var sla in slas)
            {
                var code = sla.PrimaryEntityOtc ?? 0;
                var entity = otc.TryGetValue(code, out var name) ? name : null;
                if (entity == null) continue;
                if (!string.IsNullOrEmpty(query.Entity) && !string.Equals(entity, query.Entity, StringComparison.OrdinalIgnoreCase)) continue;
                var active = (sla.StateCode ?? 0) == 1;
                if (!active && !query.IncludeDisabled) continue;
                var node = new EventNode
                {
                    Id = sla.Id,
                    Kind = EventKind.Sla,
                    Name = sla.Name,
                    Description = sla.Description,
                    Entity = entity,
                    Mode = ExecutionMode.Informational,
                    Stage = Stages.PostOperation,
                    State = active ? NodeState.Active : NodeState.Disabled,
                    IsManaged = sla.IsManaged,
                    Detail = $"{sla.SlaVersion} · {Localization.L.T("Detail.Default")}: {sla.IsDefault} · {Localization.L.T("Detail.ApplicableFrom")}: {sla.ApplicableFrom}"
                };
                foreach (var m in Columns.MessagesOf(query, "Create", "Update")) yield return node.CloneFor(m);
            }
        }

        /// <summary>Routing rule sets (cases, informational).</summary>
        public static IEnumerable<EventNode> RoutingRules(IEnumerable<RoutingRuleRecord> rules, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            foreach (var rule in rules)
            {
                var active = (rule.StateCode ?? 0) == 1;
                if (!active && !query.IncludeDisabled) continue;
                var node = new EventNode
                {
                    Id = rule.Id,
                    Kind = EventKind.RoutingRule,
                    Name = rule.Name,
                    Description = rule.Description,
                    Entity = "incident",
                    Mode = ExecutionMode.Informational,
                    Stage = Stages.PostOperation,
                    State = active ? NodeState.Active : NodeState.Disabled,
                    IsManaged = rule.IsManaged,
                    Detail = Localization.L.T("Detail.RoutingRule")
                };
                foreach (var m in Columns.MessagesOf(query, "Create")) yield return node.CloneFor(m);
            }
        }

        /// <summary>Form JavaScript (OnLoad, OnSave, OnChange): client side, shown in a separate tab.</summary>
        public static IEnumerable<EventNode> FormScripts(IEnumerable<SystemFormRecord> forms, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            foreach (var form in forms)
            {
                var active = (form.FormActivationState ?? 1) == 1;
                if (!active && !query.IncludeDisabled) continue;
                var entity = form.ObjectTypeCode?.ToLowerInvariant();
                if (string.IsNullOrEmpty(entity)) continue;

                XDocument doc;
                try { doc = XDocument.Parse(form.FormXml ?? "<form/>"); }
                catch (Exception) { continue; }

                foreach (var ev in doc.Descendants("event"))
                {
                    var eventName = (string)ev.Attribute("name");
                    var attribute = (string)ev.Attribute("attribute");
                    foreach (var handler in ev.Descendants("Handler"))
                    {
                        var function = (string)handler.Attribute("functionName");
                        var library = (string)handler.Attribute("libraryName");
                        if (string.IsNullOrEmpty(function)) continue;
                        var enabled = !string.Equals((string)handler.Attribute("enabled"), "false", StringComparison.OrdinalIgnoreCase);
                        var node = new EventNode
                        {
                            Id = Columns.DeterministicId($"{form.Id}|{eventName}|{attribute}|{library}|{function}"),
                            Kind = EventKind.FormScript,
                            Name = $"{function}",
                            Entity = entity,
                            Mode = ExecutionMode.Client,
                            State = enabled && active ? NodeState.Active : NodeState.Disabled,
                            IsManaged = form.IsManaged,
                            ClientEvent = attribute == null ? eventName : $"{eventName} ({attribute})",
                            Reads = attribute == null ? new List<string>() : new List<string> { attribute.ToLowerInvariant() },
                            TypeName = library,
                            Detail = $"{Localization.L.T("Detail.Form")}: {form.Name} ({form.Type}) · {Localization.L.T("Detail.Library")}: {library}"
                        };
                        foreach (var m in Columns.MessagesOf(query, "Create", "Update")) yield return node.CloneFor(m);
                    }
                }
            }
        }

        /// <summary>Informational nodes for calculated, rollup and formula columns of a table.</summary>
        public static IEnumerable<EventNode> CalculatedColumns(string entity, IEnumerable<ColumnInfo> cols, string message)
        {
            foreach (var c in cols.Where(c => c.SourceType == 1 || c.SourceType == 2 || c.SourceType == 3))
            {
                // Calculated column definitions are read by the PROVISIONAL former reader (not a workflow: see docs/xrmworkflowcore-gaps.md).
                var reads = string.IsNullOrEmpty(c.FormulaDefinition) || c.SourceType == 3
                    ? new List<string>()
                    : ProvisionalXamlReader.Parse(c.FormulaDefinition, entity).Reads.ToList();
                yield return new EventNode
                {
                    Id = Columns.DeterministicId($"{entity}|{c.LogicalName}"),
                    Kind = c.SourceType == 2 ? EventKind.RollupColumn : EventKind.CalculatedColumn,
                    Name = c.ToString(),
                    Entity = entity,
                    Message = message,
                    Mode = ExecutionMode.Informational,
                    Stage = c.SourceType == 2 ? Stages.Async : Stages.PostOperation,
                    State = NodeState.Active,
                    Reads = reads,
                    Writes = new List<string> { c.LogicalName },
                    WritesSource = WritesSource.Definition,
                    Detail = c.SourceType == 2
                        ? Localization.L.T("Detail.Rollup")
                        : c.SourceType == 3 ? Localization.L.T("Detail.Formula") : Localization.L.T("Detail.Calculated")
                };
            }
        }
    }
}

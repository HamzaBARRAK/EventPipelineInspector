using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;

namespace EventPipelineInspector.Core.Sources
{
    /// <summary>
    /// Cloud flows triggered by Dataverse. Two sources are crossed:
    /// workflow.clientdata (name, trigger, actions) and callbackregistration (subscriptions really active).
    /// Flows outside any solution are always included; a subscription without a matching workflow row
    /// (e.g. a flow not stored in Dataverse) is still shown, because it really runs.
    /// </summary>
    public static class CloudFlowNodes
    {
        private class Callback
        {
            public CallbackRegistrationRecord Row;
            public string Entity;
            public int Message;
            public List<string> Filtering;
            public string FilterExpression;
            public string Haystack;
            public bool Matched;
        }

        /// <param name="workflows">Rows of the workflow table (every category; only cloud flows are used).</param>
        /// <param name="entitySetNames">Entity set name or logical name → logical name (flows name tables by their entity set).</param>
        public static IEnumerable<EventNode> Build(IEnumerable<WorkflowRecord> workflows, IEnumerable<CallbackRegistrationRecord> callbackRegistrations,
            IReadOnlyDictionary<string, string> entitySetNames, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            var sets = entitySetNames ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string ToLogicalName(string name)
            {
                if (string.IsNullOrEmpty(name)) return name;
                return sets.TryGetValue(name, out var logical) ? logical : name.ToLowerInvariant();
            }

            var callbacks = callbackRegistrations
                .Select(c => new Callback
                {
                    Row = c,
                    Entity = c.EntityName?.ToLowerInvariant(),
                    Message = c.Message ?? 0,
                    Filtering = Columns.Split(c.FilteringAttributes),
                    FilterExpression = c.FilterExpression,
                    Haystack = string.Join("|", c.AttributeValues ?? new List<string>()).ToLowerInvariant()
                })
                .ToList();

            foreach (var wf in workflows)
            {
                if ((wf.Category ?? -1) != WorkflowNodes.CategoryCloudFlow) continue;

                var definition = FlowClientDataParser.Parse(wf.ClientData);
                foreach (var trigger in definition.Triggers)
                {
                    var entity = ToLogicalName(trigger.EntityName);
                    if (string.IsNullOrEmpty(entity)) continue;
                    if (!string.IsNullOrEmpty(query.Entity) && !string.Equals(entity, query.Entity, StringComparison.OrdinalIgnoreCase)) continue;

                    var ids = new[] { wf.Id, wf.WorkflowIdUnique, wf.ResourceId }
                        .Where(g => g.HasValue && g.Value != Guid.Empty).Select(g => g.Value.ToString().ToLowerInvariant()).ToList();
                    var callback = callbacks.FirstOrDefault(c => !c.Matched && ids.Any(id => c.Haystack.Contains(id)))
                                   ?? callbacks.FirstOrDefault(c => !c.Matched && c.Entity == entity && c.Message == trigger.MessageCode
                                                                    && c.Filtering.SequenceEqual(trigger.FilteringAttributes)
                                                                    && string.Equals(c.FilterExpression ?? "", trigger.FilterExpression ?? "", StringComparison.OrdinalIgnoreCase));
                    if (callback != null) callback.Matched = true;

                    var template = new EventNode
                    {
                        Id = wf.Id,
                        WorkflowId = wf.Id,
                        Kind = EventKind.CloudFlow,
                        Name = wf.Name,
                        Description = wf.Description,
                        Entity = entity,
                        Stage = Stages.Async,
                        RegisteredStage = Stages.PostOperation,
                        Mode = ExecutionMode.Async,
                        Rank = 1,
                        FilteringAttributes = trigger.FilteringAttributes,
                        FilterExpression = trigger.FilterExpression,
                        ScopeCode = trigger.Scope,
                        Scope = ScopeLabel(trigger.Scope),
                        RunAs = FlowRunAsLabel(trigger.RunAs),
                        State = (wf.StateCode ?? 1) == 1 ? NodeState.Active : NodeState.Disabled,
                        IsManaged = wf.IsManaged,
                        WorkflowCategory = WorkflowNodes.CategoryCloudFlow,
                        SubscriptionConfirmed = callbacks.Count == 0 ? (bool?)null : callback != null,
                        WritesSource = WritesSource.Definition,
                        IsMicrosoft = Columns.IsMicrosoftName(wf.UniqueName),
                        Detail = trigger.TriggerConditions.Count == 0 ? null
                            : Localization.L.T("Detail.TriggerConditions") + ": " + string.Join(" AND ", trigger.TriggerConditions),
                        TriggerConditions = trigger.TriggerConditions.ToList(),
                        TriggerCondition = trigger.TriggerCondition
                    };
                    ApplyWrites(template, definition, ToLogicalName);
                    template.WriteGroups = definition.Writes
                        .Select(w => new WriteGroup
                        {
                            Entity = ToLogicalName(w.EntityName),
                            Operation = w.Operation,
                            Columns = w.Columns.ToList(),
                            Condition = w.Condition
                        })
                        .Where(g => !string.IsNullOrEmpty(g.Entity))
                        .ToList();

                    foreach (var message in FlowClientDataParser.Messages(trigger.MessageCode))
                        if (string.IsNullOrEmpty(query.Message) || string.Equals(query.Message, message, StringComparison.OrdinalIgnoreCase))
                            yield return template.CloneFor(message);
                }
            }

            // Active subscriptions without a matching flow definition: flows outside Dataverse / not readable.
            foreach (var c in callbacks.Where(c => !c.Matched && !string.IsNullOrEmpty(c.Entity)))
            {
                var scope = c.Row.Scope ?? 4;
                var createdBy = c.Row.CreatedByName;
                var template = new EventNode
                {
                    Id = c.Row.Id,
                    Kind = EventKind.CloudFlow,
                    Name = string.Format(Localization.L.T("Flow.UnmatchedSubscription"), c.Row.Name ?? c.Row.Id.ToString(), createdBy ?? "?"),
                    Entity = c.Entity,
                    Stage = Stages.Async,
                    RegisteredStage = Stages.PostOperation,
                    Mode = ExecutionMode.Async,
                    Rank = 1,
                    FilteringAttributes = c.Filtering,
                    FilterExpression = c.FilterExpression,
                    ScopeCode = scope,
                    Scope = ScopeLabel(scope),
                    RunAs = FlowRunAsLabel(c.Row.RunAs is int r && r >= 0 ? r : (int?)null),
                    State = NodeState.Active,
                    SubscriptionConfirmed = true,
                    OutsideSolution = true,
                    WritesSource = WritesSource.Unknown,
                    Detail = Localization.L.T("Flow.UnmatchedDetail")
                };
                foreach (var message in FlowClientDataParser.Messages(c.Message))
                    if (string.IsNullOrEmpty(query.Message) || string.Equals(query.Message, message, StringComparison.OrdinalIgnoreCase))
                        yield return template.CloneFor(message);
            }
        }

        private static void ApplyWrites(EventNode node, FlowDefinition definition, Func<string, string> toLogicalName)
        {
            foreach (var write in definition.Writes)
            {
                var entity = toLogicalName(write.EntityName);
                if (string.IsNullOrEmpty(entity)) continue;
                switch (write.Operation)
                {
                    case "Update" when string.Equals(entity, node.Entity, StringComparison.OrdinalIgnoreCase):
                        node.Writes.AddRange(write.Columns.Where(c => !node.Writes.Contains(c)));
                        break;
                    case "Update":
                        if (!node.WritesOtherTables.TryGetValue(entity, out var cols)) node.WritesOtherTables[entity] = cols = new List<string>();
                        cols.AddRange(write.Columns.Where(c => !cols.Contains(c)));
                        break;
                    case "Create":
                        if (!node.CreatesRecords.Contains(entity)) node.CreatesRecords.Add(entity);
                        break;
                    case "Delete":
                        if (!node.DeletesRecords.Contains(entity)) node.DeletesRecords.Add(entity);
                        break;
                }
            }
        }

        public static string ScopeLabel(int scope)
        {
            switch (scope)
            {
                case 1: return Localization.L.T("Scope.User");
                case 2: return Localization.L.T("Scope.BusinessUnit");
                case 3: return Localization.L.T("Scope.ParentChild");
                case 4: return Localization.L.T("Scope.Organization");
                default: return scope.ToString();
            }
        }

        private static string FlowRunAsLabel(int? runAs)
        {
            switch (runAs)
            {
                case 1: return Localization.L.T("RunAs.TriggeringUser");
                case 2: return Localization.L.T("RunAs.RecordOwner");
                case 3: return Localization.L.T("RunAs.ModifyingUser");
                default: return Localization.L.T("RunAs.FlowOwner");
            }
        }
    }
}

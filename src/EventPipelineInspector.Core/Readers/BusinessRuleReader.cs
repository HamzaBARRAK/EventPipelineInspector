using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;

namespace EventPipelineInspector.Core.Readers
{
    /// <summary>
    /// Business rules. Entity-scope rules run on the server (Create and Update) and are displayed in the
    /// "server-side declarative logic" banner; form-scope rules only run in the form (client lane).
    /// </summary>
    public class BusinessRuleReader : IEventSourceReader
    {
        public const int ProcessTriggerScopeForm = 1;
        public const int ProcessTriggerScopeEntity = 2;

        public string SourceName => "Business rules";
        public int Order => 40;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var rules = WorkflowStore.Get(context, query, ct)
                .Where(w => w.OptionValue("category") == WorkflowStore.CategoryBusinessRule)
                .Where(w => string.IsNullOrEmpty(query.Entity) || string.Equals(w.Text("primaryentity"), query.Entity, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (rules.Count == 0) yield break;

            var triggerQuery = new QueryExpression("processtrigger") { ColumnSet = new ColumnSet("processid", "scope", "formid", "event", "primaryentitytypecode") };
            if (!string.IsNullOrEmpty(query.Entity))
                triggerQuery.Criteria.AddCondition("primaryentitytypecode", ConditionOperator.Equal, query.Entity);
            var triggers = context.TryRetrieveAll(SourceName, triggerQuery, ct)
                .GroupBy(t => t.Ref("processid")?.Id ?? Guid.Empty)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var rule in rules)
            {
                ct.ThrowIfCancellationRequested();
                var entity = rule.Text("primaryentity").ToLowerInvariant();
                triggers.TryGetValue(rule.Id, out var ruleTriggers);
                ruleTriggers = ruleTriggers ?? new List<Entity>();

                // Entity scope: a trigger with scope Entity, or no form-specific trigger at all ("All forms" is form-only).
                var isEntityScope = ruleTriggers.Any(t => t.OptionValue("scope") == ProcessTriggerScopeEntity)
                                    || (ruleTriggers.Count > 0 && ruleTriggers.All(t => t.Ref("formid") == null) && ruleTriggers.Any(t => t.OptionValue("scope") != ProcessTriggerScopeForm));

                var analysis = ProvisionalXamlReader.Parse(rule.Text("xaml"), entity);
                var template = new EventNode
                {
                    Id = rule.Id,
                    WorkflowId = rule.Id,
                    Kind = EventKind.BusinessRule,
                    Name = rule.Text("name"),
                    Description = rule.Text("description"),
                    Entity = entity,
                    Mode = isEntityScope ? ExecutionMode.Sync : ExecutionMode.Client,
                    Stage = isEntityScope ? Stages.PreOperation : 0,
                    RegisteredStage = isEntityScope ? Stages.PreOperation : 0,
                    Rank = 0,
                    State = rule.OptionValue("statecode", 1) == 1 ? NodeState.Active : NodeState.Disabled,
                    IsManaged = rule.Bool("ismanaged"),
                    WorkflowCategory = WorkflowStore.CategoryBusinessRule,
                    Scope = isEntityScope ? Localization.L.T("Scope.Entity") : Localization.L.T("Scope.Form"),
                    ScopeCode = isEntityScope ? ProcessTriggerScopeEntity : ProcessTriggerScopeForm,
                    RunAs = Localization.L.T("RunAs.Caller"),
                    Reads = analysis.Reads.ToList(),
                    Writes = analysis.BusinessRuleSets.ToList(),
                    // "Set field value" actions with the condition of their branch (evaluated on the sample values).
                    WriteGroups = analysis.WriteGroups.Where(g => g.Columns.Count > 0).ToList(),
                    WritesSource = WritesSource.Definition,
                    ClientEvent = isEntityScope ? null : "onload/onchange",
                    IsMicrosoft = WorkflowReader.IsMicrosoftName(rule.Text("uniquename")),
                    Detail = isEntityScope ? Localization.L.T("BusinessRule.PositionHypothesis") : null
                };

                foreach (var message in new[] { "Create", "Update" })
                    if (string.IsNullOrEmpty(query.Message) || string.Equals(query.Message, message, StringComparison.OrdinalIgnoreCase))
                        yield return template.CloneFor(message);
            }
        }
    }
}

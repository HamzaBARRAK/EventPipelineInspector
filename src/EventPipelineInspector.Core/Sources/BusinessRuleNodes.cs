using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;

namespace EventPipelineInspector.Core.Sources
{
    /// <summary>
    /// Business rules. Entity-scope rules run on the server (Create and Update) and are displayed in the
    /// "server-side declarative logic" banner; form-scope rules only run in the form (client lane).
    /// Their XAML is read with Xrm.Workflow.Core (columns set by "Set field value", with the condition of their branch).
    /// </summary>
    public static class BusinessRuleNodes
    {
        public const int ProcessTriggerScopeForm = 1;
        public const int ProcessTriggerScopeEntity = 2;

        /// <summary>Business rules among the rows of the workflow table, kept by <see cref="PipelineQuery.Entity"/>.</summary>
        public static List<WorkflowRecord> Rules(IEnumerable<WorkflowRecord> workflows, PipelineQuery query)
            => workflows
                .Where(w => (w.Category ?? -1) == WorkflowNodes.CategoryBusinessRule)
                .Where(w => string.IsNullOrEmpty(query?.Entity) || string.Equals(w.PrimaryEntity, query.Entity, StringComparison.OrdinalIgnoreCase))
                .ToList();

        /// <param name="workflows">Rows of the workflow table (every category; only business rules are used).</param>
        /// <param name="triggers">processtrigger rows of the business rules.</param>
        public static IEnumerable<EventNode> Build(IEnumerable<WorkflowRecord> workflows, IEnumerable<ProcessTriggerRecord> triggers, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            var rules = Rules(workflows, query);
            if (rules.Count == 0) yield break;
            var byRule = (triggers ?? Enumerable.Empty<ProcessTriggerRecord>()).GroupBy(t => t.ProcessId).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var rule in rules)
            {
                var entity = rule.PrimaryEntity.ToLowerInvariant();
                byRule.TryGetValue(rule.Id, out var ruleTriggers);
                ruleTriggers = ruleTriggers ?? new List<ProcessTriggerRecord>();

                // Entity scope: a trigger with scope Entity, or no form-specific trigger at all ("All forms" is form-only).
                var isEntityScope = ruleTriggers.Any(t => (t.Scope ?? -1) == ProcessTriggerScopeEntity)
                                    || (ruleTriggers.Count > 0 && ruleTriggers.All(t => t.Form == null) && ruleTriggers.Any(t => (t.Scope ?? -1) != ProcessTriggerScopeForm));

                var analysis = WorkflowXamlAnalyzer.Analyze(rule.Xaml, entity);
                var template = new EventNode
                {
                    Id = rule.Id,
                    WorkflowId = rule.Id,
                    Kind = EventKind.BusinessRule,
                    Name = rule.Name,
                    Description = rule.Description,
                    Entity = entity,
                    Mode = isEntityScope ? ExecutionMode.Sync : ExecutionMode.Client,
                    Stage = isEntityScope ? Stages.PreOperation : 0,
                    RegisteredStage = isEntityScope ? Stages.PreOperation : 0,
                    Rank = 0,
                    State = (rule.StateCode ?? 1) == 1 ? NodeState.Active : NodeState.Disabled,
                    IsManaged = rule.IsManaged,
                    WorkflowCategory = WorkflowNodes.CategoryBusinessRule,
                    Scope = isEntityScope ? Localization.L.T("Scope.Entity") : Localization.L.T("Scope.Form"),
                    ScopeCode = isEntityScope ? ProcessTriggerScopeEntity : ProcessTriggerScopeForm,
                    RunAs = Localization.L.T("RunAs.Caller"),
                    Reads = analysis.Reads.ToList(),
                    Writes = analysis.BusinessRuleSets.ToList(),
                    // "Set field value" actions with the condition of their branch (evaluated on the sample values).
                    WriteGroups = analysis.WriteGroups.Where(g => g.Columns.Count > 0).ToList(),
                    WritesSource = WritesSource.Definition,
                    ClientEvent = isEntityScope ? null : "onload/onchange",
                    IsMicrosoft = Columns.IsMicrosoftName(rule.UniqueName),
                    Detail = isEntityScope ? Localization.L.T("BusinessRule.PositionHypothesis") : null
                };

                foreach (var message in new[] { "Create", "Update" })
                    if (string.IsNullOrEmpty(query.Message) || string.Equals(query.Message, message, StringComparison.OrdinalIgnoreCase))
                        yield return template.CloneFor(message);
            }
        }
    }
}

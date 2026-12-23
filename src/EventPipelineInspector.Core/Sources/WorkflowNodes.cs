using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;

namespace EventPipelineInspector.Core.Sources
{
    /// <summary>Classic workflows, real-time (sync) and background (async), read with Xrm.Workflow.Core.</summary>
    public static class WorkflowNodes
    {
        public const int CategoryWorkflow = 0;
        public const int CategoryBusinessRule = 2;
        public const int CategoryCloudFlow = 5;

        /// <param name="workflows">Rows of the workflow table (every category; the other categories are ignored).</param>
        /// <param name="query">Only <see cref="PipelineQuery.Entity"/> and <see cref="PipelineQuery.Message"/> are applied here.</param>
        public static IEnumerable<EventNode> Build(IEnumerable<WorkflowRecord> workflows, PipelineQuery query)
        {
            query = query ?? new PipelineQuery();
            var all = workflows.ToList();
            var byId = all.Where(w => (w.Category ?? -1) == CategoryWorkflow).GroupBy(w => w.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var wf in all)
            {
                if ((wf.Category ?? -1) != CategoryWorkflow) continue;

                var entity = wf.PrimaryEntity;
                if (string.IsNullOrEmpty(entity) || entity == "none") continue;
                if (!string.IsNullOrEmpty(query.Entity) && !string.Equals(entity, query.Entity, StringComparison.OrdinalIgnoreCase)) continue;

                var realtime = (wf.Mode ?? 0) == 1;
                var updateList = wf.TriggerOnUpdateAttributeList;
                var triggers = new List<(string Message, int Stage)>();
                if (wf.TriggerOnCreate) triggers.Add(("Create", wf.CreateStage ?? Stages.PostOperation));
                if (updateList != null) triggers.Add(("Update", wf.UpdateStage ?? Stages.PostOperation));
                if (wf.TriggerOnDelete) triggers.Add(("Delete", wf.DeleteStage ?? Stages.PreOperation));
                if (triggers.Count == 0) continue; // on-demand or child-only workflow

                var analysis = WorkflowXamlAnalyzer.Analyze(wf.Xaml, entity);
                var runas = wf.RunAs ?? 0;
                var owner = wf.Owner;

                var template = new EventNode
                {
                    Id = wf.Id,
                    WorkflowId = wf.Id,
                    Kind = realtime ? EventKind.RealtimeWorkflow : EventKind.BackgroundWorkflow,
                    Name = wf.Name,
                    Description = wf.Description,
                    Entity = entity.ToLowerInvariant(),
                    Mode = realtime ? ExecutionMode.Sync : ExecutionMode.Async,
                    Rank = wf.Rank ?? 1,
                    TriggerAttributes = Columns.Split(updateList),
                    State = (wf.StateCode ?? 1) == 1 ? NodeState.Active : NodeState.Disabled,
                    IsManaged = wf.IsManaged,
                    WorkflowCategory = CategoryWorkflow,
                    Scope = wf.ScopeLabel,
                    ScopeCode = wf.Scope ?? -1,
                    // Background workflows always run as the owner; real-time ones as the owner or the calling user.
                    RunAs = realtime ? RunAsLabel(runas) : Localization.L.T("RunAs.Owner"),
                    ImpersonatingUserId = (!realtime || runas == 0) ? owner?.Id : null,
                    Reads = analysis.Reads.ToList(),
                    WritesSource = WritesSource.Definition,
                    IsMicrosoft = Columns.IsMicrosoftName(wf.UniqueName) || Columns.IsMicrosoftName(wf.Name)
                };
                if (template.ImpersonatingUserId.HasValue)
                    template.RunAs += $" ({owner?.Name})";

                // Writes of the workflow, of its child workflows (followed recursively) and of its custom activities.
                template.WriteGroups = WriteGroups(analysis, entity.ToLowerInvariant(), byId, new HashSet<Guid> { wf.Id });
                template.CustomActivities = template.WriteGroups.Where(g => g.UnknownColumns && g.Via != null).Select(g => g.Via).Distinct().ToList();
                ApplyFlatWrites(template);

                var details = new List<string>();
                if (analysis.CustomActivities.Count > 0)
                    details.Add(Localization.L.T("Detail.CustomActivities") + ": " + string.Join(", ", analysis.CustomActivities));
                if (analysis.ChildWorkflows.Count > 0)
                    details.Add(Localization.L.T("Detail.ChildWorkflows") + ": " + analysis.ChildWorkflows.Count);
                if (analysis.ParseFailed) details.Add(Localization.L.T("Detail.XamlNotParsed"));
                template.Detail = string.Join(Environment.NewLine, details);

                foreach (var (message, stage) in triggers)
                {
                    var node = template.CloneFor(message);
                    node.RegisteredStage = realtime ? stage : Stages.PostOperation;
                    node.Stage = realtime ? stage : Stages.Async;
                    if (message == "Update") node.FilteringAttributes = node.TriggerAttributes.ToList();
                    if (string.IsNullOrEmpty(query.Message) || string.Equals(query.Message, message, StringComparison.OrdinalIgnoreCase))
                        yield return node;
                }
            }
        }

        /// <summary>Write groups of a workflow: its own steps, child workflows (recursively) and custom activities (unknown columns).</summary>
        internal static List<WriteGroup> WriteGroups(XamlAnalysis analysis, string entity, IDictionary<Guid, WorkflowRecord> workflows, HashSet<Guid> visited, string via = null, ConditionNode outer = null)
        {
            var groups = analysis.WriteGroups
                .Select(g => new WriteGroup
                {
                    Entity = g.Entity,
                    Operation = g.Operation,
                    Columns = g.Columns.ToList(),
                    Condition = ConditionNode.And(new[] { outer, g.Condition }),
                    Via = via
                })
                .ToList();

            foreach (var (typeName, condition) in analysis.CustomActivityCalls)
                groups.Add(new WriteGroup { Entity = entity, UnknownColumns = true, Condition = ConditionNode.And(new[] { outer, condition }), Via = typeName });

            foreach (var (childId, childEntity, condition) in analysis.ChildWorkflowCalls)
            {
                if (visited.Contains(childId)) continue; // recursion between workflows
                var branchVisited = new HashSet<Guid>(visited) { childId };
                if (workflows == null || !workflows.TryGetValue(childId, out var child))
                {
                    groups.Add(new WriteGroup { Entity = childEntity ?? entity, UnknownColumns = true, Condition = ConditionNode.And(new[] { outer, condition }), Via = childId.ToString() });
                    continue;
                }
                var childPrimary = child.PrimaryEntity?.ToLowerInvariant() ?? childEntity ?? entity;
                var childAnalysis = WorkflowXamlAnalyzer.Analyze(child.Xaml, childPrimary);
                // Conditions of the child are expressed on its own record: only meaningful when it is the same table.
                var childGroups = WriteGroups(childAnalysis, childPrimary, workflows, branchVisited, child.Name, ConditionNode.And(new[] { outer, condition }));
                if (!string.Equals(childPrimary, entity, StringComparison.OrdinalIgnoreCase))
                    foreach (var g in childGroups.Where(g => g.Condition != null)) g.Condition = ConditionNode.Unknown(child.Name);
                groups.AddRange(childGroups);
            }
            return groups;
        }

        /// <summary>Flat lists (display, rules) derived from the write groups.</summary>
        public static void ApplyFlatWrites(EventNode node)
        {
            node.Writes = node.WriteGroups.Where(g => g.Operation == "Update" && string.Equals(g.Entity, node.Entity, StringComparison.OrdinalIgnoreCase))
                .SelectMany(g => g.Columns).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            node.WritesOtherTables = node.WriteGroups.Where(g => g.Operation == "Update" && !string.Equals(g.Entity, node.Entity, StringComparison.OrdinalIgnoreCase) && g.Columns.Count > 0)
                .GroupBy(g => g.Entity, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.SelectMany(x => x.Columns).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.OrdinalIgnoreCase);
            node.CreatesRecords = node.WriteGroups.Where(g => g.Operation == "Create").Select(g => g.Entity).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            node.DeletesRecords = node.WriteGroups.Where(g => g.Operation == "Delete").Select(g => g.Entity).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static string RunAsLabel(int runas)
            => runas == 1 ? Localization.L.T("RunAs.Caller") : Localization.L.T("RunAs.Owner");
    }
}

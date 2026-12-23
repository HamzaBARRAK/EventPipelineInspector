using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;

namespace EventPipelineInspector.Core.Readers
{
    /// <summary>Classic workflows, real-time (sync) and background (async).</summary>
    public class WorkflowReader : IEventSourceReader
    {
        public string SourceName => "Classic workflows";
        public int Order => 20;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var all = WorkflowStore.Get(context, query, ct);
            var byId = all.Where(w => w.OptionValue("category") == WorkflowStore.CategoryWorkflow).GroupBy(w => w.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var wf in all)
            {
                ct.ThrowIfCancellationRequested();
                if (wf.OptionValue("category") != WorkflowStore.CategoryWorkflow) continue;

                var entity = wf.Text("primaryentity");
                if (string.IsNullOrEmpty(entity) || entity == "none") continue;
                if (!string.IsNullOrEmpty(query.Entity) && !string.Equals(entity, query.Entity, StringComparison.OrdinalIgnoreCase)) continue;

                var realtime = wf.OptionValue("mode", 0) == 1;
                var updateList = wf.Text("triggeronupdateattributelist");
                var triggers = new List<(string Message, int Stage)>();
                if (wf.Bool("triggeroncreate")) triggers.Add(("Create", wf.OptionValue("createstage", Stages.PostOperation)));
                if (updateList != null) triggers.Add(("Update", wf.OptionValue("updatestage", Stages.PostOperation)));
                if (wf.Bool("triggerondelete")) triggers.Add(("Delete", wf.OptionValue("deletestage", Stages.PreOperation)));
                if (triggers.Count == 0) continue; // on-demand or child-only workflow

                var analysis = WorkflowXamlAnalyzer.Analyze(wf.Text("xaml"), entity);
                var runas = wf.OptionValue("runas", 0);
                var owner = wf.Ref("ownerid");

                var template = new EventNode
                {
                    Id = wf.Id,
                    WorkflowId = wf.Id,
                    Kind = realtime ? EventKind.RealtimeWorkflow : EventKind.BackgroundWorkflow,
                    Name = wf.Text("name"),
                    Description = wf.Text("description"),
                    Entity = entity.ToLowerInvariant(),
                    Mode = realtime ? ExecutionMode.Sync : ExecutionMode.Async,
                    Rank = wf.Get<int?>("rank") ?? 1,
                    TriggerAttributes = EntityExtensions.SplitColumns(updateList),
                    State = wf.OptionValue("statecode", 1) == 1 ? NodeState.Active : NodeState.Disabled,
                    IsManaged = wf.Bool("ismanaged"),
                    WorkflowCategory = WorkflowStore.CategoryWorkflow,
                    Scope = wf.Formatted("scope"),
                    ScopeCode = wf.OptionValue("scope"),
                    // Background workflows always run as the owner; real-time ones as the owner or the calling user.
                    RunAs = realtime ? WorkflowStore.RunAsLabel(runas) : Localization.L.T("RunAs.Owner"),
                    ImpersonatingUserId = (!realtime || runas == 0) ? owner?.Id : null,
                    Reads = analysis.Reads.ToList(),
                    WritesSource = WritesSource.Definition,
                    IsMicrosoft = IsMicrosoftName(wf.Text("uniquename")) || IsMicrosoftName(wf.Text("name"))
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
        internal static List<WriteGroup> WriteGroups(XamlAnalysis analysis, string entity, IDictionary<Guid, Entity> workflows, HashSet<Guid> visited, string via = null, ConditionNode outer = null)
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
                var childPrimary = child.Text("primaryentity")?.ToLowerInvariant() ?? childEntity ?? entity;
                var childAnalysis = WorkflowXamlAnalyzer.Analyze(child.Text("xaml"), childPrimary);
                // Conditions of the child are expressed on its own record: only meaningful when it is the same table.
                var childGroups = WriteGroups(childAnalysis, childPrimary, workflows, branchVisited, child.Text("name"), ConditionNode.And(new[] { outer, condition }));
                if (!string.Equals(childPrimary, entity, StringComparison.OrdinalIgnoreCase))
                    foreach (var g in childGroups.Where(g => g.Condition != null)) g.Condition = ConditionNode.Unknown(child.Text("name"));
                groups.AddRange(childGroups);
            }
            return groups;
        }

        /// <summary>Flat lists (display, rules) derived from the write groups.</summary>
        internal static void ApplyFlatWrites(EventNode node)
        {
            node.Writes = node.WriteGroups.Where(g => g.Operation == "Update" && string.Equals(g.Entity, node.Entity, StringComparison.OrdinalIgnoreCase))
                .SelectMany(g => g.Columns).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            node.WritesOtherTables = node.WriteGroups.Where(g => g.Operation == "Update" && !string.Equals(g.Entity, node.Entity, StringComparison.OrdinalIgnoreCase) && g.Columns.Count > 0)
                .GroupBy(g => g.Entity, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.SelectMany(x => x.Columns).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.OrdinalIgnoreCase);
            node.CreatesRecords = node.WriteGroups.Where(g => g.Operation == "Create").Select(g => g.Entity).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            node.DeletesRecords = node.WriteGroups.Where(g => g.Operation == "Delete").Select(g => g.Entity).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static bool IsMicrosoftName(string name)
            => !string.IsNullOrEmpty(name) && (name.StartsWith("msdyn_", StringComparison.OrdinalIgnoreCase)
                                               || name.StartsWith("adx_", StringComparison.OrdinalIgnoreCase)
                                               || name.StartsWith("mspp_", StringComparison.OrdinalIgnoreCase));
    }
}

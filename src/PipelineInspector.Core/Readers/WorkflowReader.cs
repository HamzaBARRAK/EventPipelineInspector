using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using PipelineInspector.Core.Model;
using PipelineInspector.Core.Parsing;

namespace PipelineInspector.Core.Readers
{
    /// <summary>Classic workflows, real-time (sync) and background (async).</summary>
    public class WorkflowReader : IEventSourceReader
    {
        public string SourceName => "Classic workflows";
        public int Order => 20;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            foreach (var wf in WorkflowStore.Get(context, query, ct))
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

                var analysis = WorkflowXamlParser.Parse(wf.Text("xaml"), entity);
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

                foreach (var kv in analysis.Updates)
                {
                    if (string.Equals(kv.Key, entity, StringComparison.OrdinalIgnoreCase)) template.Writes.AddRange(kv.Value);
                    else template.WritesOtherTables[kv.Key.ToLowerInvariant()] = kv.Value.ToList();
                }
                template.CreatesRecords.AddRange(analysis.Creates.Keys.Select(k => k.ToLowerInvariant()));
                template.Writes = template.Writes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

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

        internal static bool IsMicrosoftName(string name)
            => !string.IsNullOrEmpty(name) && (name.StartsWith("msdyn_", StringComparison.OrdinalIgnoreCase)
                                               || name.StartsWith("adx_", StringComparison.OrdinalIgnoreCase)
                                               || name.StartsWith("mspp_", StringComparison.OrdinalIgnoreCase));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Readers
{
    /// <summary>Main operation (stage 30) of Custom APIs bound to a table.</summary>
    public class CustomApiReader : IEventSourceReader
    {
        public string SourceName => "Custom APIs";
        public int Order => 50;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var q = new QueryExpression("customapi")
            {
                ColumnSet = new ColumnSet("uniquename", "name", "displayname", "description", "plugintypeid", "bindingtype",
                    "boundentitylogicalname", "isfunction", "allowedcustomprocessingsteptype", "ismanaged", "executeprivilegename", "isprivate")
            };
            if (!string.IsNullOrEmpty(query.Entity))
                q.Criteria.AddCondition("boundentitylogicalname", ConditionOperator.Equal, query.Entity);
            if (!string.IsNullOrEmpty(query.Message))
                q.Criteria.AddCondition("uniquename", ConditionOperator.Equal, query.Message);

            var types = context.TryRetrieveAll(SourceName, new QueryExpression("plugintype") { ColumnSet = new ColumnSet("typename", "pluginassemblyid") }, ct)
                .ToDictionary(t => t.Id);

            foreach (var api in context.TryRetrieveAll(SourceName, q, ct))
            {
                ct.ThrowIfCancellationRequested();
                var entity = api.Text("boundentitylogicalname");
                var typeRef = api.Ref("plugintypeid");
                var node = new EventNode
                {
                    Id = api.Id,
                    Kind = EventKind.CustomApiMain,
                    Name = api.Text("displayname") ?? api.Text("uniquename"),
                    Description = api.Text("description"),
                    Entity = string.IsNullOrEmpty(entity) ? "none" : entity.ToLowerInvariant(),
                    Message = api.Text("uniquename"),
                    Stage = Stages.MainOperation,
                    RegisteredStage = Stages.MainOperation,
                    Mode = ExecutionMode.Sync,
                    Rank = 1,
                    State = NodeState.Active,
                    IsManaged = api.Bool("ismanaged"),
                    RunAs = Localization.L.T("RunAs.Caller"),
                    PluginTypeId = typeRef?.Id,
                    TypeName = typeRef != null && types.TryGetValue(typeRef.Id, out var t) ? t.Text("typename") : typeRef?.Name,
                    WritesSource = WritesSource.Unknown,
                    Detail = string.Join(Environment.NewLine, new[]
                    {
                        $"Binding: {api.Formatted("bindingtype")}",
                        $"Function: {api.Bool("isfunction")}",
                        $"Custom steps: {api.Formatted("allowedcustomprocessingsteptype")}",
                        string.IsNullOrEmpty(api.Text("executeprivilegename")) ? null : $"Privilege: {api.Text("executeprivilegename")}"
                    }.Where(s => s != null))
                };
                node.IsMicrosoft = WorkflowReader.IsMicrosoftName(node.Message);
                yield return node;
            }
        }
    }
}

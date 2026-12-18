using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Readers
{
    /// <summary>
    /// Plugin steps (including Custom API steps, webhooks and service endpoints), their images, plugin types and assemblies.
    /// </summary>
    public class PluginStepReader : IEventSourceReader
    {
        /// <summary>Platform step that runs real-time workflows: replaced by the workflow nodes themselves.</summary>
        public const string SyncWorkflowPluginType = "Microsoft.Crm.ObjectModel.SyncWorkflowExecutionPlugin";

        public string SourceName => "Plugin steps";
        public int Order => 10;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var stepQuery = new QueryExpression("sdkmessageprocessingstep")
            {
                ColumnSet = new ColumnSet("name", "description", "stage", "mode", "rank", "filteringattributes", "statecode",
                    "supporteddeployment", "asyncautodelete", "impersonatinguserid", "eventhandler", "configuration",
                    "sdkmessageid", "sdkmessagefilterid", "ishidden", "ismanaged", "plugintypeid")
            };
            var msg = stepQuery.AddLink("sdkmessage", "sdkmessageid", "sdkmessageid");
            msg.EntityAlias = "msg";
            msg.Columns = new ColumnSet("name");
            if (!string.IsNullOrEmpty(query.Message))
                msg.LinkCriteria.AddCondition("name", ConditionOperator.Equal, query.Message);

            var flt = stepQuery.AddLink("sdkmessagefilter", "sdkmessagefilterid", "sdkmessagefilterid", JoinOperator.LeftOuter);
            flt.EntityAlias = "flt";
            flt.Columns = new ColumnSet("primaryobjecttypecode", "secondaryobjecttypecode");
            if (!query.IncludeDisabled)
                stepQuery.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);

            var steps = context.RetrieveAll(SourceName, stepQuery, ct);

            if (!string.IsNullOrEmpty(query.Entity))
                steps = steps.Where(s => string.Equals(s.Text("flt.primaryobjecttypecode"), query.Entity, StringComparison.OrdinalIgnoreCase)
                                         || string.IsNullOrEmpty(s.Text("flt.primaryobjecttypecode"))).ToList();

            var types = context.RetrieveAll(SourceName, new QueryExpression("plugintype")
            {
                ColumnSet = new ColumnSet("typename", "friendlyname", "name", "pluginassemblyid", "isworkflowactivity")
            }, ct).ToDictionary(t => t.Id);

            var assemblies = context.RetrieveAll(SourceName, new QueryExpression("pluginassembly")
            {
                ColumnSet = new ColumnSet("name", "version", "isolationmode", "sourcetype", "packageid")
            }, ct).ToDictionary(a => a.Id);

            var endpoints = context.TryRetrieveAll(SourceName, new QueryExpression("serviceendpoint")
            {
                ColumnSet = new ColumnSet("name", "contract", "url", "messageformat", "namespaceaddress", "path")
            }, ct).ToDictionary(e => e.Id);

            var packages = context.TryRetrieveAll(SourceName, new QueryExpression("pluginpackage")
            {
                ColumnSet = new ColumnSet("uniquename", "version")
            }, ct).ToDictionary(p => p.Id);

            var images = context.RetrieveAll(SourceName, new QueryExpression("sdkmessageprocessingstepimage")
            {
                ColumnSet = new ColumnSet("imagetype", "entityalias", "attributes", "messagepropertyname", "sdkmessageprocessingstepid")
            }, ct)
            .GroupBy(i => i.Get<EntityReference>("sdkmessageprocessingstepid")?.Id ?? Guid.Empty)
            .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var step in steps)
            {
                ct.ThrowIfCancellationRequested();
                var stage = step.OptionValue("stage", Stages.PostOperation);
                var isAsync = step.OptionValue("mode", 0) == 1;
                var entity = step.Text("flt.primaryobjecttypecode");
                var node = new EventNode
                {
                    Id = step.Id,
                    Kind = EventKind.PluginStep,
                    Name = step.Text("name"),
                    Description = step.Text("description"),
                    Entity = string.IsNullOrEmpty(entity) || entity == "none" ? "*" : entity,
                    Message = step.Text("msg.name"),
                    RegisteredStage = stage,
                    Stage = isAsync ? Stages.Async : stage,
                    Mode = isAsync ? ExecutionMode.Async : ExecutionMode.Sync,
                    Rank = step.Get<int?>("rank") ?? 1,
                    FilteringAttributes = EntityExtensions.SplitColumns(step.Text("filteringattributes")),
                    State = step.OptionValue("statecode", 0) == 0 ? NodeState.Active : NodeState.Disabled,
                    IsManaged = step.Bool("ismanaged"),
                    IsHidden = step.Bool("ishidden"),
                    AsyncAutoDelete = step.Bool("asyncautodelete"),
                    SupportedDeployment = step.Formatted("supporteddeployment"),
                    Configuration = step.Text("configuration"),
                    WritesSource = WritesSource.Unknown
                };

                var impersonating = step.Ref("impersonatinguserid");
                if (impersonating != null)
                {
                    node.ImpersonatingUserId = impersonating.Id;
                    node.RunAs = impersonating.Name ?? impersonating.Id.ToString();
                }
                else
                {
                    node.RunAs = Localization.L.T("RunAs.Caller");
                }

                var handler = step.Ref("eventhandler") ?? step.Ref("plugintypeid");
                if (handler != null && handler.LogicalName == "serviceendpoint" && endpoints.TryGetValue(handler.Id, out var ep))
                {
                    var contract = ep.Formatted("contract");
                    node.Kind = ep.OptionValue("contract") == 8 ? EventKind.Webhook : EventKind.ServiceEndpoint;
                    node.ServiceEndpoint = new ServiceEndpointInfo
                    {
                        Id = ep.Id,
                        Name = ep.Text("name"),
                        Contract = contract,
                        Url = ep.Text("url") ?? $"{ep.Text("namespaceaddress")}{ep.Text("path")}",
                        MessageFormat = ep.Formatted("messageformat")
                    };
                    node.TypeName = ep.Text("name");
                }
                else if (handler != null && types.TryGetValue(handler.Id, out var type))
                {
                    node.PluginTypeId = type.Id;
                    node.TypeName = type.Text("typename");
                    var assemblyRef = type.Ref("pluginassemblyid");
                    if (assemblyRef != null && assemblies.TryGetValue(assemblyRef.Id, out var asm))
                    {
                        node.AssemblyId = asm.Id;
                        node.AssemblyName = asm.Text("name");
                        node.AssemblyVersion = asm.Text("version");
                        node.IsolationMode = asm.Formatted("isolationmode");
                        node.AssemblySource = asm.Formatted("sourcetype");
                        var package = asm.Ref("packageid");
                        if (package != null)
                            node.PackageName = packages.TryGetValue(package.Id, out var p) ? $"{p.Text("uniquename")} {p.Text("version")}" : package.Name;
                    }
                }

                node.IsMicrosoft = node.IsHidden
                                   || (node.TypeName?.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ?? false)
                                   || (node.AssemblyName?.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase) ?? false);

                if (images.TryGetValue(step.Id, out var stepImages))
                {
                    node.Images = stepImages.Select(i => new ImageInfo
                    {
                        Type = (ImageType)i.OptionValue("imagetype", 0),
                        Alias = i.Text("entityalias"),
                        Attributes = EntityExtensions.SplitColumns(i.Text("attributes")),
                        MessagePropertyName = i.Text("messagepropertyname")
                    }).ToList();
                }

                yield return node;
            }
        }
    }
}

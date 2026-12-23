using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Sources;

namespace EventPipelineInspector.Dataverse
{
    // Each reader runs the Dataverse queries of one source and turns the rows into the plain records of the core;
    // the conversion into EventNode is done by the core (EventPipelineInspector.Core.Sources).

    /// <summary>Plugin steps (including Custom API steps, webhooks and service endpoints), their images, plugin types and assemblies.</summary>
    public class PluginStepReader : IEventSourceReader
    {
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

            var steps = context.RetrieveAll(SourceName, stepQuery, ct).Select(s => new PluginStepRecord
            {
                Id = s.Id,
                Name = s.Text("name"),
                Description = s.Text("description"),
                Stage = s.Option("stage"),
                Mode = s.Option("mode"),
                Rank = s.Get<int?>("rank"),
                FilteringAttributes = s.Text("filteringattributes"),
                StateCode = s.Option("statecode"),
                IsManaged = s.Bool("ismanaged"),
                IsHidden = s.Bool("ishidden"),
                AsyncAutoDelete = s.Bool("asyncautodelete"),
                SupportedDeployment = s.Formatted("supporteddeployment"),
                Configuration = s.Text("configuration"),
                ImpersonatingUser = s.Ref("impersonatinguserid").ToRecordRef(),
                EventHandler = s.Ref("eventhandler").ToRecordRef(),
                PluginType = s.Ref("plugintypeid").ToRecordRef(),
                MessageName = s.Text("msg.name"),
                PrimaryEntity = s.Text("flt.primaryobjecttypecode")
            }).ToList();

            var types = context.RetrieveAll(SourceName, new QueryExpression("plugintype")
            {
                ColumnSet = new ColumnSet("typename", "friendlyname", "name", "pluginassemblyid", "isworkflowactivity")
            }, ct).Select(PluginType).ToList();

            var assemblies = context.RetrieveAll(SourceName, new QueryExpression("pluginassembly")
            {
                ColumnSet = new ColumnSet("name", "version", "isolationmode", "sourcetype", "packageid")
            }, ct).Select(a => new PluginAssemblyRecord
            {
                Id = a.Id,
                Name = a.Text("name"),
                Version = a.Text("version"),
                IsolationMode = a.Formatted("isolationmode"),
                SourceType = a.Formatted("sourcetype"),
                Package = a.Ref("packageid").ToRecordRef()
            }).ToList();

            var endpoints = context.TryRetrieveAll(SourceName, new QueryExpression("serviceendpoint")
            {
                ColumnSet = new ColumnSet("name", "contract", "url", "messageformat", "namespaceaddress", "path")
            }, ct).Select(e => new ServiceEndpointRecord
            {
                Id = e.Id,
                Name = e.Text("name"),
                ContractCode = e.Option("contract"),
                Contract = e.Formatted("contract"),
                Url = e.Text("url"),
                NamespaceAddress = e.Text("namespaceaddress"),
                Path = e.Text("path"),
                MessageFormat = e.Formatted("messageformat")
            }).ToList();

            var packages = context.TryRetrieveAll(SourceName, new QueryExpression("pluginpackage")
            {
                ColumnSet = new ColumnSet("uniquename", "version")
            }, ct).Select(p => new PluginPackageRecord { Id = p.Id, UniqueName = p.Text("uniquename"), Version = p.Text("version") }).ToList();

            var images = context.RetrieveAll(SourceName, new QueryExpression("sdkmessageprocessingstepimage")
            {
                ColumnSet = new ColumnSet("imagetype", "entityalias", "attributes", "messagepropertyname", "sdkmessageprocessingstepid")
            }, ct).Select(i => new StepImageRecord
            {
                StepId = i.Get<EntityReference>("sdkmessageprocessingstepid")?.Id ?? Guid.Empty,
                ImageType = i.Option("imagetype"),
                EntityAlias = i.Text("entityalias"),
                Attributes = i.Text("attributes"),
                MessagePropertyName = i.Text("messagepropertyname")
            }).ToList();

            foreach (var node in PluginStepNodes.Build(steps, types, assemblies, endpoints, packages, images, query))
            {
                ct.ThrowIfCancellationRequested();
                yield return node;
            }
        }

        internal static PluginTypeRecord PluginType(Entity t)
            => new PluginTypeRecord { Id = t.Id, TypeName = t.Text("typename"), PluginAssembly = t.Ref("pluginassemblyid").ToRecordRef() };
    }

    /// <summary>
    /// Loads the workflow table once (classic workflows, business rules and cloud flows) for the readers that need it.
    /// The table is read directly, never through solutioncomponent: flows and workflows outside any solution are included.
    /// </summary>
    internal static class WorkflowStore
    {
        public static List<WorkflowRecord> Get(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var lazy = context.GetOrAdd(SharedItems.Workflows, () => new Lazy<List<WorkflowRecord>>(() => Load(context, query, ct), LazyThreadSafetyMode.ExecutionAndPublication));
            return lazy.Value;
        }

        private static List<WorkflowRecord> Load(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var q = new QueryExpression("workflow")
            {
                ColumnSet = new ColumnSet("name", "uniquename", "description", "category", "mode", "type", "primaryentity",
                    "triggeroncreate", "triggerondelete", "triggeronupdateattributelist", "createstage", "updatestage",
                    "deletestage", "runas", "scope", "statecode", "statuscode", "ismanaged", "rank", "ownerid",
                    "xaml", "clientdata", "workflowidunique", "resourceid", "ondemand", "subprocess", "createdby", "solutionid")
            };
            q.Criteria.AddCondition("type", ConditionOperator.Equal, 1);
            q.Criteria.AddCondition("category", ConditionOperator.In, WorkflowNodes.CategoryWorkflow, WorkflowNodes.CategoryBusinessRule, WorkflowNodes.CategoryCloudFlow);
            if (!query.IncludeDisabled)
                q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 1);
            return context.RetrieveAll("Workflows", q, ct).Select(w => new WorkflowRecord
            {
                Id = w.Id,
                Name = w.Text("name"),
                UniqueName = w.Text("uniquename"),
                Description = w.Text("description"),
                Category = w.Option("category"),
                Mode = w.Option("mode"),
                PrimaryEntity = w.Text("primaryentity"),
                TriggerOnCreate = w.Bool("triggeroncreate"),
                TriggerOnDelete = w.Bool("triggerondelete"),
                TriggerOnUpdateAttributeList = w.Text("triggeronupdateattributelist"),
                CreateStage = w.Option("createstage"),
                UpdateStage = w.Option("updatestage"),
                DeleteStage = w.Option("deletestage"),
                RunAs = w.Option("runas"),
                Scope = w.Option("scope"),
                ScopeLabel = w.Formatted("scope"),
                StateCode = w.Option("statecode"),
                IsManaged = w.Bool("ismanaged"),
                Rank = w.Get<int?>("rank"),
                Owner = w.Ref("ownerid").ToRecordRef(),
                Xaml = w.Text("xaml"),
                ClientData = w.Text("clientdata"),
                WorkflowIdUnique = w.Get<Guid?>("workflowidunique"),
                ResourceId = w.Get<Guid?>("resourceid")
            }).ToList();
        }

        /// <summary>Entity set names (accounts) and logical names, mapped to the logical name (account).</summary>
        public static IReadOnlyDictionary<string, string> EntitySetNames(ReadContext context)
            => context.Items.TryGetValue("entitysets", out var v)
                ? (Dictionary<string, string>)v
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Classic workflows, real-time (sync) and background (async).</summary>
    public class WorkflowReader : IEventSourceReader
    {
        public string SourceName => "Classic workflows";
        public int Order => 20;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
            => Cancellable(WorkflowNodes.Build(WorkflowStore.Get(context, query, ct), query), ct);

        internal static IEnumerable<EventNode> Cancellable(IEnumerable<EventNode> nodes, CancellationToken ct)
        {
            foreach (var node in nodes)
            {
                ct.ThrowIfCancellationRequested();
                yield return node;
            }
        }
    }

    /// <summary>Business rules (entity scope on the server, form scope in the form).</summary>
    public class BusinessRuleReader : IEventSourceReader
    {
        public string SourceName => "Business rules";
        public int Order => 40;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var workflows = WorkflowStore.Get(context, query, ct);
            if (BusinessRuleNodes.Rules(workflows, query).Count == 0) return Enumerable.Empty<EventNode>();

            var triggerQuery = new QueryExpression("processtrigger") { ColumnSet = new ColumnSet("processid", "scope", "formid", "event", "primaryentitytypecode") };
            if (!string.IsNullOrEmpty(query.Entity))
                triggerQuery.Criteria.AddCondition("primaryentitytypecode", ConditionOperator.Equal, query.Entity);
            var triggers = context.TryRetrieveAll(SourceName, triggerQuery, ct)
                .Select(t => new ProcessTriggerRecord { ProcessId = t.Ref("processid")?.Id ?? Guid.Empty, Scope = t.Option("scope"), Form = t.Ref("formid").ToRecordRef() })
                .ToList();
            return WorkflowReader.Cancellable(BusinessRuleNodes.Build(workflows, triggers, query), ct);
        }
    }

    /// <summary>Cloud flows triggered by Dataverse: workflow.clientdata crossed with callbackregistration.</summary>
    public class CloudFlowReader : IEventSourceReader
    {
        public string SourceName => "Cloud flows";
        public int Order => 30;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!context.IsOnline)
            {
                context.Warnings.Add(Core.Localization.L.T("Warning.OnPremNoFlows"));
                return Enumerable.Empty<EventNode>();
            }

            var callbackQuery = new QueryExpression("callbackregistration") { ColumnSet = new ColumnSet(true) };
            if (!string.IsNullOrEmpty(query.Entity))
                callbackQuery.Criteria.AddCondition("entityname", ConditionOperator.Equal, query.Entity);
            var callbacks = context.TryRetrieveAll(SourceName, callbackQuery, ct)
                .Select(c => new CallbackRegistrationRecord
                {
                    Id = c.Id,
                    Name = c.Text("name"),
                    EntityName = c.Text("entityname"),
                    Message = c.Option("message"),
                    FilteringAttributes = c.Text("filteringattributes"),
                    FilterExpression = c.Text("filterexpression"),
                    Scope = c.Option("scope"),
                    RunAs = c.Option("runas"),
                    CreatedByName = c.Ref("createdby")?.Name,
                    AttributeValues = c.Attributes.Values.Select(v => v is EntityReference r ? r.Id.ToString() : v?.ToString()).ToList()
                })
                .ToList();

            return WorkflowReader.Cancellable(CloudFlowNodes.Build(WorkflowStore.Get(context, query, ct), callbacks, WorkflowStore.EntitySetNames(context), query), ct);
        }
    }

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
                .Select(PluginStepReader.PluginType).ToList();

            var apis = context.TryRetrieveAll(SourceName, q, ct).Select(api => new CustomApiRecord
            {
                Id = api.Id,
                UniqueName = api.Text("uniquename"),
                DisplayName = api.Text("displayname"),
                Description = api.Text("description"),
                PluginType = api.Ref("plugintypeid").ToRecordRef(),
                BindingType = api.Formatted("bindingtype"),
                BoundEntityLogicalName = api.Text("boundentitylogicalname"),
                IsFunction = api.Bool("isfunction"),
                AllowedCustomProcessingStepType = api.Formatted("allowedcustomprocessingsteptype"),
                IsManaged = api.Bool("ismanaged"),
                ExecutePrivilegeName = api.Text("executeprivilegename")
            }).ToList();
            return WorkflowReader.Cancellable(CustomApiNodes.Build(apis, types), ct);
        }
    }

    /// <summary>Duplicate detection rules (informational).</summary>
    public class DuplicateDetectionRuleReader : IEventSourceReader
    {
        public string SourceName => "Duplicate detection rules";
        public int Order => 60;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeInformational) return Enumerable.Empty<EventNode>();
            var q = new QueryExpression("duplicaterule")
            {
                ColumnSet = new ColumnSet("name", "description", "baseentityname", "matchingentityname", "statecode", "statuscode", "excludeinactiverecords", "ismanaged")
            };
            if (!string.IsNullOrEmpty(query.Entity)) q.Criteria.AddCondition("baseentityname", ConditionOperator.Equal, query.Entity);
            var rules = context.TryRetrieveAll(SourceName, q, ct).Select(r => new DuplicateRuleRecord
            {
                Id = r.Id,
                Name = r.Text("name"),
                Description = r.Text("description"),
                BaseEntityName = r.Text("baseentityname"),
                MatchingEntityName = r.Text("matchingentityname"),
                StateCode = r.Option("statecode"),
                IsManaged = r.Bool("ismanaged")
            }).ToList();
            if (rules.Count == 0) return Enumerable.Empty<EventNode>();

            var conditions = context.TryRetrieveAll(SourceName, new QueryExpression("duplicaterulecondition")
            {
                ColumnSet = new ColumnSet("baseattributename", "matchingattributename", "operatorcode", "regardingobjectid")
            }, ct).Select(c => new DuplicateRuleConditionRecord { RuleId = c.Ref("regardingobjectid")?.Id ?? Guid.Empty, BaseAttributeName = c.Text("baseattributename") }).ToList();
            return InformationalNodes.DuplicateRules(rules, conditions, query);
        }
    }

    /// <summary>Service level agreements (informational).</summary>
    public class SlaReader : IEventSourceReader
    {
        public string SourceName => "SLA";
        public int Order => 61;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeInformational) return Enumerable.Empty<EventNode>();
            var otc = context.Items.TryGetValue("otc", out var map) ? (Dictionary<int, string>)map : new Dictionary<int, string>();
            var slas = context.TryRetrieveAll(SourceName, new QueryExpression("sla")
            {
                ColumnSet = new ColumnSet("name", "description", "primaryentityotc", "statecode", "isdefault", "slaversion", "applicablefrom", "ismanaged", "workflowid")
            }, ct).Select(s => new SlaRecord
            {
                Id = s.Id,
                Name = s.Text("name"),
                Description = s.Text("description"),
                PrimaryEntityOtc = s.Get<int?>("primaryentityotc"),
                StateCode = s.Option("statecode"),
                IsDefault = s.Bool("isdefault"),
                SlaVersion = s.Formatted("slaversion"),
                ApplicableFrom = s.Text("applicablefrom"),
                IsManaged = s.Bool("ismanaged")
            }).ToList();
            return InformationalNodes.Slas(slas, otc, query);
        }
    }

    /// <summary>Routing rule sets (cases, informational).</summary>
    public class RoutingRuleReader : IEventSourceReader
    {
        public string SourceName => "Routing rules";
        public int Order => 62;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeInformational) return Enumerable.Empty<EventNode>();
            if (!string.IsNullOrEmpty(query.Entity) && query.Entity != "incident") return Enumerable.Empty<EventNode>();
            var rules = context.TryRetrieveAll(SourceName, new QueryExpression("routingrule")
            {
                ColumnSet = new ColumnSet("name", "description", "statecode", "ismanaged")
            }, ct).Select(r => new RoutingRuleRecord { Id = r.Id, Name = r.Text("name"), Description = r.Text("description"), StateCode = r.Option("statecode"), IsManaged = r.Bool("ismanaged") }).ToList();
            return InformationalNodes.RoutingRules(rules, query);
        }
    }

    /// <summary>Form JavaScript (OnLoad, OnSave, OnChange): client side, shown in a separate tab.</summary>
    public class FormScriptReader : IEventSourceReader
    {
        public string SourceName => "Form scripts";
        public int Order => 70;

        public IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            if (!query.IncludeClientScripts) return Enumerable.Empty<EventNode>();
            var q = new QueryExpression("systemform")
            {
                ColumnSet = new ColumnSet("name", "objecttypecode", "type", "formxml", "formactivationstate", "ismanaged")
            };
            q.Criteria.AddCondition("type", ConditionOperator.In, 2, 7); // main, quick create
            if (!string.IsNullOrEmpty(query.Entity)) q.Criteria.AddCondition("objecttypecode", ConditionOperator.Equal, query.Entity);

            var forms = context.TryRetrieveAll(SourceName, q, ct).Select(f => new SystemFormRecord
            {
                Id = f.Id,
                Name = f.Text("name"),
                ObjectTypeCode = f.Text("objecttypecode"),
                Type = f.Formatted("type"),
                FormXml = f.Text("formxml"),
                FormActivationState = f.Option("formactivationstate"),
                IsManaged = f.Bool("ismanaged")
            }).ToList();
            return WorkflowReader.Cancellable(InformationalNodes.FormScripts(forms, query), ct);
        }
    }
}

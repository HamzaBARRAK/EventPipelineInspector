using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>
    /// Offline demonstration environment with deliberate traps (duplicate rank, workflow → Update loop, unfiltered flow,
    /// async step without auto delete, impersonation of a disabled user...). Used by the tests and the "Demo" button.
    /// </summary>
    public static class DemoEnvironment
    {
        private static int seed;

        private static Guid Id(int n) => new Guid(n, 0, 0, new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 });

        public static EnvironmentSnapshot Create()
        {
            seed = 0;
            var s = new EnvironmentSnapshot
            {
                EnvironmentName = "contoso-demo",
                EnvironmentUrl = "https://contoso-demo.crm4.dynamics.com",
                OrganizationId = new Guid("11111111-2222-3333-4444-555555555555"),
                OrganizationVersion = "9.2.25000.0",
                ToolVersion = EventGraphBuilder.ToolVersion,
                IsSystemAdministrator = true,
                Entities =
                {
                    new EntityInfo { LogicalName = "account", DisplayName = "Account", ObjectTypeCode = 1, EntitySetName = "accounts" },
                    new EntityInfo { LogicalName = "contact", DisplayName = "Contact", ObjectTypeCode = 2, EntitySetName = "contacts" },
                    new EntityInfo { LogicalName = "task", DisplayName = "Task", ObjectTypeCode = 4212, EntitySetName = "tasks" }
                },
                Solutions =
                {
                    new SolutionInfo { Id = Id(900), UniqueName = "ContosoCore", FriendlyName = "Contoso Core", IsManaged = true, Version = "1.4.0.0" }
                }
            };

            var core = new List<string> { "Contoso Core" };
            var coreIds = new List<Guid> { Id(900) };

            Plugin(s, "account", "Update", Stages.PreOperation, 1, "Contoso.Plugins.Account.ValidateVat", new[] { "vatnumber" }, n =>
            {
                n.Solutions = core; n.SolutionIds = coreIds; n.IsManaged = true;
                n.Statistics = new ExecutionStatistics { AverageExecuteTimeMs = 45, ExecuteCount = 12000, FailureCount = 30 };
                n.WritesSource = WritesSource.AssemblyScan; // read in the assembly: writes nothing
            });
            Workflow(s, "account", "Update", true, Stages.PreOperation, 1, "Recalculate segment", new[] { "revenue" }, writes: new[] { "customertypecode" });
            // "Update record" step inside "If revenue > 1,000,000".
            var segment = s.Nodes.Last();
            segment.WriteGroups.Add(new WriteGroup
            {
                Entity = "account",
                Columns = { "customertypecode" },
                Condition = ConditionNode.Compare("revenue", "GreaterThan", "1000000")
            });
            Plugin(s, "account", "Update", Stages.PreOperation, 2, "Contoso.Plugins.Account.CalculateCreditLimit", new[] { "revenue", "numberofemployees" }, n =>
            {
                n.Writes = new List<string> { "creditlimit" };
                n.WritesSource = WritesSource.Annotation;
                n.Images.Add(new ImageInfo { Type = ImageType.PreImage, Alias = "pre", Attributes = { "revenue", "creditlimit" } });
                n.Statistics = new ExecutionStatistics { AverageExecuteTimeMs = 3400, ExecuteCount = 9000, FailureCount = 12 };
                n.Solutions = core; n.SolutionIds = coreIds; n.IsManaged = true;
            });
            Plugin(s, "account", "Update", Stages.PostOperation, 1, "Contoso.Plugins.Account.SyncToErp", Array.Empty<string>(), n =>
            {
                n.Statistics = new ExecutionStatistics { AverageExecuteTimeMs = 850, ExecuteCount = 15000, FailureCount = 1500 };
            });
            Plugin(s, "account", "Update", Stages.PostOperation, 5, "Contoso.Plugins.Account.RollupToParent", new[] { "revenue" }, n =>
            {
                n.Writes = new List<string> { "revenue" };
                n.WritesSource = WritesSource.Annotation;
                n.Detail = "Adds the revenue of child accounts to the parent account.";
            });
            Plugin(s, "account", "Update", Stages.PostOperation, 10, "ERP webhook", new[] { "name", "accountnumber" }, n =>
            {
                n.Kind = EventKind.Webhook;
                n.TypeName = "ERP webhook";
                n.AssemblyName = null;
                n.ServiceEndpoint = new ServiceEndpointInfo { Id = Id(800), Name = "ERP webhook", Contract = "Webhook", Url = "https://erp.contoso.com/hooks/account", MessageFormat = "JSON" };
            });
            Plugin(s, "account", "Update", Stages.Async, 1, "Contoso.Plugins.Account.AuditTrail", new[] { "creditlimit", "revenue" }, n =>
            {
                n.Mode = ExecutionMode.Async;
                n.RegisteredStage = Stages.PostOperation;
                n.AsyncAutoDelete = false;
                n.Images.Add(new ImageInfo { Type = ImageType.PostImage, Alias = "post" });
                n.CreatesRecords = new List<string> { "task" };
                n.WritesSource = WritesSource.Annotation;
            });
            Plugin(s, "account", "Update", Stages.PostOperation, 20, "Contoso.Plugins.Account.LegacyScoring", new[] { "industrycode" }, n =>
            {
                n.State = NodeState.Disabled;
                n.Solutions = core; n.SolutionIds = coreIds; n.IsManaged = true;
            });
            Plugin(s, "account", "Assign", Stages.PostOperation, 1, "Contoso.Plugins.Account.ShareWithTeam", Array.Empty<string>(), _ => { });
            Plugin(s, "account", "Retrieve", Stages.PostOperation, 1, "Contoso.Plugins.Account.MaskIban", Array.Empty<string>(), _ => { });
            Plugin(s, "account", "Create", Stages.PreOperation, 1, "Contoso.Plugins.Account.ValidateVat", Array.Empty<string>(), _ => { });
            Plugin(s, "account", "Create", Stages.PostOperation, 1, "Contoso.Plugins.Account.CreateWelcomeTask", Array.Empty<string>(), n =>
            {
                n.CreatesRecords = new List<string> { "task" };
                n.WritesSource = WritesSource.Annotation;
            });

            Workflow(s, "account", "Update", false, Stages.Async, 1, "Notify the account manager", new[] { "ownerid" }, impersonationDisabled: true);
            Workflow(s, "account", "Create", false, Stages.Async, 1, "Notify the account manager", Array.Empty<string>(), impersonationDisabled: true);

            Flow(s, "account", "Update", "Teams synchronization", Array.Empty<string>(), null, 4, n =>
            {
                n.WritesOtherTables["contact"] = new List<string> { "description" };
            });
            Flow(s, "account", "Update", "Key account alert", new[] { "revenue" }, "revenue gt 1000000", 4, n =>
            {
                n.Writes = new List<string> { "description" };
            });
            Flow(s, "account", "Update", "Dataverse subscription 7f3c… (created by Julie Martin)", new[] { "telephone1" }, null, 1, n =>
            {
                n.WorkflowId = null;
                n.OutsideSolution = true;
                n.Detail = Localization.L.T("Flow.UnmatchedDetail");
            });

            var rule = Node(s, EventKind.BusinessRule, "account", "Update", "Credit limit required", Stages.PreOperation, 0, ExecutionMode.Sync);
            rule.Reads = new List<string> { "creditlimit", "customertypecode" };
            rule.Writes = new List<string> { "creditonhold" };
            rule.WritesSource = WritesSource.Definition;
            rule.Scope = "Entity";
            rule.Detail = Localization.L.T("BusinessRule.PositionHypothesis");

            var js = Node(s, EventKind.FormScript, "account", "Update", "Contoso.Account.onRevenueChange", 0, 0, ExecutionMode.Client);
            js.ClientEvent = "onchange (revenue)";
            js.Reads = new List<string> { "revenue" };
            js.TypeName = "contoso_/js/account.js";

            Plugin(s, "contact", "Update", Stages.PostOperation, 1, "Contoso.Plugins.Contact.PropagateToAccount", new[] { "description" }, n =>
            {
                n.WritesOtherTables["account"] = new List<string> { "revenue" };
                n.WritesSource = WritesSource.Annotation;
            });
            Plugin(s, "task", "Create", Stages.PostOperation, 1, "Contoso.Plugins.Task.AssignToQueue", Array.Empty<string>(), n => n.WritesSource = WritesSource.AssemblyScan);
            Plugin(s, "contact", "Assign", Stages.PostOperation, 1, "Contoso.Plugins.Contact.NotifyNewOwner", Array.Empty<string>(), n => n.WritesSource = WritesSource.AssemblyScan);

            // Account → contacts: owner and deletion cascade to the contacts of the account.
            s.Relationships["account"] = new List<RelationshipCascade>
            {
                new RelationshipCascade { SchemaName = "contact_customer_accounts", ReferencedEntity = "account", ReferencingEntity = "contact", ReferencingAttribute = "parentcustomerid", Assign = "Cascade", Delete = "Cascade" },
                new RelationshipCascade { SchemaName = "Account_Tasks", ReferencedEntity = "account", ReferencingEntity = "task", ReferencingAttribute = "regardingobjectid", Assign = "Cascade", Delete = "Cascade" }
            };
            s.Relationships["contact"] = new List<RelationshipCascade>();
            s.Relationships["task"] = new List<RelationshipCascade>();

            s.Columns["account"] = new[]
            {
                ("accountnumber", "Account Number"), ("creditlimit", "Credit Limit"), ("creditonhold", "Credit Hold"),
                ("customertypecode", "Relationship Type"), ("description", "Description"), ("industrycode", "Industry"),
                ("name", "Account Name"), ("new_costs", "Costs"), ("new_margin", "Margin"), ("numberofemployees", "Employees"),
                ("ownerid", "Owner"), ("revenue", "Annual Revenue"), ("statecode", "Status"), ("statuscode", "Status Reason"),
                ("telephone1", "Main Phone"), ("vatnumber", "VAT number")
            }.Select(c => new ColumnInfo { LogicalName = c.Item1, DisplayName = c.Item2, IsValidForUpdate = true, SourceType = c.Item1 == "new_margin" ? 1 : 0 }).ToList();
            s.Columns["contact"] = new[] { "description", "firstname", "lastname", "parentcustomerid" }
                .Select(c => new ColumnInfo { LogicalName = c, DisplayName = c, IsValidForUpdate = true }).ToList();
            s.Columns["task"] = new[] { "subject", "regardingobjectid" }
                .Select(c => new ColumnInfo { LogicalName = c, DisplayName = c, IsValidForUpdate = true }).ToList();

            return s;
        }

        private static EventNode Node(EnvironmentSnapshot s, EventKind kind, string entity, string message, string name, int stage, int rank, ExecutionMode mode)
        {
            var node = new EventNode
            {
                Id = Id(++seed),
                Kind = kind,
                Entity = entity,
                Message = message,
                Name = name,
                Stage = stage,
                RegisteredStage = stage == Stages.Async ? Stages.PostOperation : stage,
                Rank = rank,
                Mode = mode,
                State = NodeState.Active,
                RunAs = Localization.L.T("RunAs.Caller")
            };
            s.Nodes.Add(node);
            return node;
        }

        private static void Plugin(EnvironmentSnapshot s, string entity, string message, int stage, int rank, string typeName, string[] filter, Action<EventNode> configure)
        {
            var n = Node(s, EventKind.PluginStep, entity, message, $"{typeName}: {message} of {entity}", stage, rank, stage == Stages.Async ? ExecutionMode.Async : ExecutionMode.Sync);
            n.TypeName = typeName;
            n.PluginTypeId = Id(500 + seed);
            n.AssemblyName = "Contoso.Plugins";
            n.AssemblyVersion = "1.4.0.0";
            n.IsolationMode = "Sandbox";
            n.AsyncAutoDelete = true;
            n.FilteringAttributes = filter.ToList();
            configure(n);
        }

        private static void Workflow(EnvironmentSnapshot s, string entity, string message, bool realtime, int stage, int rank, string name, string[] trigger,
            string[] writes = null, bool impersonationDisabled = false)
        {
            var n = Node(s, realtime ? EventKind.RealtimeWorkflow : EventKind.BackgroundWorkflow, entity, message, name,
                realtime ? stage : Stages.Async, rank, realtime ? ExecutionMode.Sync : ExecutionMode.Async);
            n.WorkflowId = n.Id;
            n.WorkflowCategory = 0;
            n.TriggerAttributes = trigger.ToList();
            n.FilteringAttributes = trigger.ToList();
            n.Writes = (writes ?? Array.Empty<string>()).ToList();
            n.WritesSource = WritesSource.Definition;
            n.RunAs = Localization.L.T("RunAs.Owner");
            if (impersonationDisabled)
            {
                n.ImpersonatingUserId = Id(700);
                n.RunAs = "Paul Durand";
                n.RunAsUserIsValid = false;
            }
        }

        private static void Flow(EnvironmentSnapshot s, string entity, string message, string name, string[] filter, string expression, int scope, Action<EventNode> configure)
        {
            var n = Node(s, EventKind.CloudFlow, entity, message, name, Stages.Async, 1, ExecutionMode.Async);
            n.WorkflowId = n.Id;
            n.WorkflowCategory = 5;
            n.FilteringAttributes = filter.ToList();
            n.FilterExpression = expression;
            n.ScopeCode = scope;
            n.Scope = Readers.CloudFlowReader.ScopeLabel(scope);
            n.SubscriptionConfirmed = true;
            n.WritesSource = WritesSource.Definition;
            n.RunAs = Localization.L.T("RunAs.FlowOwner");
            configure(n);
        }
    }
}

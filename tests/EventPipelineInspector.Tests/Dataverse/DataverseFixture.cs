using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;

namespace EventPipelineInspector.Tests.Dataverse
{
    /// <summary>
    /// Fixed Dataverse rows covering every reader and enricher: plugin steps (images, webhooks, service endpoints, packages,
    /// impersonation, hidden and Microsoft steps), classic workflows (the XAML corpus, child workflows, custom activities),
    /// business rules of every scope, cloud flows (matched and unmatched subscriptions, entity set names), Custom APIs,
    /// duplicate detection rules, SLA, routing rules, form scripts, statistics, solutions, users, teams, layers and metadata.
    /// </summary>
    internal static class DataverseFixture
    {
        public static readonly Guid DisabledUser = G(0x1001), ActiveUser = G(0x1002), Team = G(0x1003);
        public static readonly Guid ContosoCore = G(0x2001), DefaultSolution = G(0x2002), ContosoExtensions = G(0x2003);

        private static string DataDirectory([CallerFilePath] string source = null) => Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(source)), "Data");

        private static Guid G(int n) => new Guid($"00000000-0000-0000-0000-{n:x12}");

        public static FakeOrganizationService Create()
        {
            var s = new FakeOrganizationService();
            Organization(s);
            PluginSteps(s);
            Workflows(s);
            Flows(s);
            Others(s);
            Enrichment(s);
            Metadata(s);
            return s;
        }

        // ---- Plugin steps ----

        private static void PluginSteps(FakeOrganizationService s)
        {
            s.Add(Row("pluginassembly", G(0x3001), ("name", "Contoso.Plugins"), ("version", "1.0.0.0"), ("isolationmode", Opt(2, "Sandbox")), ("sourcetype", Opt(0, "Database"))));
            s.Add(Row("pluginassembly", G(0x3002), ("name", "Contoso.Package.Plugins"), ("version", "1.2.0.0"), ("isolationmode", Opt(2, "Sandbox")), ("sourcetype", Opt(0, "Database")), ("packageid", Ref("pluginpackage", G(0x3101), "contoso_Plugins"))));
            s.Add(Row("pluginassembly", G(0x3003), ("name", "Microsoft.Crm.ObjectModel"), ("version", "9.0.0.0"), ("isolationmode", Opt(1, "None")), ("sourcetype", Opt(0, "Database"))));
            s.Add(Row("pluginassembly", G(0x3004), ("name", "Microsoft.Dynamics.Sales.Plugins"), ("version", "9.1.0.0"), ("isolationmode", Opt(2, "Sandbox")), ("sourcetype", Opt(0, "Database")), ("packageid", Ref("pluginpackage", G(0x3199), "msdyn_Missing"))));
            s.Add(Row("pluginpackage", G(0x3101), ("uniquename", "contoso_Plugins"), ("version", "1.2.0")));

            s.Add(Row("plugintype", G(0x4001), ("typename", "Contoso.Plugins.SetSegment"), ("name", "SetSegment"), ("pluginassemblyid", Ref("pluginassembly", G(0x3001), "Contoso.Plugins")), ("isworkflowactivity", false)));
            s.Add(Row("plugintype", G(0x4002), ("typename", "Contoso.Plugins.ValidateVat"), ("name", "ValidateVat"), ("pluginassemblyid", Ref("pluginassembly", G(0x3001), "Contoso.Plugins")), ("isworkflowactivity", false)));
            s.Add(Row("plugintype", G(0x4003), ("typename", "Contoso.Package.Plugins.SyncToErp"), ("pluginassemblyid", Ref("pluginassembly", G(0x3002), "Contoso.Package.Plugins")), ("isworkflowactivity", false)));
            s.Add(Row("plugintype", G(0x4004), ("typename", "Microsoft.Crm.ObjectModel.SyncWorkflowExecutionPlugin"), ("pluginassemblyid", Ref("pluginassembly", G(0x3003), "Microsoft.Crm.ObjectModel")), ("isworkflowactivity", false)));
            s.Add(Row("plugintype", G(0x4005), ("typename", "Contoso.Workflows.ComputeScore"), ("pluginassemblyid", Ref("pluginassembly", G(0x3001), "Contoso.Plugins")), ("isworkflowactivity", true), ("assemblyname", "Contoso.Plugins")));
            s.Add(Row("plugintype", G(0x4006), ("typename", "Microsoft.Dynamics.Sales.Plugins.OpportunityRollup"), ("pluginassemblyid", Ref("pluginassembly", G(0x3004), "Microsoft.Dynamics.Sales.Plugins")), ("isworkflowactivity", false)));
            s.Add(Row("plugintype", G(0x4007), ("typename", "Contoso.Plugins.Recalculate"), ("pluginassemblyid", Ref("pluginassembly", G(0x3001), "Contoso.Plugins")), ("isworkflowactivity", false)));

            s.Add(Row("serviceendpoint", G(0x5001), ("name", "Contoso ERP webhook"), ("contract", Opt(8, "Webhook")), ("url", "https://erp.contoso.example/hooks/account"), ("messageformat", Opt(2, "JSON"))));
            s.Add(Row("serviceendpoint", G(0x5002), ("name", "Contoso queue"), ("contract", Opt(1, "Queue")), ("namespaceaddress", "sb://contoso.servicebus.windows.net/"), ("path", "contacts"), ("messageformat", Opt(1, ".NETBinary"))));

            Step(s, 0x6001, "Contoso.Plugins.SetSegment: Update of account", "account", "Update", 20, 0, 1, "revenue,industrycode", 0, Ref("plugintype", G(0x4001), "SetSegment"), managed: true);
            Step(s, 0x6002, "Contoso.Plugins.ValidateVat: Create of account", "account", "Create", 10, 0, 2, null, 0, Ref("plugintype", G(0x4002), "ValidateVat"),
                impersonating: Ref("systemuser", DisabledUser, null), description: "Checks the VAT number");
            Step(s, 0x6003, "Contoso.Package.Plugins.SyncToErp: Update of account", "account", "Update", 40, 1, 1, "name; telephone1 ;NAME", 1, Ref("plugintype", G(0x4003), null), autoDelete: true);
            Step(s, 0x6004, "ERP webhook: Update of account", "account", "Update", 40, 1, 1, "name", 0, null, handler: Ref("serviceendpoint", G(0x5001), "Contoso ERP webhook"));
            Step(s, 0x6005, "Queue: Create of contact", "contact", "Create", 40, 1, 1, null, 0, null, handler: Ref("serviceendpoint", G(0x5002), "Contoso queue"));
            Step(s, 0x6006, "ObjectModel Implementation", "account", "Update", 40, 0, 1, null, 0, Ref("plugintype", G(0x4004), null));
            Step(s, 0x6007, "Generic association step", null, "Associate", 40, 0, 1, null, 0, Ref("plugintype", G(0x4002), "ValidateVat"), hidden: true);
            Step(s, 0x6008, "Opportunity rollup", "opportunity", "Update", 40, 0, 1, "estimatedvalue", 0, Ref("plugintype", G(0x4006), null), managed: true);
            Step(s, 0x6009, "Recalculate custom API step", "account", "new_Recalculate", 40, 0, 1, null, 0, Ref("plugintype", G(0x4007), null));
            Step(s, 0x600a, "Step without rank", "none", "Delete", null, null, null, null, null, null, handlerMissingType: Ref("plugintype", G(0x4999), "Removed type"));

            Image(s, 0x7001, 0x6001, 0, "PreImage", "revenue,industrycode", "Target");
            Image(s, 0x7002, 0x6001, 1, "PostImage", null, "Target");
            Image(s, 0x7003, 0x6003, 2, "Both", "name", "Target");
        }

        private static void Step(FakeOrganizationService s, int id, string name, string entity, string message, int? stage, int? mode, int? rank, string filtering,
            int? state, EntityReference type, EntityReference impersonating = null, EntityReference handler = null, bool managed = false, bool hidden = false,
            bool autoDelete = false, string description = null, EntityReference handlerMissingType = null)
        {
            var row = Row("sdkmessageprocessingstep", G(id), ("name", name), ("description", description), ("filteringattributes", filtering),
                ("configuration", id == 0x6001 ? "{\"segment\":\"key\"}" : null), ("ismanaged", managed), ("ishidden", hidden), ("asyncautodelete", autoDelete),
                ("supporteddeployment", Opt(0, "Server Only")), ("impersonatinguserid", impersonating), ("eventhandler", handler ?? type ?? handlerMissingType),
                ("plugintypeid", type));
            if (stage.HasValue) Set(row, "stage", Opt(stage.Value, null));
            if (mode.HasValue) Set(row, "mode", Opt(mode.Value, mode == 1 ? "Asynchronous" : "Synchronous"));
            if (rank.HasValue) row["rank"] = rank.Value;
            if (state.HasValue) Set(row, "statecode", Opt(state.Value, state == 0 ? "Enabled" : "Disabled"));
            row["msg.name"] = new AliasedValue("sdkmessage", "name", message);
            if (entity != null) row["flt.primaryobjecttypecode"] = new AliasedValue("sdkmessagefilter", "primaryobjecttypecode", entity);
            s.Add(row);
        }

        private static void Image(FakeOrganizationService s, int id, int step, int type, string alias, string attributes, string property)
            => s.Add(Row("sdkmessageprocessingstepimage", G(id), ("imagetype", Opt(type, null)), ("entityalias", alias), ("attributes", attributes),
                ("messagepropertyname", property), ("sdkmessageprocessingstepid", Ref("sdkmessageprocessingstep", G(step), null))));

        // ---- Classic workflows and business rules ----

        private static void Workflows(FakeOrganizationService s)
        {
            var corpus = Directory.GetFiles(Path.Combine(DataDirectory(), "Xaml", "xrmworkflowcore"), "*.xaml").OrderBy(f => f, StringComparer.Ordinal).ToList();
            var n = 0;
            foreach (var file in corpus)
            {
                n++;
                var name = Path.GetFileNameWithoutExtension(file);
                // The XAML of WMREF-13b starts the workflow 0000013a: the corpus ids are kept for the reference workflows.
                var id = name.StartsWith("wmref-13a") ? new Guid("0000013a-0000-0000-0000-000000000000") : G(0x8000 + n);
                var realtime = n % 3 == 0;
                var childOnly = name.StartsWith("wmref-13a");
                Workflow(s, id, name.ToUpperInvariant(), null, "account", File.ReadAllText(file), realtime,
                    create: !childOnly && n % 2 == 1, update: childOnly ? null : (n % 4 == 0 ? "" : n % 2 == 0 ? "name,telephone1" : null), delete: !childOnly && n % 5 == 0,
                    stages: (n % 2 == 0 ? 20 : 40, 40, 20), runas: n % 2, owner: n % 7 == 0 ? Ref("team", Team, "Contoso team") : Ref("systemuser", n % 3 == 0 ? DisabledUser : ActiveUser, n % 3 == 0 ? "Former Employee" : "Sample User"),
                    state: n == 4 ? 0 : 1, managed: n % 6 == 0, rank: n % 4 == 0 ? (int?)null : n);
            }

            var data = DataDirectory();
            Workflow(s, G(0x8101), "Key account update", null, "account", File.ReadAllText(Path.Combine(data, "workflow-conditional.xaml")), false,
                create: true, update: "revenue,industrycode", delete: false, stages: (40, 40, 20), runas: 0, owner: Ref("systemuser", ActiveUser, "Sample User"), state: 1, managed: false, rank: 1);
            Workflow(s, new Guid("b0a1c2d3-0000-4000-8000-123456789abc"), "Child: key account", null, "account", File.ReadAllText(Path.Combine(data, "workflow-update.xaml")), false,
                create: false, update: null, delete: false, stages: (40, 40, 20), runas: 0, owner: Ref("systemuser", ActiveUser, "Sample User"), state: 1, managed: false, rank: 1);
            Workflow(s, G(0x8102), "Synthetic: state, assign, child, create", "new_synthetic", "account", File.ReadAllText(Path.Combine(data, "Xaml", "synthetic", "wf-01-wait-state-assign-child-create.xaml")), true,
                create: false, update: "revenue", delete: true, stages: (20, 20, 20), runas: 1, owner: Ref("systemuser", ActiveUser, "Sample User"), state: 1, managed: true, rank: 3);
            Workflow(s, G(0x8103), "Synthetic: related update in a wait", null, "contact", File.ReadAllText(Path.Combine(data, "Xaml", "synthetic", "wf-02-related-update-in-wait.xaml")), false,
                create: true, update: "statuscode", delete: false, stages: (40, 40, 20), runas: 0, owner: Ref("systemuser", ActiveUser, "Sample User"), state: 1, managed: false, rank: 1);
            Workflow(s, G(0x8104), "Field Service sync", "msdyn_fieldservicesync", "account", File.ReadAllText(Path.Combine(data, "workflow-update.xaml")), true,
                create: false, update: "name", delete: false, stages: (20, 20, 20), runas: 1, owner: Ref("systemuser", ActiveUser, "Sample User"), state: 1, managed: true, rank: 1);
            Workflow(s, G(0x8105), "No table", null, "none", File.ReadAllText(Path.Combine(data, "workflow-update.xaml")), false,
                create: true, update: null, delete: false, stages: (40, 40, 20), runas: 0, owner: null, state: 1, managed: false, rank: 1);
            Workflow(s, G(0x8106), "Broken XAML", null, "contact", "<Activity><unclosed>", true,
                create: true, update: null, delete: true, stages: (10, 20, 10), runas: 0, owner: Ref("systemuser", ActiveUser, "Sample User"), state: 1, managed: false, rank: 1);

            var brs = Directory.GetFiles(Path.Combine(data, "Xaml", "synthetic"), "br-*.xaml").OrderBy(f => f, StringComparer.Ordinal).ToList();
            for (var i = 0; i < brs.Count; i++)
            {
                var id = G(0x8201 + i);
                var row = Row("workflow", id, ("name", "Business rule " + Path.GetFileNameWithoutExtension(brs[i])), ("uniquename", i == 2 ? "msdyn_rule" : null),
                    ("description", i == 0 ? "Credit hold rule" : null), ("category", Opt(2, "Business Rule")), ("type", Opt(1, "Definition")), ("primaryentity", i == 3 ? "Contact" : "account"),
                    ("statecode", Opt(i == 1 ? 0 : 1, null)), ("ismanaged", i == 1), ("xaml", File.ReadAllText(brs[i])));
                s.Add(row);
            }
            // br-01: entity scope; br-02: all forms but no form trigger with a scope other than form; br-03: one form; br-04: no trigger.
            s.Add(Row("processtrigger", G(0x8301), ("processid", Ref("workflow", G(0x8201), null)), ("scope", Opt(2, null)), ("event", "onchange"), ("primaryentitytypecode", "account")));
            s.Add(Row("processtrigger", G(0x8302), ("processid", Ref("workflow", G(0x8202), null)), ("scope", Opt(3, null)), ("event", "onload"), ("primaryentitytypecode", "account")));
            s.Add(Row("processtrigger", G(0x8303), ("processid", Ref("workflow", G(0x8203), null)), ("scope", Opt(1, null)), ("formid", Ref("systemform", G(0xb001), "Account")), ("primaryentitytypecode", "account")));
            s.Add(Row("processtrigger", G(0x8304), ("processid", Ref("workflow", G(0x8203), null)), ("scope", Opt(2, null)), ("formid", Ref("systemform", G(0xb001), "Account")), ("primaryentitytypecode", "account")));
        }

        private static void Workflow(FakeOrganizationService s, Guid id, string name, string uniqueName, string entity, string xaml, bool realtime,
            bool create, string update, bool delete, (int Create, int Update, int Delete) stages, int runas, EntityReference owner, int state, bool managed, int? rank)
        {
            var row = Row("workflow", id, ("name", name), ("uniquename", uniqueName), ("description", realtime ? "Real-time" : null), ("category", Opt(0, "Workflow")),
                ("type", Opt(1, "Definition")), ("mode", Opt(realtime ? 1 : 0, realtime ? "Real-time" : "Background")), ("primaryentity", entity),
                ("triggeroncreate", create), ("triggerondelete", delete), ("triggeronupdateattributelist", update),
                ("createstage", Opt(stages.Create, null)), ("updatestage", Opt(stages.Update, null)), ("deletestage", Opt(stages.Delete, null)),
                ("runas", Opt(runas, null)), ("scope", Opt(4, "Organization")), ("statecode", Opt(state, state == 1 ? "Activated" : "Draft")),
                ("ismanaged", managed), ("ownerid", owner), ("xaml", xaml));
            if (rank.HasValue) row["rank"] = rank.Value;
            s.Add(row);
        }

        // ---- Cloud flows ----

        private static void Flows(FakeOrganizationService s)
        {
            var clientData = File.ReadAllText(Path.Combine(DataDirectory(), "flow-clientdata.json"));
            Flow(s, G(0x9001), "Key account alert", null, clientData, G(0x9101), state: 1);
            Flow(s, G(0x9002), "Teams synchronization", "msdyn_teamssync", clientData.Replace("\"subscriptionRequest/entityname\": \"account\"", "\"subscriptionRequest/entityname\": \"accounts\"")
                .Replace("\"subscriptionRequest/message\": 4", "\"subscriptionRequest/message\": 1"), G(0x9102), state: 0);
            Flow(s, G(0x9003), "Instant flow", null, "{\"properties\":{\"definition\":{\"triggers\":{\"manual\":{\"type\":\"Request\"}}}}}", null, state: 1);
            Flow(s, G(0x9004), "Unreadable flow", null, "not json", null, state: 1);

            // Matched through the flow id, matched through the trigger, and an unmatched subscription (flow not stored in Dataverse).
            s.Add(Row("callbackregistration", G(0x9201), ("name", "Key account alert"), ("entityname", "account"), ("message", Opt(4, null)), ("filteringattributes", "revenue,creditlimit"),
                ("url", "https://prod.flow.example/workflows/" + G(0x9101).ToString("N") + "/" + G(0x9101)), ("scope", Opt(4, null)), ("runas", Opt(3, null))));
            s.Add(Row("callbackregistration", G(0x9202), ("name", "Teams sync"), ("entityname", "account"), ("message", Opt(1, null)), ("filteringattributes", "revenue,creditlimit"),
                ("filterexpression", "revenue gt 1000000"), ("scope", Opt(4, null))));
            s.Add(Row("callbackregistration", G(0x9203), ("name", "Dataverse subscription 7f3c"), ("entityname", "Contact"), ("message", Opt(3, null)), ("filteringattributes", "emailaddress1"),
                ("scope", Opt(1, null)), ("runas", Opt(2, null)), ("createdby", Ref("systemuser", ActiveUser, "Julie Martin"))));
            s.Add(Row("callbackregistration", G(0x9204), ("name", "Without table"), ("message", Opt(1, null))));
        }

        private static void Flow(FakeOrganizationService s, Guid id, string name, string uniqueName, string clientData, Guid? unique, int state)
        {
            var row = Row("workflow", id, ("name", name), ("uniquename", uniqueName), ("category", Opt(5, "Modern Flow")), ("type", Opt(1, "Definition")),
                ("primaryentity", "none"), ("statecode", Opt(state, null)), ("ismanaged", uniqueName != null), ("clientdata", clientData));
            if (unique.HasValue) row["workflowidunique"] = unique.Value;
            s.Add(row);
        }

        // ---- Custom APIs, informational elements and form scripts ----

        private static void Others(FakeOrganizationService s)
        {
            s.Add(Row("customapi", G(0xa001), ("uniquename", "new_Recalculate"), ("name", "new_Recalculate"), ("displayname", "Recalculate"), ("description", "Recalculates the segment"),
                ("plugintypeid", Ref("plugintype", G(0x4007), "Recalculate")), ("bindingtype", Opt(1, "Entity")), ("boundentitylogicalname", "Account"), ("isfunction", false),
                ("allowedcustomprocessingsteptype", Opt(1, "Async Only")), ("ismanaged", false), ("executeprivilegename", "prvReadAccount")));
            s.Add(Row("customapi", G(0xa002), ("uniquename", "msdyn_GetScore"), ("bindingtype", Opt(0, "Global")), ("isfunction", true),
                ("allowedcustomprocessingsteptype", Opt(0, "None")), ("ismanaged", true), ("plugintypeid", Ref("plugintype", G(0x4998), "Missing type"))));

            s.Add(Row("duplicaterule", G(0xa101), ("name", "Accounts with the same name"), ("baseentityname", "account"), ("matchingentityname", "account"), ("statecode", Opt(1, null)), ("ismanaged", true)));
            s.Add(Row("duplicaterule", G(0xa102), ("name", "Contacts with the same e-mail"), ("description", "Unpublished"), ("baseentityname", "Contact"), ("matchingentityname", "lead"), ("statecode", Opt(0, null))));
            s.Add(Row("duplicaterulecondition", G(0xa111), ("baseattributename", "Name"), ("matchingattributename", "name"), ("regardingobjectid", Ref("duplicaterule", G(0xa101), null))));
            s.Add(Row("duplicaterulecondition", G(0xa112), ("baseattributename", "telephone1"), ("regardingobjectid", Ref("duplicaterule", G(0xa101), null))));
            s.Add(Row("duplicaterulecondition", G(0xa113), ("baseattributename", "name"), ("regardingobjectid", Ref("duplicaterule", G(0xa101), null))));

            s.Add(Row("sla", G(0xa201), ("name", "Standard case SLA"), ("primaryentityotc", 112), ("statecode", Opt(1, null)), ("isdefault", true), ("slaversion", Opt(100000001, "Enhanced SLA")), ("applicablefrom", "createdon")));
            s.Add(Row("sla", G(0xa202), ("name", "Unknown table SLA"), ("primaryentityotc", 99999), ("statecode", Opt(1, null))));
            s.Add(Row("sla", G(0xa203), ("name", "Draft account SLA"), ("primaryentityotc", 1), ("statecode", Opt(0, null)), ("isdefault", false)));
            s.Add(Row("routingrule", G(0xa301), ("name", "Route cases"), ("statecode", Opt(1, null)), ("ismanaged", false)));

            s.Add(Row("systemform", G(0xb001), ("name", "Account"), ("objecttypecode", "account"), ("type", Opt(2, "Main")), ("formactivationstate", Opt(1, null)), ("ismanaged", true),
                ("formxml", "<form><events><event name=\"onload\" application=\"false\"><Handlers><Handler functionName=\"Contoso.Account.onLoad\" libraryName=\"new_account.js\" enabled=\"true\" /></Handlers></event>"
                            + "<event name=\"onchange\" attribute=\"Revenue\"><Handlers><Handler functionName=\"Contoso.Account.revenueChanged\" libraryName=\"new_account.js\" />"
                            + "<Handler functionName=\"Contoso.Account.legacy\" libraryName=\"new_legacy.js\" enabled=\"false\" /><Handler libraryName=\"new_empty.js\" /></Handlers></event>"
                            + "<event name=\"onsave\"><Handlers><Handler functionName=\"Contoso.Account.onSave\" libraryName=\"new_account.js\" /></Handlers></event></events></form>")));
            s.Add(Row("systemform", G(0xb002), ("name", "Contact quick create"), ("objecttypecode", "contact"), ("type", Opt(7, "Quick Create")), ("formactivationstate", Opt(0, null)),
                ("formxml", "<form><events><event name=\"onload\"><Handlers><Handler functionName=\"onLoad\" libraryName=\"new_contact.js\" /></Handlers></event></events></form>")));
            s.Add(Row("systemform", G(0xb003), ("name", "Broken"), ("objecttypecode", "account"), ("type", Opt(2, "Main")), ("formxml", "<form><events>")));
            s.Add(Row("systemform", G(0xb004), ("name", "No table"), ("type", Opt(2, "Main")), ("formxml", "<form/>")));
        }

        // ---- Organization, statistics, solutions, users, layers ----

        private static void Organization(FakeOrganizationService s)
        {
            s.Add(Row("role", G(0xc001), ("roletemplateid", new Guid("627090FF-40A3-4053-8790-584EDC5BE201"))));
        }

        private static void Enrichment(FakeOrganizationService s)
        {
            s.Add(Row("plugintypestatistic", G(0xd001), ("plugintypeid", Ref("plugintype", G(0x4001), null)), ("averageexecutetimeinmilliseconds", 1200), ("executecount", 300), ("failurecount", 3), ("crashcount", 0)));
            s.Add(Row("plugintypestatistic", G(0xd002), ("plugintypeid", Ref("plugintype", G(0x4001), null)), ("averageexecutetimeinmilliseconds", 3400), ("executecount", 100), ("failurecount", 1), ("crashcount", 1)));
            s.Add(Row("plugintypestatistic", G(0xd003), ("plugintypeid", Ref("plugintype", G(0x4002), null)), ("averageexecutetimeinmilliseconds", 80), ("executecount", 0), ("failurecount", 0)));
            s.Add(Row("plugintypestatistic", G(0xd004), ("plugintypeid", Ref("plugintype", G(0x4003), null)), ("averageexecutetimeinmilliseconds", 250), ("executecount", 50), ("failurecount", 10)));

            s.Add(Row("solution", ContosoCore, ("uniquename", "ContosoCore"), ("friendlyname", "Contoso Core"), ("ismanaged", true), ("version", "1.4.0.0"), ("isvisible", true)));
            s.Add(Row("solution", ContosoExtensions, ("uniquename", "ContosoExtensions"), ("friendlyname", "Contoso Extensions"), ("ismanaged", false), ("version", "0.9.0.0"), ("isvisible", true)));
            s.Add(Row("solution", DefaultSolution, ("uniquename", "Default"), ("friendlyname", "Default Solution"), ("ismanaged", false), ("version", "1.0"), ("isvisible", true)));
            Component(s, 0xe001, G(0x6001), 92, ContosoCore, "ContosoCore", "Contoso Core", true);
            Component(s, 0xe002, G(0x6001), 92, DefaultSolution, "Default", "Default Solution", false);
            Component(s, 0xe003, G(0x6003), 92, ContosoExtensions, "ContosoExtensions", "Contoso Extensions", false);
            Component(s, 0xe004, G(0x8101), 29, ContosoCore, "ContosoCore", "Contoso Core", true);
            Component(s, 0xe005, G(0x8101), 29, ContosoExtensions, "ContosoExtensions", "Contoso Extensions", false);
            Component(s, 0xe006, G(0x9001), 29, DefaultSolution, "Default", "Default Solution", false);
            Component(s, 0xe007, G(0x8201), 29, ContosoCore, "ContosoCore", "Contoso Core", true);

            s.Add(Row("systemuser", DisabledUser, ("fullname", "Former Employee"), ("isdisabled", true), ("accessmode", Opt(0, null))));
            s.Add(Row("systemuser", ActiveUser, ("fullname", "Sample User"), ("isdisabled", false), ("accessmode", Opt(0, null))));
            s.Add(Row("team", Team, ("name", "Contoso team")));

            s.Add(Row("msdyn_componentlayer", G(0xf001), ("msdyn_componentid", G(0x6001).ToString()), ("msdyn_solutioncomponentname", "SdkMessageProcessingStep"), ("msdyn_solutionname", "ContosoCore"), ("msdyn_order", 1)));
            s.Add(Row("msdyn_componentlayer", G(0xf002), ("msdyn_componentid", G(0x6001).ToString()), ("msdyn_solutioncomponentname", "SdkMessageProcessingStep"), ("msdyn_solutionname", "Active"), ("msdyn_order", 2)));
            s.Add(Row("msdyn_componentlayer", G(0xf003), ("msdyn_componentid", G(0x8102).ToString()), ("msdyn_solutioncomponentname", "Workflow"), ("msdyn_solutionname", "ContosoCore"), ("msdyn_order", 1)));

            s.Add(Row("plugintracelog", G(0xf101), ("correlationid", G(0xf900)), ("requestid", G(0xf910)), ("pluginstepid", G(0x6001)), ("typename", "Contoso.Plugins.SetSegment"), ("messagename", "Update"),
                ("primaryentity", "account"), ("depth", 1), ("mode", Opt(0, null)), ("operationtype", Opt(1, null)), ("performanceexecutionstarttime", new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc)),
                ("performanceexecutionduration", 120), ("messageblock", "Segment = key"), ("createdon", new DateTime(2026, 12, 1, 10, 0, 1, DateTimeKind.Utc))));
            s.Add(Row("plugintracelog", G(0xf102), ("correlationid", G(0xf900)), ("pluginstepid", G(0x6003)), ("typename", "Contoso.Package.Plugins.SyncToErp"), ("messagename", "Update"),
                ("primaryentity", "contact"), ("depth", 2), ("mode", Opt(1, null)), ("operationtype", Opt(1, null)), ("performanceexecutionstarttime", new DateTime(2026, 12, 1, 10, 0, 0, 500, DateTimeKind.Utc)),
                ("performanceexecutionduration", 900), ("exceptiondetails", "Timeout calling the ERP"), ("createdon", new DateTime(2026, 12, 1, 10, 0, 2, DateTimeKind.Utc))));
            s.Add(Row("plugintracelog", G(0xf103), ("correlationid", G(0xf901)), ("typename", "Contoso.Plugins.ValidateVat"), ("messagename", "Create"),
                ("primaryentity", "account"), ("createdon", new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc))));
        }

        private static void Component(FakeOrganizationService s, int id, Guid objectId, int type, Guid solution, string uniqueName, string friendlyName, bool managed)
        {
            var row = Row("solutioncomponent", G(id), ("objectid", objectId), ("componenttype", Opt(type, null)), ("solutionid", Ref("solution", solution, friendlyName)));
            row["sol.uniquename"] = new AliasedValue("solution", "uniquename", uniqueName);
            row["sol.friendlyname"] = new AliasedValue("solution", "friendlyname", friendlyName);
            row["sol.ismanaged"] = new AliasedValue("solution", "ismanaged", managed);
            s.Add(row);
        }

        // ---- Metadata ----

        private static void Metadata(FakeOrganizationService s)
        {
            var formula = File.ReadAllText(Path.Combine(DataDirectory(), "Xaml", "synthetic", "formula-01-calculated-column.xaml"));
            s.Metadata.Add(EntityMeta("account", "Account", 1, "accounts", false,
                new[]
                {
                    Attribute(new StringAttributeMetadata(), "name", "Account Name", "StringType", 0),
                    Attribute(new MoneyAttributeMetadata(), "revenue", "Annual Revenue", "MoneyType", 0),
                    Attribute(new MoneyAttributeMetadata(), "creditlimit", "Credit Limit", "MoneyType", 0),
                    Attribute(new StringAttributeMetadata(), "telephone1", "Main Phone", "StringType", 0),
                    Attribute(new PicklistAttributeMetadata(), "industrycode", "Industry", "PicklistType", 0),
                    Attribute(new MemoAttributeMetadata(), "description", "Description", "MemoType", 0),
                    Attribute(new BooleanAttributeMetadata(), "creditonhold", "Credit Hold", "BooleanType", 0),
                    Attribute(new LookupAttributeMetadata(), "ownerid", "Owner", "OwnerType", 0, validForUpdate: false),
                    Attribute(new MoneyAttributeMetadata(), "new_revenueperemployee", "Revenue per employee", "MoneyType", 1, custom: true, formula: formula),
                    Attribute(new MoneyAttributeMetadata(), "new_totalrevenue", "Total revenue", "MoneyType", 2, custom: true, formula: formula),
                    Attribute(new StringAttributeMetadata(), "new_formula", "Formula column", "StringType", 3, custom: true, formula: formula),
                    Attribute(new StringAttributeMetadata(), "new_calculatedempty", "Calculated without definition", "StringType", 1, custom: true),
                    Attribute(new StringAttributeMetadata(), "address1_composite", "Address", "StringType", 0, attributeOf: "address1_line1")
                },
                new[]
                {
                    Relationship("contact_customer_accounts", "account", "contact", "parentcustomerid", CascadeType.Cascade, CascadeType.RemoveLink),
                    Relationship("Account_Tasks", "account", "task", "regardingobjectid", CascadeType.Cascade, CascadeType.Cascade),
                    Relationship("account_parent_account", "account", "account", "parentaccountid", CascadeType.NoCascade, CascadeType.RemoveLink),
                    Relationship("account_no_cascade", "account", "new_project", "new_accountid", CascadeType.NoCascade, CascadeType.NoCascade),
                    Relationship("account_restrict", "account", "new_invoice", "new_accountid", CascadeType.NoCascade, CascadeType.Restrict)
                }));
            s.Metadata.Add(EntityMeta("contact", "Contact", 2, "contacts", false,
                new[]
                {
                    Attribute(new StringAttributeMetadata(), "fullname", "Full Name", "StringType", 0, validForUpdate: false),
                    Attribute(new StringAttributeMetadata(), "emailaddress1", "Email", "StringType", 0),
                    Attribute(new StringAttributeMetadata(), "description", "Description", "StringType", 0)
                },
                new OneToManyRelationshipMetadata[0]));
            s.Metadata.Add(EntityMeta("incident", "Case", 112, "incidents", false, new AttributeMetadata[0], null));
            s.Metadata.Add(EntityMeta("task", null, 4212, "tasks", false, new AttributeMetadata[0], null));
            s.Metadata.Add(EntityMeta("new_project", "Project", 10001, "new_projects", true, new AttributeMetadata[0], null));
            s.Metadata.Add(EntityMeta("opportunity", "Opportunity", 3, null, false, new AttributeMetadata[0], null));
        }

        private static EntityMetadata EntityMeta(string logicalName, string displayName, int otc, string setName, bool custom, AttributeMetadata[] attributes, OneToManyRelationshipMetadata[] relationships)
        {
            var e = new EntityMetadata { LogicalName = logicalName, DisplayName = Label(displayName) };
            SetProperty(e, "ObjectTypeCode", (int?)otc);
            SetProperty(e, "IsCustomEntity", (bool?)custom);
            SetProperty(e, "EntitySetName", setName);
            SetProperty(e, "Attributes", attributes);
            SetProperty(e, "OneToManyRelationships", relationships);
            return e;
        }

        private static AttributeMetadata Attribute(AttributeMetadata a, string logicalName, string displayName, string typeName, int sourceType,
            bool validForUpdate = true, bool custom = false, string formula = null, string attributeOf = null)
        {
            a.LogicalName = logicalName;
            a.DisplayName = Label(displayName);
            SetProperty(a, "AttributeTypeName", (AttributeTypeDisplayName)(typeof(AttributeTypeDisplayName).GetField(typeName)?.GetValue(null) ?? typeof(AttributeTypeDisplayName).GetProperty(typeName).GetValue(null)));
            SetProperty(a, "SourceType", (int?)sourceType);
            SetProperty(a, "IsValidForUpdate", (bool?)validForUpdate);
            SetProperty(a, "IsValidForCreate", (bool?)true);
            SetProperty(a, "IsCustomAttribute", (bool?)custom);
            SetProperty(a, "AttributeOf", attributeOf);
            if (formula != null) SetProperty(a, "FormulaDefinition", formula);
            return a;
        }

        private static OneToManyRelationshipMetadata Relationship(string schemaName, string referenced, string referencing, string attribute, CascadeType assign, CascadeType delete)
            => new OneToManyRelationshipMetadata
            {
                SchemaName = schemaName,
                ReferencedEntity = referenced,
                ReferencingEntity = referencing,
                ReferencingAttribute = attribute,
                CascadeConfiguration = new CascadeConfiguration { Assign = assign, Delete = delete }
            };

        private static Label Label(string text) => text == null ? new Label() : new Label(new LocalizedLabel(text, 1033), new LocalizedLabel[0]) { UserLocalizedLabel = new LocalizedLabel(text, 1033) };

        private static void SetProperty(object target, string name, object value)
        {
            var property = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property == null) throw new InvalidOperationException($"{target.GetType().Name}.{name} not found");
            var setter = property.GetSetMethod(true);
            if (setter != null) { setter.Invoke(target, new[] { value }); return; }
            var field = target.GetType().GetField($"<{name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?? target.GetType().GetField("_" + char.ToLowerInvariant(name[0]) + name.Substring(1), BindingFlags.Instance | BindingFlags.NonPublic)
                        ?? throw new InvalidOperationException($"{target.GetType().Name}.{name} cannot be set");
            field.SetValue(target, value);
        }

        // ---- Rows ----

        private static Entity Row(string logicalName, Guid id, params (string Name, object Value)[] attributes)
        {
            var e = new Entity(logicalName, id);
            e[logicalName + "id"] = id;
            foreach (var (name, value) in attributes)
                if (value != null) Set(e, name, value);
            return e;
        }

        private static void Set(Entity e, string name, object value)
        {
            if (value is ValueTuple<OptionSetValue, string> option)
            {
                e[name] = option.Item1;
                if (option.Item2 != null) e.FormattedValues[name] = option.Item2;
                return;
            }
            e[name] = value;
        }

        private static (OptionSetValue, string) Opt(int value, string formatted) => (new OptionSetValue(value), formatted);

        private static EntityReference Ref(string logicalName, Guid id, string name) => new EntityReference(logicalName, id) { Name = name };
    }
}

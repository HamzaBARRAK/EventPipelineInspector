# Event Pipeline Inspector – XrmToolBox Plugin Specification

Dec 16, 2026 · Hamza BARRAK

## Vision and positioning

Event Pipeline Inspector answers a single question: "what exactly happens when a record of table X receives message Y?". The tool brings together on a single timeline everything Dataverse triggers, in the actual execution order, with alerts and a documentation export.

**Problem.** On a mature D365 CE project, the logic of a table is scattered across plugins, classic real-time and background workflows, Dataverse-triggered Power Automate flows, business rules and calculated columns. Understanding unexpected behavior means opening three or four tools and reconstructing the order in your head.

**Target users.**

- Developers: debugging, adding a step without breaking what already exists, choosing the rank.
- Technical architects: performance audits, design reviews, taking over a legacy project.
- Functional consultants: understanding why a field changes value.
- Support / application maintenance teams: fast diagnosis in production.

**Existing tools and what sets this one apart.**

| Tool | What it covers | What is missing |
| --- | --- | --- |
| [Synchronous Event Order Editor](https://www.nuget.org/packages/MsCrmTools.SynchronousEventOrderEditor) | Order of synchronous plugins and workflows, rank editing | No asynchronous, no flows, no alerts |
| [Plugin Steps Viewer](https://www.nuget.org/packages/mho.PluginStepsViewer) | Flat, filterable list of steps | Plugins only, no execution order |
| [FlowEventExplorer](https://www.nuget.org/packages/FlowEventExplorer) | Automated flows by table and event | Flows only |
| [Plugin Dependency Graph](https://packages.nuget.org/packages/XrmToolSuite.PluginDependencyGraph) | Assembly → step → image graph, duplicate steps | Plugins only, no timeline or simulation |

**Value proposition.** Event Pipeline Inspector is the only tool that combines all four sources on an ordered timeline, simulates the effect of a field change, detects risks and produces exportable documentation. It remains read-only in V1: no risk to the analyzed environment.

## Functional scope

Four modules, all read-only, built on the same internal data model (the "event graph").

| Module | Question it answers | Version |
| --- | --- | --- |
| F1 – Unified timeline | What runs, and in what order, for table X and message Y? | MVP |
| F2 – Field simulation | If I change fields A and B, which items actually fire? | MVP (plugins, workflows) then V2 (flows) |
| F3 – Alerts | Where are the risks of loops, slowness or misconfiguration? | MVP (10 rules) then V2 |
| F4 – Export | How do I document and share the analysis? | MVP (Markdown, Excel) then V2 (HTML, Mermaid) |

**Automation sources covered.**

| Source | Mode | Covered in |
| --- | --- | --- |
| Plugin steps (including Custom APIs, webhooks, service endpoints) | Sync and async | MVP |
| Classic real-time workflows | Sync | MVP |
| Classic background workflows | Async | MVP |
| Dataverse-triggered cloud flows | Async (via callbackregistration) | MVP |
| Business rules (Entity scope) | Server-side sync | MVP |
| Calculated and rollup columns | Computed on read / scheduled job | V2 (informational) |
| Duplicate detection rules, SLAs, routing rules | Depends on the case | V2 (informational) |
| Form JavaScript (OnSave, OnChange) | Client | V2 (separate tab, outside the server pipeline) |

**Main screen filters.** Environment (XrmToolBox connection), solution (optional), table, message (Create, Update, Delete, Assign, SetState, Associate, Custom API…), include disabled items, include Microsoft managed items (msdyn\_, adx\_, etc.).

**Out of scope for V1.** No writes (no rank changes, activation or deletion). No actual execution of transactions. No analysis of plugin source code beyond text search within the assembly (V2).

## Dataverse data sources

All data comes from system tables readable by a user with the System Administrator role (required, see Open questions). No private API is used.

| Table | Relevant columns | Usage |
| --- | --- | --- |
| sdkmessage | name, isprivate, customizationlevel | List of messages (Create, Update, Custom API…) |
| sdkmessagefilter | sdkmessageid, primaryobjecttypecode, iscustomprocessingstepallowed | Message ↔ table link |
| sdkmessageprocessingstep | name, stage, mode, rank, filteringattributes, statecode, supporteddeployment, asyncautodelete, impersonatinguserid, eventhandler, configuration, sdkmessageid, sdkmessagefilterid, ishidden, ismanaged | Core of the timeline: one step = one row |
| sdkmessageprocessingstepimage | imagetype, entityalias, attributes, messagepropertyname | Pre/post images and their columns |
| plugintype | typename, friendlyname, pluginassemblyid, isworkflowactivity | Class executed by the step |
| pluginassembly | name, version, isolationmode, sourcetype, packageid | Assembly, sandbox, NuGet package |
| serviceendpoint | name, contract, url, messageformat | Webhooks, Service Bus, Event Hub |
| customapi | uniquename, plugintypeid, bindingtype, boundentitylogicalname, isfunction, allowedcustomprocessingsteptype | Custom APIs bound to the table |
| workflow | name, category, mode, type, primaryentity, triggeroncreate, triggerondelete, triggeronupdateattributelist, createstage, updatestage, deletestage, runas, scope, statecode, clientdata, xaml, ismanaged | Classic workflows, business rules, cloud flows |
| processtrigger | processid, event, primaryentitytypecode, formid, scope | Business rule scope (Entity or form) |
| callbackregistration | entityname, message, filteringattributes, filterexpression, runas, scope | Actual subscriptions of Dataverse cloud flows |
| plugintypestatistic | plugintypeid, averageexecutetimeinmilliseconds, executecount, failurecount, crashcount | Durations and failure rates for performance alerts |
| solutioncomponent | componenttype, objectid, solutionid | Filter by solution (29 workflow, 90 plugin type, 91 assembly, 92 step) |
| Metadata (RetrieveEntityRequest) | Attributes, SourceType, IsValidForUpdate | List of columns, calculated and rollup columns |

**Codes to know.**

- sdkmessageprocessingstep.stage: 10 PreValidation, 20 PreOperation, 30 MainOperation (Custom APIs only), 40 PostOperation.
- sdkmessageprocessingstep.mode: 0 synchronous, 1 asynchronous.
- workflow.category: 0 classic workflow, 2 business rule, 3 action, 4 BPF, 5 cloud flow, 6 desktop flow.
- workflow.mode: 0 background, 1 real-time. workflow.type: 1 definition, 2 activation (only read activated definitions).
- createstage / updatestage / deletestage: 20 before the operation, 40 after.

**Main query (FetchXML, steps for a table and a message).**

```xml
<fetch>
  <entity name="sdkmessageprocessingstep">
    <attribute name="name" /><attribute name="stage" /><attribute name="mode" />
    <attribute name="rank" /><attribute name="filteringattributes" />
    <attribute name="statecode" /><attribute name="eventhandler" />
    <attribute name="impersonatinguserid" /><attribute name="asyncautodelete" />
    <link-entity name="sdkmessage" from="sdkmessageid" to="sdkmessageid" alias="msg">
      <attribute name="name" />
      <filter><condition attribute="name" operator="eq" value="Update" /></filter>
    </link-entity>
    <link-entity name="sdkmessagefilter" from="sdkmessagefilterid" to="sdkmessagefilterid" alias="flt">
      <filter><condition attribute="primaryobjecttypecode" operator="eq" value="account" /></filter>
    </link-entity>
    <order attribute="stage" /><order attribute="rank" />
  </entity>
</fetch>
```

**Reading cloud flows.** Two cross-referenced sources: callbackregistration gives the subscription that is actually active; workflow.clientdata (JSON) gives the flow name, the trigger and its parameters. In the JSON, look for the trigger whose operationId is SubscribeWebhookTrigger, then the parameters subscriptionRequest/message, subscriptionRequest/entityname, subscriptionRequest/filteringattributes, subscriptionRequest/filterexpression and subscriptionRequest/scope.

**Query performance.** One query per system table, in parallel, with paging (5,000 rows). Cached per connection; a "Refresh" button invalidates the cache. Target: under 10 seconds for an environment with 2,000 steps.

## Timeline ordering algorithm

The timeline follows the stages of the Dataverse event pipeline, then the rank within each stage. Everything asynchronous goes into a separate lane, with no guaranteed order.

*Diagram: Timeline order: by stage, then by rank (pipeline timeline · 4 synchronous stages, 1 asynchronous lane)*

Everything between PreOperation and synchronous PostOperation shares the transaction: an exception there rolls back the entire operation.

**Internal model: EventNode.**

| Property | Type | Example |
| --- | --- | --- |
| Id | Guid | step or workflow id |
| Kind | enum | PluginStep, RealtimeWorkflow, BackgroundWorkflow, CloudFlow, BusinessRule, Webhook, CustomApiMain |
| Name | string | "Account – Update – CalculateCreditLimit" |
| Stage | int | 10, 20, 30, 40, or 99 for asynchronous |
| Mode | enum | Sync, Async |
| Rank | int | 1 to 2,147,483,647 |
| FilteringAttributes | list | creditlimit, revenue (empty = all columns) |
| Images | list | PreImage(name, revenue) |
| RunAs | string | Calling user, or impersonated user |
| State | enum | Active, Disabled |
| IsManaged / Solution | bool / string | Managed, "Lifeways Core" |
| Writes | list | Columns or tables modified, when known (flows, workflows) |

**Sorting rules.**

1. Stage order: PreValidation (10), PreOperation (20), MainOperation (30, Custom APIs only), PostOperation (40), then the asynchronous lane.
2. Within a synchronous stage, sort by ascending rank. Real-time workflows are also registered as steps: they interleave with plugins according to their rank.
3. Identical rank within the same stage: the order is not guaranteed by the platform. The items are shown side by side with a "non-deterministic order" badge (alert A03).
4. Entity-scope business rules: their exact position in the pipeline must be validated by a test (working assumption: before PreOperation plugins). In the meantime, they are shown in a "Declarative server logic" banner.
5. Asynchronous lane: async plugins, background workflows, cloud flows, async webhooks. Displayed by rank for readability, with the note "runs after commit, order not guaranteed".
6. Disabled items: hidden by default, greyed out if the option is checked.

**Transaction.** A visual marker separates what is inside the database transaction (PreOperation, MainOperation, synchronous PostOperation) from what is outside it (PreValidation of a top-level call, asynchronous). An exception in the transactional zone rolls back the entire operation; the tooltip reminds the user of this.

**Cascading operations.** Static analysis cannot see that a plugin calls service.Update() on another table. V2 adds an "observed mode": reading the Plugin Trace Log, grouping by correlationId and depth, and displaying child pipelines nested under the item that triggered them.

## "What if I change field X" simulation

The user checks one or more columns; the tool sorts each timeline item into three groups: fires, conditional, does not fire (with the reason).

**Inputs.**

- Table and message (Create, Update, Delete, SetState, Assign).
- Modified columns: searchable list, with display name and logical name.
- "Caller sends all columns" option: simulates an integration that sends back the full record. The platform fires a filtered step as soon as the column is present in the Target, even if its value does not change.
- V2: sample values to evaluate flow and business rule conditions.

**Evaluation rules by type.**

| Type | Fires if | Otherwise |
| --- | --- | --- |
| Plugin step, Update message | filteringattributes empty, or non-empty intersection with the checked columns | "No filtered column modified" |
| Plugin step, Create or Delete | Always (filtering does not apply) | – |
| Classic workflow (real-time or background) | triggeronupdateattributelist contains a checked column | "Not in trigger list" |
| Cloud flow | callbackregistration message is compatible and filteringattributes is empty or intersects | "Message or columns not concerned" |
| Cloud flow with filterexpression | "Conditional" badge, the OData expression is displayed | In V2: evaluated against sample values |
| Business rule (Entity scope) | A condition in the XAML reads a checked column | "Conditions on other columns" |

callbackregistration message codes to handle: 1 Create, 2 Delete, 3 Update, 4 Create or Update, 5 Create or Delete, 6 Update or Delete, 7 Create, Update or Delete.

**Domino effect (second wave).** When a triggered item itself modifies known columns, those columns feed a new wave of simulation.

1. Written columns that can be read statically: "Update Record" steps in workflow XAML, "Update a row" actions in flow JSON, "Set Field Value" actions in business rules.
2. Plugins: written columns are unknown by default. The developer can declare them in a local annotations file (JSON per plugin type); V2 offers detection by reading the assembly.
3. Maximum depth displayed: 8 waves, aligned with the default Dataverse depth limit. Beyond that: loop alert (A01).

**Output.** A "wave 1 → wave 2 → …" tree, a counter ("7 items triggered, 4 of them synchronous") and an estimate of the cumulative synchronous time based on plugintypestatistic. The result can be exported like the rest of the analysis.

## Alert rules

The MVP ships with 10 rules; V2 adds 5 more. Each alert states the item concerned, the reason and a recommendation; thresholds are configurable and an alert can be ignored for a given environment.

| Code | Rule | Detection | Severity | Recommendation | Version |
| --- | --- | --- | --- | --- | --- |
| A01 | Potential loop | An item triggered on table X writes to X a column that is part of its own trigger (or of another item's trigger in the same wave); or a simulation chain exceeds 8 waves | Critical | Add filtering attributes, check context.Depth, compare with the PreImage before writing | MVP |
| A02 | Unfiltered Update step | Update message and empty filteringattributes | High | Restrict to the columns the plugin actually reads | MVP |
| A03 | Duplicate rank | Two synchronous items, same table, same message, same stage, same rank | Medium | Set distinct ranks for a deterministic order | MVP |
| A04 | Slow synchronous plugin | averageexecutetimeinmilliseconds above the threshold (2,000 ms by default) | High | Switch to asynchronous or lighten the logic; the sandbox times out at 2 minutes | MVP |
| A05 | High failure rate | failurecount / executecount above 5% | High | Check the Plugin Trace Log | MVP |
| A06 | Retained async jobs | Async step with asyncautodelete set to false | Medium | Enable automatic deletion to limit the growth of the asyncoperation table | MVP |
| A07 | Full image | Pre or post image whose attributes list is empty (all columns) | Medium | List only the columns that are needed | MVP |
| A08 | Synchronous external call | Synchronous step whose eventhandler is a serviceendpoint (webhook, Service Bus) | High | Switch to asynchronous to move the call out of the transaction | MVP |
| A09 | Invalid impersonation | impersonatinguserid or runas points to a disabled or deleted user | High | Replace with an active application user | MVP |
| A10 | Overly broad flow | Organization-scope cloud flow on Update with neither filteringattributes nor filterexpression | Medium | Add trigger columns or a condition | MVP |
| A11 | Write conflict | Two items in the same wave write the same column | High | Consolidate the logic or set the order explicitly | V2 |
| A12 | Plugin on read | Synchronous step on Retrieve or RetrieveMultiple of the table | High | Check the impact on every view and every form | V2 |
| A13 | Unmanaged layer | Unmanaged step or workflow in an environment where its solution is managed | Medium | Remove the active layer, deploy through the solution | V2 |
| A14 | Classic workflow | Background workflow on the table | Info | Consider migrating to Power Automate or an asynchronous plugin | V2 |
| A15 | Inactive item | Disabled step, workflow or flow present in a solution | Info | Clean up or document the reason | V2 |

**Configuration.** A settings.json file in the XrmToolBox configuration folder: A04 and A05 thresholds, list of prefixes to ignore (msdyn\_, adx\_, mspp\_), disabled rules, alerts ignored per environment (organization identifier + code + item id).

## Documentation export

Export turns an analysis into a deliverable: technical documentation, an audit appendix or an attachment to a ticket.

| Format | Content | Typical use | Version |
| --- | --- | --- | --- |
| Markdown (.md) | Header (environment, table, message, date), timeline by stage, alerts, simulation | Azure DevOps wiki, GitHub, solution README | MVP |
| Excel (.xlsx) | Timeline, Alerts, Simulation, Steps and images, Flows sheets | Audit, review with a client, filtering | MVP |
| Clipboard | Text summary of the current selection | Paste into a ticket or a Teams message | MVP |
| Standalone HTML | Formatted report, severity colors, no dependencies | Sending by email, audit archive | V2 |
| Mermaid | Sequence diagram of the pipeline | Azure DevOps wiki (native rendering) | V2 |
| JSON | Full EventNode model | Comparison between environments, CI integration | V2 |

**Multi-table export (V2).** Selection of several tables or an entire solution; one file per table plus a summary with the number of alerts per table.

**Environment comparison (V2).** Two JSON exports (DEV and PROD) are compared: steps present on only one side, different ranks, different filtering, diverging active/disabled state.

**Sample Markdown output.**

```markdown
# Pipeline – account / Update
Environment: contoso-prod · Generated on 2026-12-16 by Event Pipeline Inspector 1.0

## PreOperation (20) – inside the transaction
| Rank | Type | Name | Filtering | Run as |
|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ValidateVat | vatnumber | Caller |
| 1 | Real-time workflow | Recalculate segment | revenue | Owner |

## Alerts
- A03 (Medium) Duplicate rank in PreOperation: ValidateVat and Recalculate segment.
```

## Screens and UX

A single main screen with three columns and a tabbed bottom panel. Goal: answer the question in fewer than 3 clicks after connecting.

**Toolbar (top).** Load data · Refresh · Table (searchable list) · Message · Solution · "Include disabled" and "Include Microsoft" checkboxes · Export ▾ · Settings · Help.

**Left column: navigation.** Tree of table → messages that have at least one item, with a counter and a dot showing the highest severity. Makes it easy to spot "busy" tables at a glance.

**Center column: the timeline.**

- Horizontal lanes: PreValidation, PreOperation, MainOperation (if Custom API), Platform operation (fixed marker), PostOperation, then a "Commit" separator and the Asynchronous lane.
- One card per item: type icon (plugin, workflow, flow, business rule, webhook), short name, rank, truncated filtered columns, badges (images, impersonation, managed, alert).
- Border color based on the item's highest severity; greyed out if disabled.
- Alternative "Table" view (sortable DataGridView) for tables with more than 30 items.

**Right column: details.** Full properties of the selected item: assembly and version, class, configuration (unsecure only), images and their columns, execution statistics, solutions that contain it, "Open in maker portal" and "Open in Plugin Registration" links.

**Bottom panel (tabs).**

1. Alerts: sortable list, double-click = select the item in the timeline, "Ignore" button.
2. Simulation: list of columns to check, "Simulate" button, wave tree; cards that do not fire fade out in the timeline.
3. Log: queries executed and their durations, useful for support.

**Principles.**

- Asynchronous loading via WorkAsync with a progress bar and cancellation.
- Shortcuts: Ctrl+F searches the timeline, F5 refreshes, Ctrl+E exports.
- Light/dark theme following XrmToolBox; UI text in English by default, with French available in the settings (.resx resources).
- Last table and last message remembered per connection.

## C# technical architecture

Five projects: a business core that can be tested without Dataverse nor XrmToolBox, a Dataverse layer that reads the environment, an assembly scanner, an Excel export, and a UI layer that hosts them. The core receives plain records and depends on neither the SDK nor IOrganizationService.

**Target and dependencies.**

- Core: .NET Standard 2.0, published as the NuGet package HamzaBarrak.EventPipelineInspector.Core. Dependencies: Newtonsoft.Json and HamzaBarrak.Xrm.Workflow.Core (reading of classic workflows), both as minimum versions.
- Assembly scanner: .NET Standard 2.0, published as the NuGet package HamzaBarrak.EventPipelineInspector.AssemblyScanner. Dependency: System.Reflection.Metadata (minimum version).
- Dataverse layer and plugin: .NET Framework 4.8, XrmToolBox NuGet package (PluginControlBase, WorkAsync, IGitHubPlugin and IHelpPlugin interfaces).
- Microsoft.CrmSdk.CoreAssemblies and Newtonsoft.Json: already provided by XrmToolBox, do not ship them.
- Excel: ClosedXML (MIT license), in its own library. Watch out for: DocumentFormat.OpenXml version conflicts with other tools; isolate the DLLs in a subfolder of the plugin and test alongside the most widely installed tools.
- The libraries of the solution (Core, Dataverse, AssemblyScanner, Export.Excel) and Xrm.Workflow.Core are merged into the plugin DLL with ILRepack (/internalize), so that they never clash with another version loaded by another tool.

**Solution structure.**

```text
EventPipelineInspector.sln
├─ EventPipelineInspector.Core/            (netstandard2.0, no SDK, no WinForms)
│  ├─ Model/          EventNode, EventGraph, Alert, SimulationResult
│  ├─ Sources/        plain Dataverse records and their conversion into EventNode
│  │                  (PluginStepNodes, WorkflowNodes, CloudFlowNodes, BusinessRuleNodes, Enrichment)
│  ├─ Parsing/        workflow XAML (Xrm.Workflow.Core, internal), FlowClientDataParser
│  ├─ Engine/         EventGraphBuilder, PipelineOrderer, SimulationEngine, AllColumnsSweep
│  ├─ Rules/          IAlertRule, RuleEngine, A01LoopRule … A15InactiveRule
│  └─ Export/         IExporter, MarkdownExporter, JsonExporter
├─ EventPipelineInspector.Dataverse/       (queries: IEventSourceReader, EnvironmentLoader, assembly scan)
├─ EventPipelineInspector.AssemblyScanner/ (netstandard2.0: AssemblyScanner, System.Reflection.Metadata)
├─ EventPipelineInspector.Export.Excel/    (ExcelExporter)
├─ EventPipelineInspector.XTB/             (the XrmToolBox plugin)
│  ├─ EventPipelineInspectorPlugin.cs      (MEF metadata: name, icons, colors)
│  ├─ EventPipelineInspectorControl.cs     (PluginControlBase)
│  └─ Controls/       TimelineControl, DetailsPanel, AlertsGrid, SimulationPanel
└─ EventPipelineInspector.Tests/           (xUnit, golden master, captured JSON datasets)
```

**Main contracts.**

```csharp
public interface IEventSourceReader
{
    string SourceName { get; }
    int Order { get; }
    IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct);   // Dataverse layer
}

public interface IAlertRule
{
    string Code { get; }            // "A01"
    Severity DefaultSeverity { get; }
    IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings);
}

public interface IExporter
{
    string Format { get; }          // "md", "xlsx", "json"
    void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output);
}
```

**Execution flow.** The user picks a table and a message → the readers query Dataverse in parallel → EventGraphBuilder merges and deduplicates (a real-time workflow appears both in workflow and in sdkmessageprocessingstep) → PipelineOrderer sorts → RuleEngine evaluates the alerts → the UI renders; simulation and export reuse the same EventGraph without any new network call.

**Extensibility.** A new source or a new rule = one class implementing the interface, discovered by reflection at startup. This is what makes external contributions on GitHub simple.

## Roadmap, testing, release and limitations

A releasable MVP in about 6 weeks part-time, then a V2 driven by community feedback. Durations are estimates.

**Phases.**

1. Foundations (weeks 1–2): solution structure, plugin and workflow readers, EventNode model, timeline in Table view.
2. Visual timeline and flows (weeks 3–4): TimelineControl, cloud flow reader (callbackregistration + clientdata), details panel, business rules in a banner.
3. Alerts, simulation and export (weeks 5–6): 10 MVP rules, wave 1 and domino simulation on workflows and flows, Markdown and Excel export.
4. MVP release: NuGet package, GitHub page, article and short video.
5. V2: observed mode (Plugin Trace Log), 5 additional rules, HTML, Mermaid, JSON, environment comparison, form JavaScript, annotations for columns written by plugins.

**Testing strategy.**

- Unit tests of the core (xUnit) on JSON datasets captured from real environments, anonymized.
- A demo environment with deliberate edge cases: duplicate rank, workflow → Update loop, unfiltered flow, async step without automatic deletion, impersonation of a disabled user.
- Experimental test to validate the position of Entity-scope business rules in the pipeline (PreOperation and PostOperation plugins that trace the order).
- On-premises 9.x compatibility: no cloud flows and no callbackregistration; the affected readers disable themselves cleanly with a message.
- Volume: environment with at least 2,000 steps, load time target under 10 seconds.

**Release.**

- Source code on GitHub under the MIT license, with a README illustrated with GIFs, issue templates and a contribution guide (how to add a rule).
- NuGet package tagged for XrmToolBox, following the official XrmToolBox publishing procedure (to be re-read at release time).
- Launch: blog post on the author's website, LinkedIn post with a screenshot of the timeline, demo at a Power Platform user group.
- Versioning in the XrmToolBox format (year.month.day.build) and release notes in the package.

**Known limitations.**

- Static analysis: writes made by plugin code are not visible without annotations or observed mode.
- Internal conditions of flows and workflows (branches) are not evaluated in the MVP.
- Secure step configurations are never read or displayed.

**Open questions.**

- [ ] Exact position of Entity-scope business rules in the server pipeline.
- [x] Permissions: the **System Administrator** role is required. The tool checks the role on connection and displays a warning if the user does not have it.
- [x] Cloud flows outside solutions: they are **always included** (read directly from workflow and callbackregistration, without going through solutioncomponent). The "Solution" filter only tags items; it never hides an item that actually runs, otherwise the timeline would be wrong.
- [x] Final plugin name: **Event Pipeline Inspector** (decided on 12/18/2026).
- [x] UI language: **English** by default, with **French** available in the settings.

**Development scope.** The project is developed in a single pass: all features marked MVP and V2 are part of the delivery.

## Sources

- [Synchronous Event Order Editor (NuGet)](https://www.nuget.org/packages/MsCrmTools.SynchronousEventOrderEditor)
- [Plugin Steps Viewer (NuGet)](https://www.nuget.org/packages/mho.PluginStepsViewer)
- [FlowEventExplorer (NuGet)](https://www.nuget.org/packages/FlowEventExplorer)
- [Plugin Dependency Graph (NuGet)](https://packages.nuget.org/packages/XrmToolSuite.PluginDependencyGraph)
- [Event framework, Microsoft Learn](https://learn.microsoft.com/power-apps/developer/data-platform/event-framework)
- [Workflow or Plugin: which one will run first?](https://itaintboring.com/?p=1419)

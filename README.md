# Event Pipeline Inspector

**What exactly happens when a record of table X receives message Y?**

Event Pipeline Inspector is an [XrmToolBox](https://www.xrmtoolbox.com/) tool for Microsoft Dataverse and Dynamics 365 Customer Engagement. It puts **everything** the platform runs for a table and a message on **one ordered timeline**: plugin steps, webhooks, service endpoints, Custom APIs, real-time and background workflows, cloud flows (including those created outside any solution), business rules, calculated and rollup columns, duplicate detection rules, SLAs, routing rules and form scripts.

On top of the timeline it **simulates a field change** wave after wave (domino effect), raises **15 alert rules** (loops, unfiltered updates, duplicate ranks, slow plugins…), reads the **Plugin Trace Log** to show what really ran, **compares two environments** and **exports documentation** in six formats.

The tool is **read-only**: it never writes anything to the environment it analyses.

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/XrmToolBox-plugin-2b579a)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512bd4)
![Dataverse](https://img.shields.io/badge/Dataverse-online%20%7C%20on--premises%209.x-0b6a0b)

![Timeline of account / Update](docs/images/timeline.png)

---

## Contents

- [Why this tool](#why-this-tool)
- [Features at a glance](#features-at-a-glance)
- [Installation](#installation)
- [Requirements and permissions](#requirements-and-permissions)
- [Quick start](#quick-start)
- [Try it with the sample files](#try-it-with-the-sample-files)
- [The timeline](#the-timeline)
- [Sources read](#sources-read)
- [Field change simulation](#field-change-simulation)
- [Alert rules](#alert-rules)
- [Observed mode (Plugin Trace Log)](#observed-mode-plugin-trace-log)
- [Export and documentation](#export-and-documentation)
- [Offline snapshots (JSON)](#offline-snapshots-json)
- [Environment comparison](#environment-comparison)
- [Writes made by code: annotations and assembly scan](#writes-made-by-code-annotations-and-assembly-scan)
- [Settings](#settings)
- [Keyboard shortcuts](#keyboard-shortcuts)
- [Performance](#performance)
- [Security and privacy](#security-and-privacy)
- [Known limitations](#known-limitations)
- [Troubleshooting and FAQ](#troubleshooting-and-faq)
- [Architecture](#architecture)
- [Extending the tool](#extending-the-tool)
- [Building from source](#building-from-source)
- [License and author](#license-and-author)

---

## Why this tool

On a real Dataverse environment, the logic triggered by a single Update is spread over many places:

- plugin steps, in the Plugin Registration Tool;
- classic workflows, in the legacy process designer;
- cloud flows, in Power Automate, sometimes owned by a user and outside any solution;
- business rules, in the table designer;
- calculated and rollup columns, in the column definitions;
- form scripts, in the form editor.

No standard screen shows them **together and in execution order**. Questions such as *"why did this field change?"*, *"what will run if I update this column from an integration?"* or *"is there a loop between these two plugins?"* usually mean opening five tools and guessing.

Event Pipeline Inspector answers them in one screen, from a single read of the environment.

## Features at a glance

| Area | What you get |
| --- | --- |
| **Unified timeline** | Lanes in the real execution order: entity-scope business rules, PreValidation, PreOperation, platform operation, PostOperation, asynchronous. Database transaction boundary, rank order, "order?" badge when two elements share a rank, impersonation and "outside solution" badges. Sortable table view (automatic above 30 elements). |
| **Navigation tree** | Every table and message that has at least one element, with counts and the highest alert severity. Computed in the background, even with tens of thousands of Microsoft steps. |
| **Details panel** | Stage, mode, rank, filtering attributes, images, run-as user, assembly and class, columns read and written, trigger conditions, execution statistics, solutions and layers. Links to the maker portal and to the Plugin Registration tool. |
| **Simulation** | Tick the modified columns: each element is *triggered*, *conditional* or *not triggered*, with the reason. Follows writes wave after wave (8 waves by default), including other tables, relationship cascades and implicit Assign / SetState. Estimates the synchronous duration. |
| **Alerts** | 15 rules (A01–A15) with adjustable thresholds, rules that can be disabled, and alerts that can be ignored per environment. |
| **Observed mode** | Plugin Trace Log grouped by correlation id, child pipelines nested by depth. |
| **Export** | Markdown, Excel, standalone HTML, Mermaid, JSON, plain text and clipboard. Multi-table export and whole-solution export with a summary page. |
| **Comparison** | DEV ↔ TEST ↔ PROD: elements only on one side, differences in stage, rank, filters, state… |
| **Offline mode** | Save the whole environment as JSON, reopen it without a connection. |
| **Languages** | English by default, French available in the settings. |

## Installation

### From the XrmToolBox Tool Library (recommended)

1. Open XrmToolBox, then **Configuration > Tool Library**.
2. Search for **Event Pipeline Inspector** and click **Install**.
3. Restart XrmToolBox when asked.

The NuGet package id is `HamzaBarrak.XrmToolBox.EventPipelineInspector`.

### Manual installation

1. Close XrmToolBox.
2. Open the plugins folder: `%APPDATA%\MscrmTools\XrmToolBox\Plugins`. For a portable XrmToolBox, use the `Plugins` folder next to `XrmToolBox.exe`.
3. Copy the files as follows:
   ```text
   Plugins\
   ├─ EventPipelineInspector.dll
   └─ EventPipelineInspector\        ← dependencies (Core, ClosedXML, OpenXml, …)
   ```
4. If the files come from a zip or another machine, unblock them:
   ```powershell
   Get-ChildItem "$env:APPDATA\MscrmTools\XrmToolBox\Plugins\EventPipelineInspector*" -Recurse | Unblock-File
   ```
5. Start XrmToolBox and open **Event Pipeline Inspector**.

Dependencies live in their own sub-folder so that their versions never conflict with other tools. The Dataverse SDK and Newtonsoft.Json are provided by XrmToolBox and are not shipped.

## Requirements and permissions

- XrmToolBox 1.2025.10 or later, .NET Framework 4.8.
- Dataverse online, or Dynamics 365 on-premises 9.x.
- **System Administrator** security role. The tool reads system tables (plugin registrations, workflows, flow definitions, solution layers, trace logs) that other roles cannot fully see. A partial read would give a wrong pipeline, so the role is checked when loading and a warning is shown when it is missing.
- **Cloud flows outside solutions are always included.** They run like any other flow, so leaving them out would give a wrong result. A Dataverse subscription (`callbackregistration`) whose flow definition cannot be read is still shown, as *Dataverse subscription (created by …)*, because it does run.

## Quick start

1. Connect to an environment in XrmToolBox and open Event Pipeline Inspector.
2. Click **Load data**. The whole environment is read once per connection; afterwards, switching tables is instantaneous.
3. Pick a **Table** and a **Message**, or click them in the tree on the left.
4. Click any card to see its details on the right.
5. Open the **Simulation** tab, tick a column, click **Simulate**.
6. Press `Ctrl+E` to export the result.

No environment at hand? Use the **⋯** menu > **Demo environment**: a fictitious Contoso environment with plugins, workflows, flows, business rules and a loop to find.

Useful toolbar options:

- **Include disabled** shows disabled steps, workflows and flows. Rule A15 always evaluates them.
- **Include Microsoft** shows the steps of Microsoft and ISV solutions. They are hidden by default because there can be thousands of them, but the simulation always takes them into account.
- **Solution / Only this solution** highlights the elements of one solution, or restricts the view to them.

## Try it with the sample files

The [`samples`](samples) folder contains two saved environments of a fictitious Contoso company. They open **without any Dataverse connection**:

| File | Content |
| --- | --- |
| [`contoso-dev.json`](samples/contoso-dev.json) | DEV environment: plugins, a webhook, real-time and background workflows, cloud flows (one outside any solution), a business rule, a calculated column, a Custom API, and a loop to find. |
| [`contoso-prod.json`](samples/contoso-prod.json) | The same environment in PROD, with three differences: a flow missing, a different rank, a different filter. |

Each element of the file describes one thing that runs. For example, the cloud flow *Key account alert* triggers on Update of `revenue`, only when the filter expression is true, and writes `description`:

```json
{
  "Kind": "CloudFlow",
  "Name": "Key account alert",
  "Entity": "account",
  "Message": "Update",
  "Mode": "Async",
  "FilteringAttributes": [ "revenue" ],
  "FilterExpression": "revenue gt 1000000",
  "Scope": "Organization",
  "RunAs": "Flow owner",
  "Writes": [ "description" ],
  "WritesSource": "Definition"
}
```

### Walkthrough: simulate a change of revenue

1. Download [`contoso-dev.json`](samples/contoso-dev.json).
2. In Event Pipeline Inspector, open the **⋯** menu > **Open an environment (JSON)** and select the file. The banner shows *Offline: environment contoso-demo*.
3. Select **Account** > **Update** in the tree. Twelve elements appear on the timeline and twelve alerts in the **Alerts** tab, including an **A01 Potential loop**: `RollupToParent` writes `revenue`, which is one of its own trigger columns.
4. Open the **Simulation** tab and tick **Annual Revenue (revenue)**.
5. In **Sample values**, enter `revenue` = `2500000`, then click **Simulate**.
6. Read the result wave by wave:
   - **Wave 1**: *Recalculate segment*, *CalculateCreditLimit*, *SyncToErp* and *Teams synchronization* (no filter), *RollupToParent*, *AuditTrail* and the *Key account alert* flow (its filter `revenue gt 1000000` is true for 2,500,000) are **triggered**. *ValidateVat* and *Notify the account manager* are **not triggered**: their columns did not change. `creditlimit` and `customertypecode`, written in PreOperation, are added to the same operation.
   - **Wave 2**: the columns written after the platform operation (`revenue` by *RollupToParent*, `description` by the flow) start a new Update, and `revenue` triggers the same elements again: the loop is confirmed and reported as **A01**.
   - The summary at the top gives the number of elements triggered and the **estimated synchronous time**.
7. Change the sample value to `500000` and simulate again: the *Key account alert* flow is now **not triggered**.
8. Remove the sample value: the flow becomes **conditional**, because its filter cannot be evaluated.

### Walkthrough: compare DEV and PROD

1. With `contoso-dev.json` open, choose **⋯ > Compare**.
2. Keep **Current environment** as the source, select [`contoso-prod.json`](samples/contoso-prod.json) as the target, and click **Compare**.
3. Three differences are listed: *Teams synchronization* exists only in DEV, *SyncToErp* has rank 1 in DEV and 3 in PROD, and *ValidateVat* filters on `vatnumber` in DEV but on `name, vatnumber` in PROD.

The same data is used by the **Demo environment** command of the **⋯** menu.

## The timeline

```mermaid
flowchart LR
    BR[Entity-scope<br/>business rules] --> PV[PreValidation<br/>stage 10]
    PV --> PRE[PreOperation<br/>stage 20]
    PRE --> OP[Platform operation<br/>stage 30]
    OP --> POST[PostOperation<br/>stage 40]
    POST --> ASYNC[Asynchronous, after commit<br/>async plugins, background workflows,<br/>cloud flows, webhooks]
    subgraph Transaction [Database transaction]
        PRE
        OP
        POST
    end
```

- Inside a lane, elements are sorted by **rank** (execution order), then by kind.
- Elements inside the **database transaction** are framed: an exception there rolls back the whole operation.
- **PreValidation** runs outside the transaction for a top-level call, and inside it when called from another plugin.
- An **"order?"** badge marks elements that share the same stage and rank: their relative order is not guaranteed.
- An Update that contains `ownerid` or `statecode` also runs the **Assign** / **SetState** steps, and the reverse is true. These implicit elements are shown with the message that brings them.
- Informational elements, such as calculated columns, duplicate detection, SLAs and routing rules, have their own lane. Form scripts are listed in the **Form JavaScript** tab: they run in the browser, not in the server pipeline.
- Each card shows the kind of element (P plugin, W workflow, F flow, R business rule, H webhook…), its rank, its trigger columns and its badges: highest alert, image count, managed state, "outside solution".

PostOperation and asynchronous lanes, after the commit:

![PostOperation and asynchronous lanes](docs/images/timeline-async.png)

The **table view** lists the same elements in a sortable grid, which is easier to read when a message has dozens of steps. It is selected automatically above 30 elements, and can be toggled at any time:

![Table view](docs/images/table-view.png)

## Sources read

| Element | Read from | Notes |
| --- | --- | --- |
| Plugin steps, images | `sdkmessageprocessingstep`, `sdkmessageprocessingstepimage`, `plugintype`, `pluginassembly`, `pluginpackage` | Stage, mode, rank, filters, images, run-as user, configuration. Secure configuration is never read. |
| Webhooks, service endpoints | `serviceendpoint` | Synchronous calls are flagged (A08). |
| Custom APIs | `customapi` | Main operation and the steps registered on it. |
| Classic workflows | `workflow` (XAML), `processtrigger` | Trigger columns, scope, conditions and every write, including child workflows and custom activities. |
| Business rules | `workflow`, `processtrigger` | Entity scope is placed on the timeline; form scope is informational. |
| Cloud flows | `workflow` (`clientdata`), `callbackregistration` | Trigger table and message, filtering columns, filter expression, trigger conditions, scope, run-as, and the Dataverse actions with their If / Switch / Foreach branches. |
| Calculated and rollup columns | Table metadata | Formula columns are parsed to find the columns they read. |
| Duplicate detection, SLAs, routing rules | `duplicaterule`, `duplicaterulecondition`, `sla`, `routingrule` | Informational. |
| Form scripts | `systemform` | OnLoad, OnSave and OnChange handlers. |
| Statistics | `plugintypestatistic` | Average duration and failures (A04, A05). |
| Solutions and layers | `solution`, `solutioncomponent`, `msdyn_componentlayer` | Solution membership, managed state, unmanaged layers (A13). |
| Users | `systemuser`, `team`, `role` | Run-as validity (A09), administrator check. |
| Trace log | `plugintracelog` | Observed mode. |

## Field change simulation

![Simulation of a change of revenue on account](docs/images/simulation.png)

Tick the columns modified by the operation and click **Simulate**. The engine replays the pipeline:

- **Wave 1** is the operation itself. Each element is classified:
  - **Triggered**: a modified column is in its filtering attributes, or it has no filter;
  - **Conditional**: it depends on a value that cannot be known statically (flow filter expression, trigger condition, workflow branch);
  - **Not triggered**: none of its trigger columns is modified.
- Each triggered element **writes** columns. Writes on the same record in PreOperation join the current operation. Other writes start a **new wave**, on the same table or on other tables. Up to 8 waves are followed by default.
- **Conditions are evaluated** with the *sample values* you type: If / Else branches of workflows and business rules, If / Switch actions and trigger conditions of flows, and OData filter expressions. Evaluation uses three-valued logic: true, false or unknown, and unknown means "conditional".
- **Child workflows** are followed recursively. **Relationship cascades** (Assign and Delete on 1:N relationships) generate the matching operations on the related tables.
- **Unknown writes**: when a plugin, a custom workflow activity or an external system may write but its columns are not known, the *pessimistic* option assumes it may write any column, and elements downstream become *conditional*. Declare the real columns (see [annotations](#writes-made-by-code-annotations-and-assembly-scan)) to remove the uncertainty.
- **Loop detection**: an element that re-triggers itself, or a chain deeper than the limit, raises an A01 alert. Its severity is lowered when the code tests `context.Depth` or compares with the PreImage.
- **Estimated synchronous time** adds up the average duration of each synchronous plugin, from the platform statistics.

The simulation always works on the complete pipeline, whatever the display filters.

## Alert rules

| Code | Rule | Default severity | Raised when |
| --- | --- | --- | --- |
| A01 | Potential loop | Critical | An element writes a column that re-triggers itself, or two elements re-trigger each other. Lowered when the code has a depth or PreImage guard, or when the write is conditional. |
| A02 | Update step without filtering | High | A plugin step on Update has no filtering attributes: it runs on every update. |
| A03 | Duplicate rank | Medium | Several elements share the same stage and rank: their order is not guaranteed. |
| A04 | Slow synchronous plugin | High | Average duration above the threshold (2,000 ms by default). |
| A05 | High failure rate | High | Failure rate above the threshold (5 % by default, from 20 executions). |
| A06 | Async jobs kept | Medium | An asynchronous step does not delete its successful jobs, so the `asyncoperation` table grows. |
| A07 | Full image | Medium | A pre or post image contains every column. |
| A08 | Synchronous external call | High | A webhook or service endpoint is called synchronously, inside the transaction. |
| A09 | Invalid impersonation | High | An element runs as a disabled or deleted user. |
| A10 | Flow too wide | Medium | An organization-scope flow on Update has neither trigger columns nor a filter expression. |
| A11 | Write conflict | High | Several elements of the same wave write the same column. |
| A12 | Plugin on read | High | A synchronous step on Retrieve or RetrieveMultiple slows down every form and view. |
| A13 | Unmanaged layer | Medium | An unmanaged (Active) layer sits on top of a managed component. |
| A14 | Classic workflow | Info | A classic background workflow: candidate for Power Automate or an asynchronous plugin. |
| A15 | Inactive element | Info | A disabled element still present in solutions. |

Each alert comes with its reason and a recommendation. Thresholds, enabled rules and severities can be changed in the settings. An alert can be **ignored** for one environment; it stays visible with **Show ignored**.

![Alerts of account / Update](docs/images/alerts.png)

## Observed mode (Plugin Trace Log)

The static analysis shows what *can* run. The **Observed mode** tab shows what *did* run:

1. Enable the Plugin Trace Log in the environment: *Settings > Administration > System settings > Customization*.
2. Choose the number of hours to read, and optionally limit the read to the current table and message.
3. Click **Read the Plugin Trace Log**.

Executions are grouped by operation (correlation id). Child pipelines, such as a plugin that updates another record, are nested by depth, with duration and failures. This is the best way to confirm a suspected loop, or to see the real writes of a plugin whose code is not annotated.

## Export and documentation

Press `Ctrl+E` or use **Export**:

| Format | Content | Typical use |
| --- | --- | --- |
| **Markdown** (`.md`) | Timeline per lane, alerts, simulation | Wiki, Azure DevOps, GitHub, technical documentation |
| **Excel** (`.xlsx`) | Elements, alerts and simulation in separate sheets | Audit, review with the team |
| **HTML** (`.html`) | Standalone page, no external dependency | Send by e-mail, attach to a ticket |
| **Mermaid** (`.mmd`) | Flow diagram of the pipeline | Diagrams in Markdown tools |
| **JSON** (`.json`) | Complete pipeline document | Automation, diffing, archiving |
| **Text** | Short summary | Clipboard (**Copy a summary**) |

**Multi-table export** (**⋯** menu) documents several tables, or a **whole solution**, in one go, with a summary page that links every table and message.

![Multi-table export](docs/images/multi-export.png)

## Offline snapshots (JSON)

- **⋯ > Save environment (JSON)** saves everything that was loaded: elements, solutions and the columns of the tables already opened.
- **⋯ > Open an environment (JSON)** reopens it **without any connection**. The timeline, simulation, alerts, exports and comparison all work.

Snapshots contain component definitions (names, steps, workflow and flow definitions), never business data or secure configurations. Typical uses:

- analysing a production environment from a machine without access to it;
- keeping a dated picture of the configuration before a deployment;
- sharing a reproducible case with a colleague.

To use the simulation offline on a table, open that table once before saving, so that its columns are loaded.

## Environment comparison

**⋯ > Compare** compares two environments: the current one, or JSON snapshots saved from DEV, TEST or PROD. For each table and message, it lists:

- elements present on one side only;
- elements whose stage, rank, mode, filtering attributes, images, state or run-as user differ.

The result can be exported to Markdown or HTML. It is a quick check after a deployment, or when a behaviour differs between two environments.

![Comparison of DEV and PROD](docs/images/compare.png)

## Writes made by code: annotations and assembly scan

Workflows, business rules and flows are declarative, so their writes are read exactly. Plugin code is not, so the tool uses three sources:

1. **Annotations**: a local JSON file that you maintain, editable from the details panel (**Declare the columns written…**) or from **⋯ > Edit the plugin annotations file**.
2. **Assembly scan** (enabled by default): the plugin assembly is read without running it. The scan finds `entity["column"] = …`, `SetAttributeValue`, early-bound property setters, and the `context.Depth` and PreImage guards. This is a heuristic.
3. **Observed mode**: the Plugin Trace Log shows the real follow-up operations.

The annotations file is `%APPDATA%\MscrmTools\XrmToolBox\Settings\EventPipelineInspector\annotations.json`. It is keyed by plugin type, by webhook / service endpoint name, or by custom workflow activity type:

```json
{
  "Contoso.Plugins.Account.CalculateCreditLimit": {
    "writes": { "account": [ "creditlimit" ], "contact": [ "description" ] },
    "creates": [ "task" ],
    "deletes": [],
    "guards": [ "depth" ],
    "notes": "Updates the credit limit and informs the primary contact"
  },
  "ERP webhook": {
    "writes": { "account": [ "accountnumber", "creditonhold" ] },
    "notes": "The ERP writes back to Dataverse a few seconds later"
  }
}
```

- `writes`: columns written, per table.
- `creates`, `deletes`: tables where records are created or deleted.
- `guards`: `depth` (the code stops when `context.Depth > 1`) and/or `preimage` (the code compares with the PreImage before writing). Guards lower the severity of A01.
- `notes`: free text, shown in the details panel and in exports.

The same information can be entered without editing the file, from **Declare the columns written…** in the details panel:

![Declaring the columns written by a plugin](docs/images/annotations.png)

## Settings

**⋯ > Settings**:

| Setting | Default |
| --- | --- |
| A04 – slow plugin threshold | 2,000 ms |
| A05 – failure rate threshold / minimum executions | 5 % / 20 |
| Simulation – maximum waves | 8 |
| Microsoft / ISV prefixes (treated as Microsoft elements) | `msdyn_`, `adx_`, `mspp_`, `msfp_`, `mspcat_`, `msdynce_`, `Microsoft.` |
| Enabled rules | All |
| Read plugin assemblies to detect written columns | On |
| Check unmanaged layers (A13) | On |
| Plugin annotations file | `annotations.json` in the settings folder |
| Language | English (French available) |

Settings are stored in `%APPDATA%\MscrmTools\XrmToolBox\Settings\EventPipelineInspector\settings.json`, together with the alerts ignored per organization and the last table and message opened.

![Settings](docs/images/settings.png)

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+F` | Search in the timeline |
| `F5` | Refresh (reload the environment) |
| `Ctrl+E` | Export |

## Performance

- The environment is read **once per connection**, with paged queries of 5,000 rows. Every timeline, simulation and export is then computed in memory, without any network call.
- The columns of a table are loaded the first time it is opened, in the background.
- The navigation tree (every table × message, with its alerts) is computed **in parallel and in the background**, and kept per filter combination. With about 24,000 steps, Dynamics 365 first-party apps included, switching **Include Microsoft** takes about 2 seconds without freezing the interface.
- The assembly scan and the layer check (A13) are the slowest parts of a load. Both can be turned off in the settings.

## Security and privacy

- **Read-only**: the tool only uses retrieve and metadata requests. It never creates, updates or deletes anything.
- **Secure configurations** of plugin steps are never read.
- **No business data** is read, except the Plugin Trace Log in observed mode, which contains what plugins traced.
- **No telemetry**: nothing is sent anywhere. Settings, annotations and exports stay on your machine.

## Known limitations

- **Plugin code**: writes are known from annotations, the heuristic assembly scan or the observed mode. Anything else is covered by the pessimistic assumption, which gives a "conditional" result.
- **Conditions**: only comparisons between a column of the record and a constant are evaluated. Conditions on variables, related records, waits or "Apply to each" loops are classified "conditional".
- **External systems**: a system that writes back to Dataverse starts a new operation, with another correlation id. Its writes are known only if declared in the annotations.
- **Entity-scope business rules**: their exact position in the server pipeline is not documented by Microsoft. They are shown in a separate banner before the stages.
- **Form scripts** are listed, but not simulated: they run in the browser.
- **Low-code plugins (Power Fx)** appear as regular steps; their formulas are not analysed.

## Troubleshooting and FAQ

**The tool does not appear in XrmToolBox.**
Check that `EventPipelineInspector.dll` is directly in `Plugins` and that its dependencies are in `Plugins\EventPipelineInspector\`, then unblock the files (see [Manual installation](#manual-installation)). The XrmToolBox logs are in `%APPDATA%\MscrmTools\XrmToolBox\Logs`.

**A warning says I am not System Administrator.**
Some system tables are only partly visible to other roles, so the pipeline may be incomplete. Use an account with the System Administrator role.

**A flow I know about is missing.**
Check that it is turned on and that its trigger is the Dataverse trigger *When a row is added, modified or deleted*. Flows outside solutions are included. A subscription whose definition cannot be read appears as *Dataverse subscription (created by …)*.

**Too many A02 alerts when Microsoft steps are included.**
That is expected: many first-party steps have no filtering attributes. Leave **Include Microsoft** off for everyday work, or ignore these alerts per environment.

**The simulation says "conditional" everywhere.**
An element with unknown writes is upstream. Open it and declare its real columns with **Declare the columns written…**, or turn off the pessimistic option to see the optimistic result.

**Can I analyse an environment without connecting to it?**
Yes. Ask someone with access to save it with **⋯ > Save environment (JSON)**, then open the file with **⋯ > Open an environment (JSON)**.

## Architecture

```text
EventPipelineInspector.sln
├─ src/EventPipelineInspector.Core/          netstandard2.0, NuGet package HamzaBarrak.EventPipelineInspector.Core
│  ├─ Model/        EventNode, EventGraph, Alert, SimulationResult, ConditionNode, ObservedExecution
│  ├─ Sources/      plain Dataverse records and their conversion into EventNode (pure functions):
│  │                plugin steps, classic workflows, business rules, cloud flows, Custom APIs,
│  │                informational elements, form scripts, enrichment (statistics, solutions, users, layers)
│  ├─ Parsing/      classic workflows through Xrm.Workflow.Core, provisional reader for business rules and
│  │                calculated columns, flow clientdata, flow expressions, OData filters
│  ├─ Engine/       EventGraphBuilder, EnvironmentSnapshot, PipelineOrderer, SimulationEngine, AllColumnsSweep,
│  │                NavigationSummary, PluginWritesResolver (annotations), DemoEnvironment
│  ├─ Rules/        RuleEngine and rules A01–A15
│  ├─ Export/       Markdown, HTML, Mermaid, JSON, text, multi-table
│  ├─ Comparison/   environment comparison
│  ├─ Settings/     settings and plugin annotations
│  └─ Localization/ English and French texts
├─ src/EventPipelineInspector.Dataverse/     net48: Dataverse queries (SDK), EnvironmentLoader, assembly scan,
│                                            Plugin Trace Log
├─ src/EventPipelineInspector.AssemblyScanner/ netstandard2.0, NuGet package HamzaBarrak.EventPipelineInspector.AssemblyScanner:
│                                            reads plugin assemblies without loading them (System.Reflection.Metadata)
├─ src/EventPipelineInspector.Export.Excel/  netstandard2.0: Excel export (ClosedXML)
├─ src/EventPipelineInspector.XTB/           XrmToolBox plugin: timeline, details, tabs, dialogs
├─ tests/EventPipelineInspector.Tests/       xUnit: golden master, readers, parsing, engine, rules, export, contract
├─ tools/EventPipelineInspector.Compare/     read-only before / after comparison on a real environment
└─ build/                                    NuGet specification, icon and packaging script
```

`EnvironmentLoader` (Dataverse project) reads the environment once: each reader runs its queries, turns the rows into plain records and lets the core convert them into `EventNode`. The result is an `EnvironmentSnapshot`. For each table and message, `EventGraphBuilder` selects the elements, including steps registered for all tables and implicit Assign / SetState steps, and `PipelineOrderer` sorts them into lanes. `RuleEngine` then evaluates the alerts on that graph, and `SimulationEngine` replays it wave after wave.

Classic workflows are read with [Xrm.Workflow.Core](https://github.com/HamzaBARRAK/XrmWorkflowCore), the workflow library shared by the author's tools. Business rules and calculated column definitions are still read by an internal, provisional reader until the library reads them ([docs/xrmworkflowcore-gaps.md](docs/xrmworkflowcore-gaps.md)).

The plugin is shipped as one file. ILRepack merges the Core, Dataverse, AssemblyScanner and Export.Excel libraries and Xrm.Workflow.Core into `EventPipelineInspector.dll` and makes them internal (`/internalize`), so they never clash with another version loaded by another tool. Third-party libraries (ClosedXML, OpenXml...) stay in `Plugins\EventPipelineInspector\`.

### Core package for other tools

`HamzaBarrak.EventPipelineInspector.Core` (.NET Standard 2.0, MIT) contains:

- the model;
- the conversion of Dataverse records;
- the rules A01–A15;
- the simulation by waves, and the sweep of every table and message "the caller sends every column";
- the comparison and the exports;
- for audits: the fingerprint of the rules and settings, the origin of the nodes set by the caller (customer, Microsoft,
  third party), the document of a part of a graph, and the version of the core.

The caller reads Dataverse and passes plain records (`PluginStepRecord`, `WorkflowRecord`...): the package has no dependency on the Dataverse SDK, XrmToolBox or ClosedXML. Its public API is a contract: it only changes by additions. See [its README](src/EventPipelineInspector.Core/README.md) for an example and the guarantees: no global state, facts readable by a program on each alert, and the stable document format `EventPipelineInspector/1`. The changes are listed in the [CHANGELOG](CHANGELOG.md).

The assembly scan, which guesses what a plugin writes from the literals of its code, is a separate package:
`HamzaBarrak.EventPipelineInspector.AssemblyScanner` (.NET Standard 2.0, MIT, [README](src/EventPipelineInspector.AssemblyScanner/README.md)).
The Dataverse queries stay in the tool and are not part of any package.

## Extending the tool

Readers, enrichers, alert rules and exporters are discovered by reflection. Adding one means adding a class:

| Extension point | Interface | Project |
| --- | --- | --- |
| New source of elements | `IEventSourceReader` (queries), with its conversion in `Core/Sources` | Dataverse |
| Extra information on elements | `INodeEnricher` | Dataverse |
| New alert rule | `IAlertRule`, or derive from `AlertRuleBase` | Core |
| New export format | `IExporter` | Core (or its own library, like Excel) |

Example of an alert rule:

```csharp
public class A16TooManyStepsRule : AlertRuleBase
{
    public override string Code => "A16";
    public override Severity DefaultSeverity => Severity.Medium;

    public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings)
    {
        var steps = Active(graph).Where(IsStep).ToList();
        if (steps.Count > 20)
            yield return Create(graph, $"{steps.Count} plugin steps on {graph.Entity} / {graph.Message}.", steps.ToArray());
    }
}
```

## Building from source

Requirements: Windows, a recent .NET SDK (it builds the .NET Framework 4.8 projects) and PowerShell.

```powershell
git clone https://github.com/HamzaBARRAK/EventPipelineInspector.git
cd EventPipelineInspector
dotnet build EventPipelineInspector.sln -c Release
dotnet test tests/EventPipelineInspector.Tests/EventPipelineInspector.Tests.csproj -c Release
```

Package and deploy locally:

```powershell
# Builds, runs the tests and creates both NuGet packages in artifacts\ (downloads nuget.exe once):
# HamzaBarrak.XrmToolBox.EventPipelineInspector (the tool) and HamzaBarrak.EventPipelineInspector.Core (the core)
./build/pack.ps1 -ReleaseNotes "What changed"
# Same, and copies the plugin into the local XrmToolBox Plugins folder (XrmToolBox must be closed)
./build/pack.ps1 -Deploy
```

The version follows the XrmToolBox convention `1.YYYY.M.D` and can be forced with `-Version 1.2026.12.19`. Both packages share it.

The tests include a **golden master**: every visible result is compared with the files of `tests/EventPipelineInspector.Tests/Golden`, which were generated by version 1.2026.12.18. This covers graphs, alerts, simulations, exports, the navigation tree, the comparison and the environment load on a fixed in-memory Dataverse. Any difference fails the tests. The references are regenerated only on purpose, with `EPI_GOLDEN=update`.

`tools/EventPipelineInspector.Compare` compares two versions on a real environment, strictly read only: writes and every request outside a short list of reads are refused. See its `README.txt`.

The complete functional specification is in [Event Pipeline Inspector – XrmToolBox Plugin Specification.md](Event%20Pipeline%20Inspector%20–%20XrmToolBox%20Plugin%20Specification.md).

## License and author

Released under the [MIT License](LICENSE).

Created by **Hamza BARRAK**. Issues and suggestions are welcome on [GitHub](https://github.com/HamzaBARRAK/EventPipelineInspector/issues).

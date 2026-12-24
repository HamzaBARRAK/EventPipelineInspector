# Event Pipeline Inspector Core

The core of [Event Pipeline Inspector](https://github.com/HamzaBARRAK/EventPipelineInspector), the XrmToolBox tool that shows
everything Dataverse runs when a record of a table receives a message: plugin steps, real-time and background workflows,
cloud flows, business rules, webhooks, service endpoints and Custom APIs, on one ordered timeline.

The package contains the model and the analysis, and it does not read Dataverse itself. The caller reads Dataverse with the
SDK, the Web API or files, and passes plain records. The package then provides:

- **the model**: `EventNode`, `EventGraph`, `EnvironmentSnapshot`, conditions and write groups;
- **the conversion** of plain Dataverse records (`PluginStepRecord`, `WorkflowRecord`, `CallbackRegistrationRecord`...) into
  `EventNode`, with pure functions (`PluginStepNodes`, `WorkflowNodes`, `BusinessRuleNodes`, `CloudFlowNodes`,
  `CustomApiNodes`, `InformationalNodes`, `Enrichment`);
- **the 15 alert rules A01 to A15**: loops, unfiltered updates, duplicate ranks, slow plugins, failure rate, full images,
  synchronous external calls, invalid impersonation, unmanaged layers...;
- **the simulation by waves**: the columns changed by a caller, then what each element writes, wave after wave (domino effect),
  with sample values for the conditions and loop detection;
- **the comparison** of two environments and the **exports** Markdown, HTML, Mermaid, text and JSON, in the document format
  `EventPipelineInspector/1`.

Target: .NET Standard 2.0. Dependencies: `Newtonsoft.Json` (13.0.1 or later) and `HamzaBarrak.Xrm.Workflow.Core`
(1.2026.12.25 or later), which reads the XAML of classic workflows, business rules and calculated columns. No dependency on the Dataverse SDK, XrmToolBox or ClosedXML.

## Example

```csharp
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using EventPipelineInspector.Core.Sources;

// 1. Records read by the caller (one object per Dataverse row).
var query = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };
var nodes = new List<EventNode>();
nodes.AddRange(PluginStepNodes.Build(steps, pluginTypes, assemblies, endpoints, packages, images, query));
nodes.AddRange(WorkflowNodes.Build(workflows, query));
nodes.AddRange(BusinessRuleNodes.Build(workflows, processTriggers, query));
nodes.AddRange(CloudFlowNodes.Build(workflows, callbackRegistrations, entitySetNames, query));

var settings = new RuleSettings();                        // defaults, no file needed
var snapshot = new EnvironmentSnapshot { Nodes = EventGraphBuilder.Merge(nodes) };
EventGraphBuilder.ApplyMicrosoftFlag(snapshot.Nodes, settings);

// 2. Ordered pipeline of a table and a message, and its alerts.
var builder = new EventGraphBuilder();
var graph = builder.BuildGraph(snapshot, "account", "Update", new PipelineQuery());
List<Alert> alerts = new RuleEngine().Evaluate(graph, settings);

// 3. Simulation: what happens when a caller changes the revenue of an account.
var engine = new SimulationEngine((entity, message) => builder.BuildGraph(snapshot, entity, message, new PipelineQuery()));
var request = new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "revenue" } };
request.SampleValues["revenue"] = "2500000";
SimulationResult result = engine.Simulate(request);
List<Alert> loops = new RuleEngine().EvaluateSimulation(result, graph, settings);

// 4. Document EventPipelineInspector/1 (the files of the tool).
using (var file = File.Create("environment.json"))
    JsonExporter.Write(new PipelineDocument { Snapshot = snapshot, Graphs = { graph }, Alerts = alerts }, file);
PipelineDocument document = JsonExporter.Read(File.ReadAllText("environment.json"));
```

## For audits

```csharp
// Who ships each element, by the caller's own rules (publishers, solutions...): filters, rules and exports follow it.
EventGraphBuilder.ApplyOrigins(snapshot.Nodes, node => IsOurs(node) ? NodeOrigin.Customer : (NodeOrigin?)null);

// Fingerprint of the analysis, to store with the audit: same fingerprint = same core version, rules and settings.
string fingerprint = new RuleEngine().Fingerprint(settings);    // "1.2026.12.25-3f9a0c1b2d4e5f60"
string core = EventGraphBuilder.CoreVersion;                     // version of the core, even when merged into another tool

// Every table and message, "the caller sends every column": the loops (A01) of the whole environment, limited in duration.
SweepResult sweep = AllColumnsSweep.Run(snapshot, new RuleEngine(), settings,
    new SweepOptions { MaxWaves = 8, MaxDurationPerSimulation = TimeSpan.FromSeconds(5), MaxDuration = TimeSpan.FromMinutes(2) });
foreach (var entry in sweep.Entries.Where(e => e.Alerts.Count > 0))
    Console.WriteLine($"{entry.Entity} / {entry.Message}: {string.Join(", ", entry.LoopNodeKeys)}");

// Document EventPipelineInspector/1 of some nodes of a graph (an alert is kept when all its nodes are kept).
PipelineDocument part = PipelineDocument.FromSubgraph(graph, alerts[0].NodeKeys, alerts);
```

The sweep simulates in memory, with the graphs built once per table and message: about 1.5 s for 71,000 steps on 2,000
tables (performance test of the repository). `SweepResult.Skipped` counts the tables and messages not reached within
`MaxDuration`, and `SweepEntry.TimeLimitReached` marks a simulation stopped by `MaxDurationPerSimulation`.

## Guarantees

- **Stable API.** The public API is a contract: later versions only add to it.
- **Plain classes.** The model and the records are plain classes with `get; set;` properties and `List<T>`, as the tool uses
  them. The contract covers the names and the types, not immutability. The core never changes what it is given, except the
  functions whose purpose is to change nodes: `Enrichment.Apply*`, `EventGraphBuilder.ApplyMicrosoftFlag` and
  `ApplyOrigins`, `PluginWritesResolver.ApplyAnnotations`, `WorkflowNodes.ApplyFlatWrites`.
- **The caller reads Dataverse.** The queries (SDK, Web API, files) are not part of the package: the caller converts its
  rows into the records of `EventPipelineInspector.Core.Sources`. `Columns.Split` splits the column lists of Dataverse.
- **Versions.** `EventGraphBuilder.CoreVersion` is the version of the package. `ToolVersion` is the version of the assembly
  that contains the core, which is the host's version when the core is merged into it.
- **No global state.** Rules and simulation change no static field and leave their inputs unchanged. The display language
  (`L.Language`, English by default, `"fr"` for French) is the only global setting, and the analysis never changes it.
  `L.Language` is global to the process: a multi-user host must rely on the codes and the facts, not on the texts
  (`Title`, `Reason`, `Recommendation`, `SimulationResult.Notes`).
- **Facts for programs.** Each alert gives its code, severity, nodes (`NodeKeys`, `NodeIds`), columns (`Columns`), simulation
  wave (`Wave`) and a stable key (`IgnoreKey`: code and first node id). The key does not depend on the texts, the conditions
  or the language. `SimulationResult` also exposes `LoopNodeKeys`, `GuardedLoopNodeKeys`, `DepthLimitReached` and
  `LoopDetectedAtWave`.
- **Structured facts.** `Alert.Facts` holds facts independent of the language, with the stable keys of `AlertFacts`
  (keys are only added, never renamed); values are `"true"` / `"false"` or invariant numbers. The rules that give no fact
  leave it empty.

  | Key | Rule | Value |
  |---|---|---|
  | `guarded` | A01 | every element of the loop tests `context.Depth` or compares with the PreImage |
  | `conditional` | A01 | the loop only happens through writes made under a condition |
  | `wave` | A01 of a simulation | wave where the loop was found |
  | `depthLimitReached` | A01 of a simulation | the chain reached the maximum number of waves |
- **Stable format.** The document format `EventPipelineInspector/1` does not change. The facts added for programs (`Columns`,
  `Wave`, `Facts`, `LoopDetectedAtWave`, `LoopColumns`, `EventNode.Origin`) are not serialized.

The assembly scanner that guesses what a plugin writes is a separate package: `HamzaBarrak.EventPipelineInspector.AssemblyScanner`.

## Reading of the definitions

Classic workflows, business rules and calculated column definitions are all read with `Xrm.Workflow.Core`: the package has
no XAML reader of its own. The tests of the repository check, on every test definition, that nothing the former reader of
the tool gave is lost and that every difference is one of the reading corrections listed in `CHANGELOG.md`.

## License

MIT, © 2026 Hamza BARRAK. Changes are listed in `CHANGELOG.md`.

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
(1.2026.12.23 or later), which reads the XAML of classic workflows. No dependency on the Dataverse SDK, XrmToolBox or ClosedXML.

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

## Guarantees

- **Stable API.** The public API is a contract: later versions only add to it.
- **No global state.** Rules and simulation change no static field and leave their inputs unchanged. The display language
  (`L.Language`, English by default, `"fr"` for French) is the only global setting, and the analysis never changes it.
- **Facts for programs.** Each alert gives its code, severity, nodes (`NodeKeys`, `NodeIds`), columns (`Columns`), simulation
  wave (`Wave`) and a stable key (`IgnoreKey`: code and first node id). The key does not depend on the texts, the conditions
  or the language. `SimulationResult` also exposes `LoopNodeKeys`, `GuardedLoopNodeKeys`, `DepthLimitReached` and
  `LoopDetectedAtWave`.
- **Stable format.** The document format `EventPipelineInspector/1` does not change. The facts added for programs (`Columns`,
  `Wave`, `LoopDetectedAtWave`, `LoopColumns`) are not serialized.

## Reading of the definitions

- Classic workflows are read with `Xrm.Workflow.Core`. Anything the former reader of the tool read and the library does not
  give is kept from it.
- Business rules and calculated column definitions are still read by an internal, provisional reader, until
  `Xrm.Workflow.Core` reads them (see `docs/xrmworkflowcore-gaps.md` in the repository).

## License

MIT, © 2026 Hamza BARRAK. Changes are listed in `CHANGELOG.md`.

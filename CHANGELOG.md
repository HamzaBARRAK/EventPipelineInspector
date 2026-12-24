# Changelog

Versions are dated (`1.YYYY.M.D`). The XrmToolBox tool (`HamzaBarrak.XrmToolBox.EventPipelineInspector`), the core package
(`HamzaBarrak.EventPipelineInspector.Core`) and the assembly scanner (`HamzaBarrak.EventPipelineInspector.AssemblyScanner`) share
the same version.

## 1.2026.12.25

### Reading of business rules, calculated columns and waits

Business rules and calculated column definitions are now read with
[Xrm.Workflow.Core](https://github.com/HamzaBARRAK/XrmWorkflowCore) 1.2026.12.24, like classic workflows. The tool no longer
has a XAML reader of its own. The changes in what the tool shows are listed below, and each one is covered by a test.

5. **A column set in the "Otherwise" branch of a business rule carries the condition of that branch.** The former
   reader gave it the condition of the first branch: for "if name contains data, set description, otherwise set fax", fax
   was shown as set when the name contains data. The simulation now evaluates it on the right branch.
6. **Custom workflow activities are listed in the order of the workflow.** A custom activity found by correction 4 (an
   activity reference) used to be listed after the others.

Xrm.Workflow.Core 1.2026.12.24 also reads the date of nested waits on each wait and the steps of every branch of a wait.
With 1.2026.12.23 the tool already showed them, because it completed the library with its former reader. Nothing is
lost: the tests compare every test definition with the former reader, and every difference is one of the corrections 1 to 6.

### Packages for other tools

Changes of the packages for other tools, with no change in what the tool shows:

#### Core package (`HamzaBarrak.EventPipelineInspector.Core`)

- Depends on `HamzaBarrak.Xrm.Workflow.Core` 1.2026.12.25 or later (minimum version; same code as 1.2026.12.24).
- **Smaller public API.** `WorkflowXamlAnalyzer`, `XamlAnalysis` and `WorkflowNodes.WriteGroups` are internal: the reading
  of a XAML alone belongs to Xrm.Workflow.Core, and `WorkflowNodes.Build` does the whole conversion. In `Sources.Columns`,
  only `Split` stays public.
- `EventGraphBuilder.CoreVersion`: the version of the core package, which stays the same when the core is merged into
  another tool (`ToolVersion` is then the version of that tool).
- `RuleEngine.Fingerprint(settings)`: fingerprint of the analysis (core version, rules, settings that change the alerts),
  to store with an audit.
- `EventGraphBuilder.ApplyOrigins` and `EventNode.Origin` (`NodeOrigin`: customer, Microsoft, third party): the caller marks
  who ships each element, and the filters, rules and exports follow it. `Origin` is not serialized.
- `PipelineDocument.FromSubgraph`: document `EventPipelineInspector/1` of some nodes of a graph, with their alerts.
- `Alert.Facts` and `AlertFacts`: facts of an alert independent of the language, with stable keys. A01 gives `guarded`,
  `conditional`, and for a simulation `wave` and `depthLimitReached`. Not serialized.
- The public API is frozen (`PublicAPI.Shipped.txt`, checked at build time by PublicApiAnalyzers): later versions only add to it.
- `AllColumnsSweep.Run`: simulation of every table and message with "the caller sends every column", limited in waves and
  in duration (`SweepOptions`), with the A01 alerts of each one. About 1.5 s for 71,000 steps on 2,000 tables.

#### Assembly scanner package (`HamzaBarrak.EventPipelineInspector.AssemblyScanner`, new)

- The assembly scan of the tool (`AssemblyScanner`, `TypeScanResult`, namespace `EventPipelineInspector.Scanning`) is a
  separate .NET Standard 2.0 package. It depends only on `System.Reflection.Metadata`. It is still merged into the tool.

## 1.2026.12.23

### Workflow reading corrections

Classic workflows are now read with [Xrm.Workflow.Core](https://github.com/HamzaBARRAK/XrmWorkflowCore) 1.2026.12.23. This
corrects four points of the former XAML reader. These four corrections are the only changes in what the tool shows, and each
one is covered by a test.

1. **Compared values set through a variable are kept.** The workflow designer puts the value of a condition in a variable:
   the former reader lost it ("credit on hold equals" without a value). The condition now has its value ("credit on hold
   equals true"), and the simulation evaluates it on the sample values.
2. **The "Otherwise" and "Otherwise, if" branches carry the negation of the previous branches**, as Dataverse runs them:
   an "Otherwise, if" branch only runs when the previous branches are false. The "Otherwise" branch was an unknown
   condition "True", and an "Otherwise, if" branch only had its own condition.
3. **A wait with a timeout is an unknown "wait" condition.** It no longer shows the name of an internal variable
   (`WaitTimeoutStep2_condition`).
4. **Custom workflow activities called through an activity reference are detected.** Their writes are unknown, like those of
   the other custom activities, until they are declared in the annotations file or found by the assembly scan.

Nothing the former reader read correctly is lost. When `Xrm.Workflow.Core` does not give a column read, a write, a child
workflow or a custom activity, it is kept from the former reader (for example the column of a "wait until" date). Ignored
alerts stay ignored, because their key only depends on the rule code and the first element. Saved documents
`EventPipelineInspector/1` open as before.

Business rules and calculated column definitions are still read by the former reader, kept as a provisional internal reader
until `Xrm.Workflow.Core` reads them.

### Added

- NuGet package **HamzaBarrak.EventPipelineInspector.Core** (.NET Standard 2.0, MIT): model, conversion of Dataverse records,
  rules A01 to A15, simulation by waves, comparison and exports, without the Dataverse SDK. See its README.
- Facts readable by a program on each alert (`Columns`, `Wave`) and on the simulation (`LoopDetectedAtWave`, `LoopColumns`).
  They are not serialized, so the document format does not change.

### Changed

- The solution is split into `EventPipelineInspector.Core` (netstandard2.0), `EventPipelineInspector.Dataverse` (queries),
  `EventPipelineInspector.Export.Excel` and the XrmToolBox plugin. The libraries and `Xrm.Workflow.Core` are merged into
  `EventPipelineInspector.dll` (ILRepack, `/internalize`). The files installed in XrmToolBox keep the same names and
  folders.
- Golden master tests compare every visible result with version 1.2026.12.18. `tools/EventPipelineInspector.Compare` compares
  two versions on a real environment, strictly read only.

## 1.2026.12.18

First version published on the XrmToolBox Tool Library.

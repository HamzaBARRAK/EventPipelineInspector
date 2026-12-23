# Changelog

Versions are dated (`1.YYYY.M.D`). The XrmToolBox tool (`HamzaBarrak.XrmToolBox.EventPipelineInspector`) and the core package
(`HamzaBarrak.EventPipelineInspector.Core`) share the same version.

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

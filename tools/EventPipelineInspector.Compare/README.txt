Event Pipeline Inspector - before / after comparison (read only)
================================================================

What it does
  Loads the whole environment twice, with the published version 1.2026.12.23 (folder "before") and with the branch core-phase2
  (folder "after"): snapshot, every graph with its alerts and exports, the navigation tree and a series of simulations.
  It then compares the two captures and writes report.md.

Read only
  Every request goes through ReadOnlyOrganizationService: Create, Update, Delete, Associate and Disassociate are refused,
  and only the read requests RetrieveMultiple, Retrieve, WhoAmI, RetrieveVersion, RetrieveCurrentOrganization,
  RetrieveAllEntities and RetrieveEntity can be executed. Any other request stops the tool (exit code 3), before
  anything is sent to Dataverse. No secret is stored: the sign-in is interactive.

How to run (PowerShell, from this folder)
  .\compare.ps1 -Url https://<your-org>.crm.dynamics.com
  (or -Connection "<full connection string>" for another authentication)

  The two loads take a few minutes each on a large environment. Run them back to back, while nobody changes the
  customizations, otherwise the report also shows these changes.

Reading the report (out-<date>\report.md)
  - "no difference": expected. Both versions read the workflows with Xrm.Workflow.Core, and the branch core-phase2 only
    adds to the core package: nothing the tool shows may change.
  - The section "Classic workflows: reading corrections" counts the workflows whose reading by Xrm.Workflow.Core differs
    from the former reader (information, the same for both versions). A workflow with the category "other" is a defect.
  - The section "All columns sweep of the core" is measured on the second capture only (new in core-phase2): number of
    tables and messages simulated, loops found (A01) and duration. It is not a difference.
  - Any other difference: a defect, unless the customizations changed between the two loads. Send report.md.

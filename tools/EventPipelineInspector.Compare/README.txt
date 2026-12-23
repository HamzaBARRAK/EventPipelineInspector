Event Pipeline Inspector - before / after comparison (read only)
================================================================

What it does
  Loads the whole environment twice, with version 1.2026.12.18 (folder "before") and with the branch xrmworkflowcore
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
  - "no difference" or "no unexplained difference": OK.
  - "Differences explained by the workflow reading corrections": expected. They come only from the classic workflows
    whose reading is corrected by Xrm.Workflow.Core (see CHANGELOG: condition values, Otherwise branch, timeout waits,
    custom activities). The section "Classic workflows: reading corrections" counts the workflows per correction.
  - "UNEXPLAINED" differences, or a workflow with the category "other": a defect. Send report.md.

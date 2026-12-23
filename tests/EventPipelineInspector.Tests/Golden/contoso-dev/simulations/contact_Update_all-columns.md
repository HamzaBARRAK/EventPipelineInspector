# Pipeline – contact / Update
Environment: contoso-demo · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | all columns (via Assign: ownerid) | Calling user |  |  | Active |
| 1 | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | description | Calling user |  | account: revenue | Active |

## Alerts
No alert.

## Simulation
Modified columns : name (the caller sends every column)

23 elements triggered including 15 synchronous · estimated synchronous time 8545 ms (6 without statistics)

### Wave 1 – contact / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Filtering does not apply to this message |
| Triggered | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Filtered column present in the Target (the caller sends every column) |

### Wave 2 – account / Update (revenue)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Real-time workflow | Recalculate segment | Modified columns: revenue · may add customertypecode to the Target (condition) |
| Triggered | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Modified columns: revenue · adds creditlimit to the Target |
| Triggered | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | No filtering: every column |
| Triggered | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Modified columns: revenue |
| Triggered | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Modified columns: creditlimit, revenue |
| Triggered | Cloud flow | Teams synchronization | No filtering: every column |
| Conditional | Cloud flow | Key account alert | Depends on the filter revenue gt 1000000 |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |
| Not triggered | Business rule | Credit limit required | Conditions on other columns |
| Not triggered | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Assign step: runs only when ownerid is in the Target |
| Not triggered | Webhook | ERP webhook: Update of account | No filtered column modified |
| Not triggered | Background workflow | Notify the account manager | Not in the trigger list |
| Not triggered | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Message or columns not concerned |

### Wave 3 – account / Update (revenue; if description; ? Contoso.Plugins.Account.SyncToErp: Update of account)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Real-time workflow | Recalculate segment | Modified columns: revenue · may add customertypecode to the Target (condition) |
| Triggered | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Modified columns: revenue · adds creditlimit to the Target |
| Triggered | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | No filtering: every column |
| Triggered | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Modified columns: revenue |
| Triggered | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Modified columns: creditlimit, revenue |
| Triggered | Cloud flow | Teams synchronization | No filtering: every column |
| Conditional | Business rule | Credit limit required | May be triggered by the unknown writes of Contoso.Plugins.Account.SyncToErp: Update of account · may add creditonhold to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Webhook | ERP webhook: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Background workflow | Notify the account manager | May be triggered by the unknown writes of Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | May be triggered by the unknown writes of Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Cloud flow | Key account alert | Depends on the filter revenue gt 1000000 |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |
| Not triggered | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Assign step: runs only when ownerid is in the Target |

### Wave 3 – task / Create
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Task.AssignToQueue: Create of task | Filtering does not apply to this message |

### Wave 3 – contact / Update (description)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Modified columns: description |
| Not triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Assign step: runs only when ownerid is in the Target |

> Loop: account / Update is triggered again with the same columns (revenue, description).
> Loop: task / Create is triggered again with the same columns ().
> Loop: contact / Update is triggered again with the same columns (description).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Account.SyncToErp: Update of account
> External systems called by webhook / service endpoint may write back to Dataverse (new operation, outside this chain); declare their writes in the annotations file: ERP webhook: Update of account


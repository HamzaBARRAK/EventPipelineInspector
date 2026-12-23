# Pipeline – account / Retrieve
Environment: contoso-demo · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.MaskIban: Retrieve of account | – | Calling user |  | unknown (plugin code) | Active |

## Informational (calculated columns, rollups, duplicate detection, SLA, routing)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
|  | Calculated column | Margin (new_margin) | – |  |  | new_margin | Active |

## Alerts
- **A12** (High) Contoso.Plugins.Account.MaskIban: Retrieve of account: synchronous step on Retrieve. → _Check the impact on every view and every form._

## Simulation
Modified columns : 

22 elements triggered including 14 synchronous · estimated synchronous time 8545 ms (5 without statistics)

### Wave 1 – account / Retrieve
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Account.MaskIban: Retrieve of account | Filtering does not apply to this message |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |

### Wave 2 – account / Update (? Contoso.Plugins.Account.MaskIban: Retrieve of account) – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Business rule | Credit limit required | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account · may add creditonhold to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account |
| Conditional | Real-time workflow | Recalculate segment | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account · may add customertypecode to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account · may add creditlimit to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | No filtering: every column · the Update only happens under a condition |
| Conditional | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account |
| Conditional | Webhook | ERP webhook: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account |
| Conditional | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Columns creditlimit written by Contoso.Plugins.Account.CalculateCreditLimit: Update of account |
| Conditional | Background workflow | Notify the account manager | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account |
| Conditional | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | May be triggered by the unknown writes of Contoso.Plugins.Account.MaskIban: Retrieve of account |
| Conditional | Cloud flow | Key account alert | Depends on the filter revenue gt 1000000 |
| Conditional | Cloud flow | Teams synchronization | No filtering: every column · the Update only happens under a condition |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |
| Not triggered | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Assign step: runs only when ownerid is in the Target |

### Wave 3 – account / Update (if description, revenue) – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Real-time workflow | Recalculate segment | Columns revenue written by Contoso.Plugins.Account.RollupToParent: Update of account · may add customertypecode to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | Columns revenue written by Contoso.Plugins.Account.RollupToParent: Update of account · may add creditlimit to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | No filtering: every column · the Update only happens under a condition |
| Conditional | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | Columns revenue written by Contoso.Plugins.Account.RollupToParent: Update of account |
| Conditional | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Columns creditlimit, revenue written by Contoso.Plugins.Account.CalculateCreditLimit: Update of account |
| Conditional | Cloud flow | Key account alert | Depends on the filter revenue gt 1000000 |
| Conditional | Cloud flow | Teams synchronization | No filtering: every column · the Update only happens under a condition |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |
| Not triggered | Business rule | Credit limit required | Conditions on other columns |
| Not triggered | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Assign step: runs only when ownerid is in the Target |
| Not triggered | Webhook | ERP webhook: Update of account | No filtered column modified |
| Not triggered | Background workflow | Notify the account manager | Not in the trigger list |
| Not triggered | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Message or columns not concerned |

### Wave 3 – task / Create – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Plugin | Contoso.Plugins.Task.AssignToQueue: Create of task | Filtering does not apply to this message · this wave only happens under a condition |

### Wave 3 – contact / Update (if description) – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Columns description written by Teams synchronization |
| Not triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Assign step: runs only when ownerid is in the Target |

> Loop: account / Update is triggered again with the same columns (revenue, description).
> Loop: task / Create is triggered again with the same columns ().
> Loop: contact / Update is triggered again with the same columns (description).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Account.MaskIban: Retrieve of account, Contoso.Plugins.Account.SyncToErp: Update of account
> External systems called by webhook / service endpoint may write back to Dataverse (new operation, outside this chain); declare their writes in the annotations file: ERP webhook: Update of account


# Pipeline – account / Assign
Environment: contoso-demo · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## Server-side declarative logic (entity-scope business rules)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Business rule | Credit limit required | creditlimit, customertypecode | Calling user |  | creditonhold | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | – | Calling user |  | unknown (plugin code) | Active |
| 1 | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | – (via Update: ownerid) | Calling user |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Background workflow | Notify the account manager | ownerid | Paul Durand |  |  | Active |
| 1 | Cloud flow | Teams synchronization | – (via Update: ownerid) | Flow owner |  | contact: description | Active |

## Informational (calculated columns, rollups, duplicate detection, SLA, routing)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
|  | Calculated column | Margin (new_margin) | – |  |  | new_margin | Active |

## Client side (form JavaScript, form-scope business rules)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
|  | Form script | Contoso.Account.onRevenueChange | revenue | Calling user |  |  | Active |

## Alerts
- **A05** (High) Contoso.Plugins.Account.SyncToErp: Update of account: 10 % failures (1500 / 15000). → _Check the Plugin Trace Log._
- **A09** (High) Notify the account manager runs as Paul Durand, a disabled or deleted user. → _Replace with an active application user._

## Simulation
Modified columns : 

51 elements triggered including 31 synchronous · estimated synchronous time 17985 ms (9 without statistics)

### Wave 1 – account / Assign (ownerid)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Filtering does not apply to this message |
| Triggered | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | No filtering: every column |
| Triggered | Background workflow | Notify the account manager | Modified columns: ownerid |
| Triggered | Cloud flow | Teams synchronization | No filtering: every column |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |
| Not triggered | Business rule | Credit limit required | Conditions on other columns |

### Wave 2 – account / Update (? Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account) – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Business rule | Credit limit required | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account · may add creditonhold to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Real-time workflow | Recalculate segment | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account · may add customertypecode to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account · may add creditlimit to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | No filtering: every column · the Update only happens under a condition |
| Conditional | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Webhook | ERP webhook: Update of account | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | Columns creditlimit written by Contoso.Plugins.Account.CalculateCreditLimit: Update of account |
| Conditional | Background workflow | Notify the account manager | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | May be triggered by the unknown writes of Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account |
| Conditional | Cloud flow | Key account alert | Depends on the filter revenue gt 1000000 |
| Conditional | Cloud flow | Teams synchronization | No filtering: every column · the Update only happens under a condition |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |
| Not triggered | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Assign step: runs only when ownerid is in the Target |

### Wave 2 – contact / Update (description)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Modified columns: description |
| Not triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Assign step: runs only when ownerid is in the Target |

### Wave 2 – contact / Assign (ownerid) – cascade contact_customer_accounts
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Filtering does not apply to this message |

### Wave 3 – account / Update (revenue; if description)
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

### Wave 3 – task / Create – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Plugin | Contoso.Plugins.Task.AssignToQueue: Create of task | Filtering does not apply to this message · this wave only happens under a condition |

### Wave 3 – contact / Update (if description) – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Columns description written by Teams synchronization |
| Not triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Assign step: runs only when ownerid is in the Target |

### Wave 4 – account / Update (revenue; if description; ? Contoso.Plugins.Account.SyncToErp: Update of account)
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

### Wave 5 – account / Update (revenue; if description; ? Contoso.Plugins.Account.SyncToErp: Update of account)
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

> Loop: task / Create is triggered again with the same columns ().
> Loop: contact / Update is triggered again with the same columns (description).
> Loop: task / Create is triggered again with the same columns ().
> Loop: contact / Update is triggered again with the same columns (description).
> Loop: account / Update is triggered again with the same columns (revenue, description).
> Loop: task / Create is triggered again with the same columns ().
> Loop: contact / Update is triggered again with the same columns (description).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Account.ShareWithTeam: Assign of account, Contoso.Plugins.Account.SyncToErp: Update of account
> External systems called by webhook / service endpoint may write back to Dataverse (new operation, outside this chain); declare their writes in the annotations file: ERP webhook: Update of account


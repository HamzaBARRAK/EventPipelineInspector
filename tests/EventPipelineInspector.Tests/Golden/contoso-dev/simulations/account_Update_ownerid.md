# Pipeline – account / Update
Environment: contoso-demo · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## Server-side declarative logic (entity-scope business rules)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Business rule | Credit limit required | creditlimit, customertypecode | Calling user |  | creditonhold | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account ⚠ | vatnumber | Calling user |  |  | Active |
| 1 | Real-time workflow | Recalculate segment ⚠ | revenue | Owner |  | customertypecode | Active |
| 2 | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | revenue, numberofemployees | Calling user | PreImage(pre: revenue, creditlimit) | creditlimit | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | all columns (via Assign: ownerid) | Calling user |  | unknown (plugin code) | Active |
| 1 | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | all columns | Calling user |  | unknown (plugin code) | Active |
| 5 | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | revenue | Calling user |  | revenue | Active |
| 10 | Webhook | ERP webhook: Update of account | name, accountnumber | Calling user |  |  | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | creditlimit, revenue | Calling user | PostImage(post: *) | +task | Active |
| 1 | Background workflow | Notify the account manager | ownerid | Paul Durand |  |  | Active |
| 1 | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | telephone1 | Flow owner |  |  | Active |
| 1 | Cloud flow | Key account alert | revenue [revenue gt 1000000] | Flow owner |  | description | Active |
| 1 | Cloud flow | Teams synchronization | all columns | Flow owner |  | contact: description | Active |

## Informational (calculated columns, rollups, duplicate detection, SLA, routing)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
|  | Calculated column | Margin (new_margin) | – |  |  | new_margin | Active |

## Client side (form JavaScript, form-scope business rules)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
|  | Form script | Contoso.Account.onRevenueChange | revenue | Calling user |  |  | Active |

## Alerts
- **A01** (Critical) Contoso.Plugins.Account.RollupToParent: Update of account writes revenue, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A02** (High) Contoso.Plugins.Account.SyncToErp: Update of account (PostOperation) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._
- **A04** (High) Contoso.Plugins.Account.CalculateCreditLimit: Update of account: average 3400 ms (threshold 2000 ms). → _Move to asynchronous or lighten the logic; the sandbox stops after 2 minutes._
- **A05** (High) Contoso.Plugins.Account.SyncToErp: Update of account: 10 % failures (1500 / 15000). → _Check the Plugin Trace Log._
- **A08** (High) ERP webhook: Update of account: synchronous call to Webhook https://erp.contoso.com/hooks/account inside the transaction. → _Move to asynchronous to take the call out of the transaction._
- **A09** (High) Notify the account manager runs as Paul Durand, a disabled or deleted user. → _Replace with an active application user._
- **A03** (Medium) Same rank in PreOperation (rank 1): Contoso.Plugins.Account.ValidateVat: Update of account, Recalculate segment. → _Set distinct ranks for a deterministic order._
- **A06** (Medium) Contoso.Plugins.Account.AuditTrail: Update of account: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._
- **A07** (Medium) Contoso.Plugins.Account.AuditTrail: Update of account: PostImage "post" contains every column. → _List only the useful columns._
- **A10** (Medium) Teams synchronization: organization-wide flow on Update without filtering columns nor filter expression. → _Add trigger columns or a filter condition._
- **A14** (Info) Notify the account manager: classic background workflow. → _Consider a migration to Power Automate or an asynchronous plugin._

## Simulation
Modified columns : ownerid

51 elements triggered including 31 synchronous · estimated synchronous time 17985 ms (9 without statistics)

### Wave 1 – account / Update (ownerid)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Account.ShareWithTeam: Assign of account | Modified columns: ownerid |
| Triggered | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | No filtering: every column |
| Triggered | Background workflow | Notify the account manager | Modified columns: ownerid |
| Triggered | Cloud flow | Teams synchronization | No filtering: every column |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |
| Not triggered | Business rule | Credit limit required | Conditions on other columns |
| Not triggered | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | No filtered column modified |
| Not triggered | Real-time workflow | Recalculate segment | Not in the trigger list |
| Not triggered | Plugin | Contoso.Plugins.Account.CalculateCreditLimit: Update of account | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Account.RollupToParent: Update of account | No filtered column modified |
| Not triggered | Webhook | ERP webhook: Update of account | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Account.AuditTrail: Update of account | No filtered column modified |
| Not triggered | Cloud flow | Dataverse subscription 7f3c… (created by Julie Martin) | Message or columns not concerned |
| Not triggered | Cloud flow | Key account alert | Message or columns not concerned |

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


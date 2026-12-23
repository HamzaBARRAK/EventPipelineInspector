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
| 20 | Plugin | Contoso.Plugins.Account.LegacyScoring: Update of account | industrycode | Calling user |  | unknown (plugin code) | Disabled |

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
- **A15** (Info) Contoso.Plugins.Account.LegacyScoring: Update of account is disabled but still in: Contoso Core. → _Clean up or document the reason._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update account
    Note over P: Server-side declarative logic (entity-scope business rules)
    P->>P: 0 Business rule – Credit limit required
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Account.ValidateVat: Update of account
    P->>P: 1 Real-time workflow – Recalculate segment
    P->>P: 2 Plugin – Contoso.Plugins.Account.CalculateCreditLimit: Update of account
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Account.ShareWithTeam: Assign of account
    P->>P: 1 Plugin – Contoso.Plugins.Account.SyncToErp: Update of account
    P->>P: 5 Plugin – Contoso.Plugins.Account.RollupToParent: Update of account
    P->>P: 10 Webhook – ERP webhook: Update of account
    end
    P-->>C: Commit
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 1 Plugin – Contoso.Plugins.Account.AuditTrail: Update of account
    P->>A: 1 Background workflow – Notify the account manager
    P->>A: 1 Cloud flow – Dataverse subscription 7f3c… (created by Julie Martin)
    P->>A: 1 Cloud flow – Key account alert
    P->>A: 1 Cloud flow – Teams synchronization
```

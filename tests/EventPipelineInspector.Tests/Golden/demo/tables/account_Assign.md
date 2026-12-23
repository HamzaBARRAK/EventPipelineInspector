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

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Assign account
    Note over P: Server-side declarative logic (entity-scope business rules)
    P->>P: 0 Business rule – Credit limit required
    Note over P: PostOperation (40) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Account.ShareWithTeam: Assign of account
    P->>P: 1 Plugin – Contoso.Plugins.Account.SyncToErp: Update of account
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 1 Background workflow – Notify the account manager
    P->>A: 1 Cloud flow – Teams synchronization
```

# Pipeline – account / Retrieve
Environment: contoso-prod · Generated on <date> by Event Pipeline Inspector 0.0.0.0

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

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Retrieve account
    Note over P: PostOperation (40) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Account.MaskIban: Retrieve of account
```

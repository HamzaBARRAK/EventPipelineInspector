# Pipeline – new_table2 / Delete
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step2_2 | ownerid |  |  | new_table3: name | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step2_4 | – |  |  | name; new_table3: name | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic2 | – |  |  | unknown (plugin code) | Active |
| 1 | Real-time workflow | Contoso.Plugins.Step2_3 | – |  |  | description, revenue | Active |
| 2 | Plugin | Contoso.Plugins.Step2_0 | description |  |  | name, statuscode, ownerid | Active |

## Alerts
- **A11** (High) Column name is written by: Contoso.Plugins.Step2_4, Contoso.Plugins.Step2_0. → _Group the logic or set the order explicitly._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Delete new_table2
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Step2_2
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Contoso.Plugins.Step2_4
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic2
    P->>P: 1 Real-time workflow – Contoso.Plugins.Step2_3
    P->>P: 2 Plugin – Contoso.Plugins.Step2_0
    end
    P-->>C: Commit
```

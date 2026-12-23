# Pipeline – new_table5 / Delete
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step5_1 | name, statuscode, ownerid |  |  | name, description | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic2 | – |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Real-time workflow | Contoso.Plugins.Step5_3 | – |  |  | revenue | Active |

## Alerts
No alert.

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Delete new_table5
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 2 Plugin – Contoso.Plugins.Step5_1
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic2
    end
    P-->>C: Commit
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 1 Real-time workflow – Contoso.Plugins.Step5_3
```

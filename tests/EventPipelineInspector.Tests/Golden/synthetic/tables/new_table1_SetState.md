# Pipeline – new_table1 / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step1_0 | statuscode, description, revenue, telephone1 (via Update: statecode, statuscode) |  |  | name, statuscode, telephone1 | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | – (via Update: statecode, statuscode) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | – |  |  | unknown (plugin code) | Active |
| 0 | Real-time workflow | Contoso.Plugins.Step1_3 | – |  |  | statuscode, description | Disabled |

## Alerts
No alert.

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: SetState new_table1
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 2 Plugin – Contoso.Plugins.Step1_0
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic4
    end
    P-->>C: Commit
```

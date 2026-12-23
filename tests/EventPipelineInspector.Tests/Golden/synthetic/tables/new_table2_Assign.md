# Pipeline – new_table2 / Assign
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step2_1 | ownerid, description |  |  | ownerid, revenue; new_table3: name | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | – (via Update: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | – |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Step2_7 | name, ownerid |  |  | unknown (plugin code) | Active |

## Alerts
- **A06** (Medium) Microsoft.Dynamics.Step2_7: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Assign new_table2
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 0 Plugin – Contoso.Plugins.Step2_1
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    end
    P-->>C: Commit
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 0 Plugin – Microsoft.Dynamics.Step2_7
```

# Pipeline – new_table5 / Assign
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step5_4 | statuscode, ownerid, description |  |  | name, statuscode, revenue, telephone1 | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Microsoft.Dynamics.Step5_6 | name, telephone1 |  |  | unknown (plugin code) | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | – (via Update: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | – |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step5_0 | – (via Update: ownerid) |  |  | statuscode, description, revenue, telephone1 | Active |

## Alerts
No alert.

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Assign new_table5
    Note over P: PreValidation (10) – outside the transaction for a top-level call
    P->>P: 2 Plugin – Contoso.Plugins.Step5_4
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 1 Plugin – Microsoft.Dynamics.Step5_6
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    end
    P-->>C: Commit
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 1 Plugin – Contoso.Plugins.Step5_0
```

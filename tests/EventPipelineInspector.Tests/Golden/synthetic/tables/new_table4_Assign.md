# Pipeline – new_table4 / Assign
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | – (via Update: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | – |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step4_1 | description, revenue, telephone1 |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Contoso.Plugins.Step4_5 | statuscode, ownerid, description (via Update: ownerid) |  |  | statuscode, telephone1 | Active |
| 2 | Real-time workflow | Contoso.Plugins.Step4_3 | – |  |  | description, telephone1; new_table5: name | Active |

## Alerts
- **A06** (Medium) Contoso.Plugins.Step4_1: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Assign new_table4
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 0 Plugin – Contoso.Plugins.Step4_1
    P->>A: 0 Plugin – Contoso.Plugins.Step4_5
    P->>A: 2 Real-time workflow – Contoso.Plugins.Step4_3
```

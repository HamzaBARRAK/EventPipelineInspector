# Pipeline – new_table5 / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step5_4 | statuscode, ownerid, description (via Assign: ownerid) |  |  | name, statuscode, revenue, telephone1 | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step5_2 | name, description |  |  | ownerid, telephone1 | Active |
| 1 | Plugin | Microsoft.Dynamics.Step5_6 | name, telephone1 (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 2 | Plugin | Contoso.Plugins.Step5_5 | ownerid, description, revenue (via SetState: statecode, statuscode) |  |  | ownerid | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | all columns |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | all columns (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | all columns (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step5_0 | all columns |  |  | statuscode, description, revenue, telephone1 | Active |
| 2 | Plugin | Microsoft.Dynamics.Step5_7 | ownerid (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |

## Alerts
- **A01** (Critical) Contoso.Plugins.Step5_0 writes statuscode, description, revenue, telephone1, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A02** (High) Microsoft.Dynamics.Generic1 (0) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._
- **A02** (High) Contoso.Plugins.Step5_0 (PreOperation) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_0. → _Group the logic or set the order explicitly._
- **A06** (Medium) Contoso.Plugins.Step5_0: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update new_table5
    Note over P: PreValidation (10) – outside the transaction for a top-level call
    P->>P: 2 Plugin – Contoso.Plugins.Step5_4
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 0 Plugin – Contoso.Plugins.Step5_2
    P->>P: 1 Plugin – Microsoft.Dynamics.Step5_6
    P->>P: 2 Plugin – Contoso.Plugins.Step5_5
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic4
    end
    P-->>C: Commit
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 1 Plugin – Contoso.Plugins.Step5_0
    P->>A: 2 Plugin – Microsoft.Dynamics.Step5_7
```

# Pipeline – new_table4 / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step4_4 | statuscode |  |  | description, revenue; new_table5: name | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | all columns |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | all columns (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | all columns (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step4_1 | description, revenue, telephone1 (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Contoso.Plugins.Step4_5 | statuscode, ownerid, description |  |  | statuscode, telephone1 | Active |
| 2 | Real-time workflow | Contoso.Plugins.Step4_3 | all columns |  |  | description, telephone1; new_table5: name | Active |

## Alerts
- **A01** (Critical) Contoso.Plugins.Step4_5 writes statuscode, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A01** (Critical) Contoso.Plugins.Step4_3 writes description, telephone1, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A01** (Critical) Contoso.Plugins.Step4_5 and Contoso.Plugins.Step4_3 re-trigger each other (statuscode, telephone1, description). → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A02** (High) Microsoft.Dynamics.Generic1 (0) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._
- **A11** (High) Column description is written by: Contoso.Plugins.Step4_4, Contoso.Plugins.Step4_3. → _Group the logic or set the order explicitly._
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step4_5, Contoso.Plugins.Step4_3. → _Group the logic or set the order explicitly._
- **A06** (Medium) Contoso.Plugins.Step4_5: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update new_table4
    Note over P: PreValidation (10) – outside the transaction for a top-level call
    P->>P: 2 Plugin – Contoso.Plugins.Step4_4
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic4
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 0 Plugin – Contoso.Plugins.Step4_1
    P->>A: 0 Plugin – Contoso.Plugins.Step4_5
    P->>A: 2 Real-time workflow – Contoso.Plugins.Step4_3
```

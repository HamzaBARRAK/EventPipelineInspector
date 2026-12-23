# Pipeline – new_table1 / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step1_1 | revenue, telephone1 |  |  | name, ownerid, revenue; new_table2: name | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step1_0 | statuscode, description, revenue, telephone1 |  |  | name, statuscode, telephone1 | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step1_2 | name, ownerid |  |  | name; new_table2: name | Disabled |
| 0 | Plugin | Microsoft.Dynamics.Generic1 | all columns |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | all columns (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | all columns (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |
| 0 | Real-time workflow | Contoso.Plugins.Step1_3 | all columns |  |  | statuscode, description | Disabled |

## Alerts
- **A02** (High) Microsoft.Dynamics.Generic1 (0) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._
- **A11** (High) Column name is written by: Contoso.Plugins.Step1_1, Contoso.Plugins.Step1_0. → _Group the logic or set the order explicitly._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update new_table1
    Note over P: PreValidation (10) – outside the transaction for a top-level call
    P->>P: 2 Plugin – Contoso.Plugins.Step1_1
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 2 Plugin – Contoso.Plugins.Step1_0
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic4
    end
    P-->>C: Commit
```

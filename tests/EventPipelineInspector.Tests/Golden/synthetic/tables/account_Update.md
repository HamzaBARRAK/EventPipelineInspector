# Pipeline – account / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step0_4 | description (via SetState: statecode, statuscode) |  |  | telephone1 | Active |
| 1 | Plugin | Contoso.Plugins.Step0_5 | ownerid, description, revenue |  |  | statuscode, description, revenue, telephone1 | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Microsoft.Dynamics.Step0_6 | revenue, telephone1 (via Assign: ownerid) |  |  | unknown (plugin code) | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | all columns |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | all columns (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | all columns (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |
| 0 | Real-time workflow | Contoso.Plugins.Step0_3 | all columns |  |  | ownerid, description, telephone1; new_table1: name | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step0_1 | description, revenue (via SetState: statecode, statuscode) |  |  | name, telephone1 | Active |

## Alerts
- **A01** (Critical) Contoso.Plugins.Step0_3 writes ownerid, description, telephone1, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A02** (High) Microsoft.Dynamics.Generic1 (0) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._
- **A11** (High) Column description is written by: Contoso.Plugins.Step0_5, Contoso.Plugins.Step0_3. → _Group the logic or set the order explicitly._
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step0_5, Contoso.Plugins.Step0_3. → _Group the logic or set the order explicitly._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update account
    Note over P: PreValidation (10) – outside the transaction for a top-level call
    P->>P: 1 Plugin – Contoso.Plugins.Step0_4
    P->>P: 1 Plugin – Contoso.Plugins.Step0_5
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 2 Plugin – Microsoft.Dynamics.Step0_6
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic4
    P->>P: 0 Real-time workflow – Contoso.Plugins.Step0_3
    end
    P-->>C: Commit
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 2 Plugin – Contoso.Plugins.Step0_1
```

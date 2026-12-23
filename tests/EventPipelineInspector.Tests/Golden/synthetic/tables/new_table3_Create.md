# Pipeline – new_table3 / Create
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step3_1 ⚠ | revenue, telephone1 |  |  | ownerid | Active |
| 2 | Plugin | Microsoft.Dynamics.Step3_6 ⚠ | description |  |  | unknown (plugin code) | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step3_4 ⚠ | – |  |  | telephone1 | Active |
| 1 | Real-time workflow | Contoso.Plugins.Step3_3 ⚠ | – |  |  | description, telephone1 | Active |
| 2 | Plugin | Contoso.Plugins.Step3_0 | name, description, revenue, telephone1 |  |  | revenue, telephone1 | Disabled |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic0 ⚠ | – |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic5 ⚠ | – |  |  | unknown (plugin code) | Active |

## Alerts
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step3_4, Contoso.Plugins.Step3_3. → _Group the logic or set the order explicitly._
- **A03** (Medium) Same rank in PreValidation (rank 2): Contoso.Plugins.Step3_1, Microsoft.Dynamics.Step3_6. → _Set distinct ranks for a deterministic order._
- **A03** (Medium) Same rank in PreOperation (rank 1): Contoso.Plugins.Step3_4, Contoso.Plugins.Step3_3. → _Set distinct ranks for a deterministic order._
- **A03** (Medium) Same rank in PostOperation (rank 0): Microsoft.Dynamics.Generic0, Microsoft.Dynamics.Generic5. → _Set distinct ranks for a deterministic order._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Create new_table3
    Note over P: PreValidation (10) – outside the transaction for a top-level call
    P->>P: 2 Plugin – Contoso.Plugins.Step3_1
    P->>P: 2 Plugin – Microsoft.Dynamics.Step3_6
    rect rgba(100, 150, 255, 0.1)
    Note over P: Transaction
    Note over P: PreOperation (20) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Step3_4
    P->>P: 1 Real-time workflow – Contoso.Plugins.Step3_3
    Note over P: Platform operation
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic0
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic5
    end
    P-->>C: Commit
```

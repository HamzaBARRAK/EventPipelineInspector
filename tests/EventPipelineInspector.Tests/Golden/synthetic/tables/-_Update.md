# Pipeline – * / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | all columns |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | all columns (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | all columns (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |

## Alerts
- **A02** (High) Microsoft.Dynamics.Generic1 (0) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update *
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic3
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic4
```

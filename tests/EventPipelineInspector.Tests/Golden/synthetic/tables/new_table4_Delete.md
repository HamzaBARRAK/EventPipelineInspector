# Pipeline – new_table4 / Delete
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic2 | – |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Step4_7 | description |  |  | unknown (plugin code) | Active |

## Alerts
No alert.

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Delete new_table4
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic2
    P->>P: 0 Plugin – Microsoft.Dynamics.Step4_7
```

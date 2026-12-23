# Pipeline – account / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step0_4 | description |  |  | telephone1 | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | – (via Update: statecode, statuscode) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | – |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step0_1 | description, revenue |  |  | name, telephone1 | Active |

## Alerts
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step0_4, Contoso.Plugins.Step0_1. → _Group the logic or set the order explicitly._
- **A06** (Medium) Contoso.Plugins.Step0_1: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: SetState account
    Note over P: PreValidation (10) – outside the transaction for a top-level call
    P->>P: 1 Plugin – Contoso.Plugins.Step0_4
    Note over P: PostOperation (40) – in the transaction
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic1
    P->>P: 0 Plugin – Microsoft.Dynamics.Generic4
    Note over P: Asynchronous – runs after the commit, order not guaranteed
    P->>A: 2 Plugin – Contoso.Plugins.Step0_1
```

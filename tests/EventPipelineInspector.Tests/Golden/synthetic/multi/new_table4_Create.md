# Pipeline – new_table4 / Create
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step4_0 | name, statuscode, telephone1 |  |  | revenue; new_table5: name | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic0 ⚠ | – |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic5 ⚠ | – |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Step4_6 | statuscode, ownerid, revenue |  |  | unknown (plugin code) | Active |
| 1 | Plugin | Contoso.Plugins.Step4_2 | revenue |  |  | unknown (plugin code) | Active |

## Alerts
- **A03** (Medium) Same rank in PostOperation (rank 0): Microsoft.Dynamics.Generic0, Microsoft.Dynamics.Generic5. → _Set distinct ranks for a deterministic order._
- **A06** (Medium) Microsoft.Dynamics.Step4_6: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._
- **A06** (Medium) Contoso.Plugins.Step4_2: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._


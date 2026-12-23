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

## Alerts
- **A11** (High) Column name is written by: Contoso.Plugins.Step1_1, Contoso.Plugins.Step1_0. → _Group the logic or set the order explicitly._

## Simulation
Modified columns : description, name, ownerid

1 elements triggered including 1 synchronous · estimated synchronous time 0 ms (1 without statistics)

### Wave 1 – new_table1 / Update (description, name, ownerid)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step1_0 | Modified columns: description · adds statuscode, telephone1 to the Target |
| Not triggered | Plugin | Contoso.Plugins.Step1_1 | No filtered column modified |

> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step1_0


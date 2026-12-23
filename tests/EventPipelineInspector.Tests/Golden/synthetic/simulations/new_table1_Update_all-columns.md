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
Modified columns : name (the caller sends every column)

2 elements triggered including 2 synchronous · estimated synchronous time 0 ms (2 without statistics)

### Wave 1 – new_table1 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step1_1 | Filtered column present in the Target (the caller sends every column) · adds ownerid, revenue to the Target |
| Triggered | Plugin | Contoso.Plugins.Step1_0 | Modified columns: revenue · adds statuscode, telephone1 to the Target |

### Wave 2 – new_table2 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Not triggered | Plugin | Contoso.Plugins.Step2_5 | SetState step: runs only when statecode, statuscode is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step2_1 | Assign step: runs only when ownerid is in the Target |

> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step1_1, Contoso.Plugins.Step1_0


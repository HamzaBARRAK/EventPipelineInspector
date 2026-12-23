# Pipeline – new_table2 / Delete
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step2_2 | ownerid |  |  | new_table3: name | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step2_4 | – |  |  | name; new_table3: name | Active |
| 1 | Real-time workflow | Contoso.Plugins.Step2_3 | – |  |  | description, revenue | Active |
| 2 | Plugin | Contoso.Plugins.Step2_0 | description |  |  | name, statuscode, ownerid | Active |

## Alerts
- **A11** (High) Column name is written by: Contoso.Plugins.Step2_4, Contoso.Plugins.Step2_0. → _Group the logic or set the order explicitly._

## Simulation
Modified columns : 

6 elements triggered including 6 synchronous · estimated synchronous time 0 ms (5 without statistics)

### Wave 1 – new_table2 / Delete
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step2_2 | Filtering does not apply to this message |
| Triggered | Plugin | Contoso.Plugins.Step2_4 | Filtering does not apply to this message |
| Triggered | Real-time workflow | Contoso.Plugins.Step2_3 | Workflow triggered by this message |
| Triggered | Plugin | Contoso.Plugins.Step2_0 | Filtering does not apply to this message |

### Wave 2 – new_table3 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Not triggered | Plugin | Contoso.Plugins.Step3_2 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 2 – new_table2 / Update (description, name, ownerid, revenue, statuscode)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step2_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step2_1 | Modified columns: ownerid |

> Loop: new_table3 / Update is triggered again with the same columns (name).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step2_2, Contoso.Plugins.Step2_4, Contoso.Plugins.Step2_0, Contoso.Plugins.Step2_5, Contoso.Plugins.Step2_1


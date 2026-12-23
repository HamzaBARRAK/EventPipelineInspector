# Pipeline – new_table5 / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step5_4 | statuscode, ownerid, description (via Assign: ownerid) |  |  | name, statuscode, revenue, telephone1 | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step5_2 | name, description |  |  | ownerid, telephone1 | Active |
| 2 | Plugin | Contoso.Plugins.Step5_5 | ownerid, description, revenue (via SetState: statecode, statuscode) |  |  | ownerid | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step5_0 | all columns |  |  | statuscode, description, revenue, telephone1 | Active |

## Alerts
- **A01** (Critical) Contoso.Plugins.Step5_0 writes statuscode, description, revenue, telephone1, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A02** (High) Contoso.Plugins.Step5_0 (PreOperation) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_0. → _Group the logic or set the order explicitly._
- **A06** (Medium) Contoso.Plugins.Step5_0: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

## Simulation
Modified columns : description, name

5 elements triggered including 3 synchronous · estimated synchronous time 0 ms (3 without statistics)

### Wave 1 – new_table5 / Update (description, name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name, description · adds ownerid, telephone1 to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step5_5 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 2 – new_table5 / Update (description, revenue, statuscode, telephone1; ? Contoso.Plugins.Step5_0)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: description · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |

> Loop: new_table5 / Update is triggered again with the same columns (statuscode, description, revenue, telephone1).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_0, Contoso.Plugins.Step5_5


# Pipeline – new_table4 / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step4_4 | statuscode |  |  | description, revenue; new_table5: name | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step4_1 | description, revenue, telephone1 (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Contoso.Plugins.Step4_5 | statuscode, ownerid, description |  |  | statuscode, telephone1 | Active |
| 2 | Real-time workflow | Contoso.Plugins.Step4_3 | all columns |  |  | description, telephone1; new_table5: name | Active |

## Alerts
- **A01** (Critical) Contoso.Plugins.Step4_5 writes statuscode, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A01** (Critical) Contoso.Plugins.Step4_3 writes description, telephone1, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A01** (Critical) Contoso.Plugins.Step4_5 and Contoso.Plugins.Step4_3 re-trigger each other (statuscode, telephone1, description). → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A11** (High) Column description is written by: Contoso.Plugins.Step4_4, Contoso.Plugins.Step4_3. → _Group the logic or set the order explicitly._
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step4_5, Contoso.Plugins.Step4_3. → _Group the logic or set the order explicitly._
- **A06** (Medium) Contoso.Plugins.Step4_5: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

## Simulation
Modified columns : description, ownerid, statuscode

12 elements triggered including 5 synchronous · estimated synchronous time 0 ms (5 without statistics)

### Wave 1 – new_table4 / Update (description, ownerid, statuscode)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_4 | Modified columns: statuscode · adds revenue to the Target |
| Triggered | Plugin | Contoso.Plugins.Step4_1 | Modified columns: ownerid |
| Triggered | Plugin | Contoso.Plugins.Step4_5 | Modified columns: statuscode, ownerid, description |
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |

### Wave 2 – new_table5 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name · adds ownerid, telephone1 to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step5_5 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 2 – new_table4 / Update (description, statuscode, telephone1)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_4 | Modified columns: statuscode · adds revenue to the Target |
| Triggered | Plugin | Contoso.Plugins.Step4_5 | Modified columns: statuscode, description |
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |

### Wave 3 – new_table5 / Update (description, name, revenue, statuscode, telephone1)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name, description · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |

> Loop: new_table4 / Update is triggered again with the same columns (statuscode, telephone1, description).
> The chain exceeds 3 waves (Dataverse depth limit): potential loop.
> Columns written by plugins are unknown unless declared in the annotations file or detected in the assembly. Contoso.Plugins.Step4_4, Contoso.Plugins.Step4_1, Contoso.Plugins.Step4_5, Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_0


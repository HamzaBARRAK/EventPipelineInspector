# Pipeline – account / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step0_4 | description (via SetState: statecode, statuscode) |  |  | telephone1 | Active |
| 1 | Plugin | Contoso.Plugins.Step0_5 | ownerid, description, revenue |  |  | statuscode, description, revenue, telephone1 | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Real-time workflow | Contoso.Plugins.Step0_3 | all columns |  |  | ownerid, description, telephone1; new_table1: name | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step0_1 | description, revenue (via SetState: statecode, statuscode) |  |  | name, telephone1 | Active |

## Alerts
- **A01** (Critical) Contoso.Plugins.Step0_3 writes ownerid, description, telephone1, which is part of its own trigger. → _Add filtering attributes, test context.Depth, compare with the PreImage before writing._
- **A11** (High) Column description is written by: Contoso.Plugins.Step0_5, Contoso.Plugins.Step0_3. → _Group the logic or set the order explicitly._
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step0_5, Contoso.Plugins.Step0_3. → _Group the logic or set the order explicitly._

## Simulation
Modified columns : name (the caller sends every column)

7 elements triggered including 5 synchronous · estimated synchronous time 0 ms (3 without statistics)

### Wave 1 – account / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step0_4 | Filtering does not apply to this message · adds telephone1 to the Target |
| Triggered | Plugin | Contoso.Plugins.Step0_5 | Filtered column present in the Target (the caller sends every column) · adds statuscode, description, revenue to the Target |
| Triggered | Real-time workflow | Contoso.Plugins.Step0_3 | No filtering: every column |
| Triggered | Plugin | Contoso.Plugins.Step0_1 | Modified columns: statuscode |

### Wave 2 – account / Update (description, name, ownerid, telephone1; ? Contoso.Plugins.Step0_1)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step0_5 | Modified columns: ownerid, description · adds statuscode, revenue to the Target |
| Triggered | Real-time workflow | Contoso.Plugins.Step0_3 | No filtering: every column |
| Triggered | Plugin | Contoso.Plugins.Step0_1 | Modified columns: statuscode |
| Not triggered | Plugin | Contoso.Plugins.Step0_4 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 2 – new_table1 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Not triggered | Plugin | Contoso.Plugins.Step1_1 | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Step1_0 | No filtered column modified |

> Loop: account / Update is triggered again with the same columns (ownerid, description, telephone1, name).
> Loop: new_table1 / Update is triggered again with the same columns (name).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step0_4, Contoso.Plugins.Step0_5, Contoso.Plugins.Step0_1


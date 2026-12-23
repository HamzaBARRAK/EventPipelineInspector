# Pipeline – account / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step0_4 | description |  |  | telephone1 | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step0_1 | description, revenue |  |  | name, telephone1 | Active |

## Alerts
- **A11** (High) Column telephone1 is written by: Contoso.Plugins.Step0_4, Contoso.Plugins.Step0_1. → _Group the logic or set the order explicitly._
- **A06** (Medium) Contoso.Plugins.Step0_1: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

## Simulation
Modified columns : 

11 elements triggered including 7 synchronous · estimated synchronous time 0 ms (4 without statistics)

### Wave 1 – account / SetState (statecode, statuscode)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step0_4 | Filtering does not apply to this message · adds telephone1 to the Target |
| Triggered | Plugin | Contoso.Plugins.Step0_1 | Filtering does not apply to this message |

### Wave 2 – account / Update (name, telephone1; ? Contoso.Plugins.Step0_1)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Real-time workflow | Contoso.Plugins.Step0_3 | No filtering: every column |
| Conditional | Plugin | Contoso.Plugins.Step0_5 | May be triggered by the unknown writes of Contoso.Plugins.Step0_1 · may add statuscode, description, revenue to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Step0_1 | Modified columns: statuscode |
| Not triggered | Plugin | Contoso.Plugins.Step0_4 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 3 – account / Update (description, ownerid, telephone1; if name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step0_5 | Modified columns: ownerid, description · adds statuscode, revenue to the Target |
| Triggered | Real-time workflow | Contoso.Plugins.Step0_3 | No filtering: every column |
| Triggered | Plugin | Contoso.Plugins.Step0_1 | Modified columns: statuscode |
| Not triggered | Plugin | Contoso.Plugins.Step0_4 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 3 – new_table1 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Not triggered | Plugin | Contoso.Plugins.Step1_1 | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Step1_0 | No filtered column modified |

### Wave 4 – account / Update (description, name, ownerid, telephone1; ? Contoso.Plugins.Step0_1)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step0_5 | Modified columns: ownerid, description · adds statuscode, revenue to the Target |
| Triggered | Real-time workflow | Contoso.Plugins.Step0_3 | No filtering: every column |
| Triggered | Plugin | Contoso.Plugins.Step0_1 | Modified columns: statuscode |
| Not triggered | Plugin | Contoso.Plugins.Step0_4 | SetState step: runs only when statecode, statuscode is in the Target |

> Loop: new_table1 / Update is triggered again with the same columns (name).
> Loop: account / Update is triggered again with the same columns (ownerid, description, telephone1, name).
> Loop: new_table1 / Update is triggered again with the same columns (name).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step0_4, Contoso.Plugins.Step0_1, Contoso.Plugins.Step0_5


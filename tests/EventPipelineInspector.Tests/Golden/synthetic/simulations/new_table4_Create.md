# Pipeline – new_table4 / Create
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step4_0 | name, statuscode, telephone1 |  |  | revenue; new_table5: name | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step4_2 | revenue |  |  | unknown (plugin code) | Active |

## Alerts
- **A06** (Medium) Contoso.Plugins.Step4_2: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

## Simulation
Modified columns : 

13 elements triggered including 6 synchronous · estimated synchronous time 0 ms (6 without statistics)

### Wave 1 – new_table4 / Create
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_0 | Filtering does not apply to this message · adds revenue to the Target |
| Triggered | Plugin | Contoso.Plugins.Step4_2 | Filtering does not apply to this message |

### Wave 2 – new_table5 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name · adds ownerid, telephone1 to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step5_5 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 2 – new_table4 / Update (? Contoso.Plugins.Step4_2) – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Plugin | Contoso.Plugins.Step4_4 | May be triggered by the unknown writes of Contoso.Plugins.Step4_2 · may add description, revenue to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Step4_5 | Columns description written by Contoso.Plugins.Step4_4 |
| Conditional | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column · the Update only happens under a condition |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |

### Wave 3 – new_table5 / Update (description, revenue, statuscode, telephone1; if name; ? Contoso.Plugins.Step5_0)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: description · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |

### Wave 3 – new_table4 / Update (if description, statuscode, telephone1) – conditional
| Result | Type | Name | Reason |
|---|---|---|---|
| Conditional | Plugin | Contoso.Plugins.Step4_4 | Columns statuscode written by Contoso.Plugins.Step4_5 · may add revenue to the Target (condition) |
| Conditional | Plugin | Contoso.Plugins.Step4_5 | Columns statuscode, description written by Contoso.Plugins.Step4_5 |
| Conditional | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column · the Update only happens under a condition |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |

> Loop: new_table5 / Update is triggered again with the same columns (statuscode, description, revenue, telephone1, name).
> Loop: new_table4 / Update is triggered again with the same columns (statuscode, telephone1, description).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step4_0, Contoso.Plugins.Step4_2, Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_0, Contoso.Plugins.Step4_4


# Pipeline – new_table4 / Assign
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step4_1 | description, revenue, telephone1 |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Contoso.Plugins.Step4_5 | statuscode, ownerid, description (via Update: ownerid) |  |  | statuscode, telephone1 | Active |
| 2 | Real-time workflow | Contoso.Plugins.Step4_3 | – |  |  | description, telephone1; new_table5: name | Active |

## Alerts
- **A06** (Medium) Contoso.Plugins.Step4_1: asynchronous step without automatic deletion of successful jobs. → _Enable automatic deletion to limit the asyncoperation table._

## Simulation
Modified columns : 

14 elements triggered including 5 synchronous · estimated synchronous time 0 ms (5 without statistics)

### Wave 1 – new_table4 / Assign (ownerid)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_1 | Filtering does not apply to this message |
| Triggered | Plugin | Contoso.Plugins.Step4_5 | Modified columns: ownerid |
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |

### Wave 2 – new_table4 / Update (description, statuscode, telephone1; ? Contoso.Plugins.Step4_1, Contoso.Plugins.Step4_5)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_4 | Modified columns: statuscode · adds revenue to the Target |
| Triggered | Plugin | Contoso.Plugins.Step4_5 | Modified columns: statuscode, description |
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |

### Wave 2 – new_table5 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name · adds ownerid, telephone1 to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step5_5 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 3 – new_table5 / Update (description, name, revenue, statuscode, telephone1; ? Contoso.Plugins.Step5_0)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name, description · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |

### Wave 3 – new_table4 / Update (description, statuscode, telephone1; ? Contoso.Plugins.Step4_5)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_4 | Modified columns: statuscode · adds revenue to the Target |
| Triggered | Plugin | Contoso.Plugins.Step4_5 | Modified columns: statuscode, description |
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |

> Loop: new_table5 / Update is triggered again with the same columns (statuscode, description, revenue, telephone1, name).
> Loop: new_table4 / Update is triggered again with the same columns (statuscode, telephone1, description).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step4_1, Contoso.Plugins.Step4_5, Contoso.Plugins.Step4_4, Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_0


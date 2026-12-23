# Pipeline – new_table5 / Delete
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step5_1 | name, statuscode, ownerid |  |  | name, description | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Real-time workflow | Contoso.Plugins.Step5_3 | – |  |  | revenue | Active |

## Alerts
No alert.

## Simulation
Modified columns : 

6 elements triggered including 3 synchronous · estimated synchronous time 0 ms (3 without statistics)

### Wave 1 – new_table5 / Delete
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_1 | Filtering does not apply to this message · adds name, description to the Target |
| Triggered | Real-time workflow | Contoso.Plugins.Step5_3 | Workflow triggered by this message |

### Wave 2 – new_table5 / Update (revenue)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step5_2 | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Step5_5 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 3 – new_table5 / Update (description, revenue, statuscode, telephone1; ? Contoso.Plugins.Step5_0)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: description · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |

> Loop: new_table5 / Update is triggered again with the same columns (statuscode, description, revenue, telephone1).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step5_1, Contoso.Plugins.Step5_0, Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_5


# Pipeline – new_table5 / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step5_5 | ownerid, description, revenue |  |  | ownerid | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step5_0 | – (via Update: statecode, statuscode) |  |  | statuscode, description, revenue, telephone1 | Active |

## Alerts
No alert.

## Simulation
Modified columns : 

5 elements triggered including 3 synchronous · estimated synchronous time 0 ms (3 without statistics)

### Wave 1 – new_table5 / SetState (statecode, statuscode)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Filtering does not apply to this message · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |

### Wave 2 – new_table5 / Update (description, revenue, statuscode, telephone1; ? Contoso.Plugins.Step5_0)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: description · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |

> Loop: new_table5 / Update is triggered again with the same columns (statuscode, description, revenue, telephone1).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step5_5, Contoso.Plugins.Step5_0, Contoso.Plugins.Step5_2


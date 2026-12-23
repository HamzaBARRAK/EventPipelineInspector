# Pipeline – new_table1 / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 2 | Plugin | Contoso.Plugins.Step1_0 | statuscode, description, revenue, telephone1 (via Update: statecode, statuscode) |  |  | name, statuscode, telephone1 | Active |

## Alerts
No alert.

## Simulation
Modified columns : 

1 elements triggered including 1 synchronous · estimated synchronous time 0 ms (1 without statistics)

### Wave 1 – new_table1 / SetState (statecode, statuscode)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step1_0 | Modified columns: statuscode · adds name, telephone1 to the Target |

> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step1_0


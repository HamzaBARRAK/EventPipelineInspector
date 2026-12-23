# Pipeline – new_table2 / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step2_5 | revenue |  |  | name | Active |

## Alerts
No alert.

## Simulation
Modified columns : 

1 elements triggered including 1 synchronous · estimated synchronous time 0 ms (1 without statistics)

### Wave 1 – new_table2 / SetState (statecode, statuscode)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step2_5 | Filtering does not apply to this message · adds name to the Target |

> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step2_5


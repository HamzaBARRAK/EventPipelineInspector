# Pipeline – new_table2 / Assign
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step2_1 | ownerid, description |  |  | ownerid, revenue; new_table3: name | Active |

## Alerts
No alert.

## Simulation
Modified columns : 

1 elements triggered including 1 synchronous · estimated synchronous time 0 ms (1 without statistics)

### Wave 1 – new_table2 / Assign (ownerid)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step2_1 | Filtering does not apply to this message · adds revenue to the Target |

### Wave 2 – new_table3 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Not triggered | Plugin | Contoso.Plugins.Step3_2 | SetState step: runs only when statecode, statuscode is in the Target |

> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step2_1


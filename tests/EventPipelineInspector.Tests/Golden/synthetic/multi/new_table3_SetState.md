# Pipeline – new_table3 / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step3_2 | telephone1 |  |  | statuscode, ownerid, description, telephone1; new_table4: name | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic1 | – (via Update: statecode, statuscode) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | – |  |  | unknown (plugin code) | Active |

## Alerts
No alert.


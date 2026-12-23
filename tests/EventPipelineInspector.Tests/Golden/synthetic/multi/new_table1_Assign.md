# Pipeline – new_table1 / Assign
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step1_2 | name, ownerid (via Update: ownerid) |  |  | name; new_table2: name | Disabled |
| 0 | Plugin | Microsoft.Dynamics.Generic1 | – (via Update: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | – |  |  | unknown (plugin code) | Active |

## Alerts
No alert.


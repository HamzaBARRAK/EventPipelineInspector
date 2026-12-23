# Pipeline – new_table3 / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step3_2 | telephone1 (via SetState: statecode, statuscode) |  |  | statuscode, ownerid, description, telephone1; new_table4: name | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic1 | all columns |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | all columns (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | all columns (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step3_5 | all columns (via Assign: ownerid) |  |  | ownerid, revenue | Disabled |

## Alerts
- **A02** (High) Microsoft.Dynamics.Generic1 (0) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._


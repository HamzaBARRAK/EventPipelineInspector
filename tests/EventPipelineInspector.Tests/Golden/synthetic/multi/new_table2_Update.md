# Pipeline – new_table2 / Update
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreValidation (10) – outside the transaction for a top-level call
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Step2_5 | revenue (via SetState: statecode, statuscode) |  |  | name | Active |

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step2_1 | ownerid, description (via Assign: ownerid) |  |  | ownerid, revenue; new_table3: name | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Generic1 | all columns |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic3 | all columns (via Assign: ownerid) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Generic4 | all columns (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Microsoft.Dynamics.Step2_6 | name, statuscode (via SetState: statecode, statuscode) |  |  | unknown (plugin code) | Active |
| 0 | Plugin | Microsoft.Dynamics.Step2_7 | name, ownerid (via Assign: ownerid) |  |  | unknown (plugin code) | Active |

## Alerts
- **A02** (High) Microsoft.Dynamics.Generic1 (0) runs on every Update, whatever the modified columns. → _Limit to the columns really read by the plugin._


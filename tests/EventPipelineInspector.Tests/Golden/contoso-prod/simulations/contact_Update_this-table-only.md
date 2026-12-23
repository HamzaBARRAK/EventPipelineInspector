# Pipeline – contact / Update
Environment: contoso-prod · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | all columns (via Assign: ownerid) | Calling user |  |  | Active |
| 1 | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | description | Calling user |  | account: revenue | Active |

## Alerts
No alert.

## Simulation
Modified columns : description

1 elements triggered including 1 synchronous · estimated synchronous time 0 ms (1 without statistics)

### Wave 1 – contact / Update (description)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | Modified columns: description |
| Not triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Assign step: runs only when ownerid is in the Target |



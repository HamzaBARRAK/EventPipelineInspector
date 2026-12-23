# Pipeline – contact / Assign
Environment: contoso-prod · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | – | Calling user |  |  | Active |

## Alerts
No alert.

## Simulation
Modified columns : 

1 elements triggered including 1 synchronous · estimated synchronous time 0 ms (1 without statistics)

### Wave 1 – contact / Assign (ownerid)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | Filtering does not apply to this message |



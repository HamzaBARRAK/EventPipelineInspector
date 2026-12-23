# Pipeline – contact / Assign
Environment: contoso-prod · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | – | Calling user |  |  | Active |

## Alerts
No alert.

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Assign contact
    Note over P: PostOperation (40) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact
```

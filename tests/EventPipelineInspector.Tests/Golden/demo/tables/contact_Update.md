# Pipeline – contact / Update
Environment: contoso-demo · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact | all columns (via Assign: ownerid) | Calling user |  |  | Active |
| 1 | Plugin | Contoso.Plugins.Contact.PropagateToAccount: Update of contact | description | Calling user |  | account: revenue | Active |

## Alerts
No alert.

```mermaid
sequenceDiagram
    autonumber
    participant C as Caller
    participant P as Dataverse
    participant A as Async service
    C->>P: Update contact
    Note over P: PostOperation (40) – in the transaction
    P->>P: 1 Plugin – Contoso.Plugins.Contact.NotifyNewOwner: Assign of contact
    P->>P: 1 Plugin – Contoso.Plugins.Contact.PropagateToAccount: Update of contact
```

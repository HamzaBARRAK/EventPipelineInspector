# Environment comparison – contoso-demo ↔ contoso-prod
20 elements compared, 3 differences.

| Table | Message | Difference | Type | Name | contoso-demo | contoso-prod |
|---|---|---|---|---|---|---|
| account | Update | Only in source | Cloud flow | Teams synchronization | PostOperation #1 Async |  |
| account | Update | Different rank | Plugin | Contoso.Plugins.Account.SyncToErp: Update of account | 1 | 3 |
| account | Update | Different filtering | Plugin | Contoso.Plugins.Account.ValidateVat: Update of account | vatnumber | name,vatnumber |

# Pipeline – account / Create
Environment: contoso-prod · Generated on <date> by Event Pipeline Inspector 0.0.0.0

## PreOperation (20) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.ValidateVat: Create of account | – | Calling user |  | unknown (plugin code) | Active |

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Plugin | Contoso.Plugins.Account.CreateWelcomeTask: Create of account | – | Calling user |  | +task | Active |

## Asynchronous – runs after the commit, order not guaranteed
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 1 | Background workflow | Notify the account manager | – | Paul Durand |  |  | Active |

## Informational (calculated columns, rollups, duplicate detection, SLA, routing)
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
|  | Calculated column | Margin (new_margin) | – |  |  | new_margin | Active |

## Alerts
- **A09** (High) Notify the account manager runs as Paul Durand, a disabled or deleted user. → _Replace with an active application user._
- **A14** (Info) Notify the account manager: classic background workflow. → _Consider a migration to Power Automate or an asynchronous plugin._

## Simulation
Modified columns : 

4 elements triggered including 3 synchronous · estimated synchronous time 0 ms (3 without statistics)

### Wave 1 – account / Create
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Account.ValidateVat: Create of account | Filtering does not apply to this message |
| Triggered | Plugin | Contoso.Plugins.Account.CreateWelcomeTask: Create of account | Filtering does not apply to this message |
| Triggered | Background workflow | Notify the account manager | Workflow triggered by this message |
| Conditional | Calculated column | Margin (new_margin) | Calculated on read: never stored, no pipeline event. |

### Wave 2 – task / Create
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Task.AssignToQueue: Create of task | Filtering does not apply to this message |

> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Account.ValidateVat: Create of account


# Pipeline – new_table3 / SetState
Environment: Synthetic · Generated on <date> by Event Pipeline Inspector 0.0.0.0

> Assign and SetState requests also run the Update steps (ownerid / statecode in the Target); they are shown with the "via Update" mention.

## PostOperation (40) – in the transaction
| Rank | Type | Name | Filtering | Run as | Images | Writes | State |
|---|---|---|---|---|---|---|---|
| 0 | Plugin | Contoso.Plugins.Step3_2 | telephone1 |  |  | statuscode, ownerid, description, telephone1; new_table4: name | Active |

## Alerts
No alert.

## Simulation
Modified columns : 

13 elements triggered including 6 synchronous · estimated synchronous time 0 ms (6 without statistics)

### Wave 1 – new_table3 / SetState (statecode, statuscode)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step3_2 | Filtering does not apply to this message |

### Wave 2 – new_table3 / Update (description, ownerid, statuscode, telephone1; ? Contoso.Plugins.Step3_2)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step3_2 | Modified columns: statuscode |

### Wave 2 – new_table4 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step4_4 | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step4_5 | No filtered column modified |

### Wave 3 – new_table4 / Update (description, name, telephone1)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_5 | Modified columns: description |
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step4_4 | No filtered column modified |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |

### Wave 3 – new_table5 / Update (name)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name · adds ownerid, telephone1 to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |
| Not triggered | Plugin | Contoso.Plugins.Step5_5 | SetState step: runs only when statecode, statuscode is in the Target |

### Wave 4 – new_table4 / Update (description, statuscode, telephone1; ? Contoso.Plugins.Step4_5)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step4_4 | Modified columns: statuscode · adds revenue to the Target |
| Triggered | Plugin | Contoso.Plugins.Step4_5 | Modified columns: statuscode, description |
| Triggered | Real-time workflow | Contoso.Plugins.Step4_3 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step4_1 | Assign step: runs only when ownerid is in the Target |

### Wave 4 – new_table5 / Update (description, name, revenue, statuscode, telephone1; ? Contoso.Plugins.Step5_0)
| Result | Type | Name | Reason |
|---|---|---|---|
| Triggered | Plugin | Contoso.Plugins.Step5_2 | Modified columns: name, description · adds ownerid to the Target |
| Triggered | Plugin | Contoso.Plugins.Step5_5 | Modified columns: statuscode |
| Triggered | Plugin | Contoso.Plugins.Step5_0 | No filtering: every column |
| Not triggered | Plugin | Contoso.Plugins.Step5_4 | Assign step: runs only when ownerid is in the Target |

> Loop: new_table3 / Update is triggered again with the same columns (statuscode, ownerid, description, telephone1).
> Loop: new_table5 / Update is triggered again with the same columns (name, statuscode, description, revenue, telephone1).
> Loop: new_table4 / Update is triggered again with the same columns (statuscode, telephone1, description).
> Pessimistic hypothesis: the writes of these elements are unknown and may trigger filtered elements (shown as conditional). Declare them in the annotations file to remove the doubt: Contoso.Plugins.Step3_2, Contoso.Plugins.Step4_5, Contoso.Plugins.Step5_2, Contoso.Plugins.Step5_0, Contoso.Plugins.Step4_4


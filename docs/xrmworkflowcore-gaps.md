# Xrm.Workflow.Core: what Event Pipeline Inspector read itself (closed)

**Status: closed.** Every case below is read by Xrm.Workflow.Core 1.2026.12.24: business rules and calculated columns
(`SetFieldValueStep`, `ImplicitUpdateStep`, `XamlParseResult.FieldsRead`), the date of nested waits and the other branches
of a wait (`WaitStep.OtherBranches`). The tool reads every definition with the library only and no longer has a reader of
its own. The former reader is kept, frozen, in the comparison tool (`tools/EventPipelineInspector.Compare/FormerXamlReader.cs`)
as the reference of the tests (`XamlAdapterTests`: nothing it gave is lost, every difference is an accepted correction).

The rest of this document is the specification written for the library, kept as the record of these cases.

---

Event Pipeline Inspector read classic workflows with
[Xrm.Workflow.Core](https://github.com/HamzaBARRAK/XrmWorkflowCore) 1.2026.12.23. A few XAML definitions were not yet
read by the library. For those, the tool still used its former reader (`ProvisionalXamlReader`, internal and provisional).
This document lists those cases, so that a later version of the library can read them and the tool can drop its own
reader.

Each case gives the activities involved, a XAML example taken from the test files of the tool
(`tests/EventPipelineInspector.Tests/Data/Xaml`), and the result the tool expects. "Expected" describes the information
needed. The names of the types and properties are for the library to choose.

## Already handled well by the library

The library already handles the following four points, which the former reader got wrong. The tool uses them as they are:

1. **Values compared through a variable.** For example, `EvaluateExpression CreateCrmType` followed by `EvaluateCondition`
   gives the condition `creditonhold Equal true`.
2. **"Otherwise" and "Otherwise, if" branches.** They are read in order, after the previous branches, which lets the tool give each one the negation of the previous ones.
3. **Waits with a timeout.** These are `WaitStep` with `Until`, and no condition named after an internal variable.
4. **Custom activities called through an `ActivityReference`.** These are `CustomActivityStep`.

## 1. Business rules: "Set field value" and "Set default value"

The activities `SetAttributeValue` and `SetDefaultValue` (namespace `Microsoft.Xrm.Sdk.Workflow.Activities`) are not read.
The parser returns no step for them. In a business rule, the column can be given in two ways:

- by the argument `Attribute` (or `AttributeName`) of the activity;
- by a `SetEntityProperty` on the primary record placed just before it. In this case, `SetAttributeValue` has no `Attribute`.

```xml
<!-- br-01-set-value-and-default.xaml: Then / Else of a condition on creditlimit -->
<mxswa:SetAttributeValue Attribute="creditonhold" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" />
<mxswa:SetDefaultValue Attribute="paymenttermscode" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" />

<!-- br-02: the designer's form, SetEntityProperty then SetAttributeValue without Attribute -->
<mxswa:SetEntityProperty Attribute="customertypecode" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[v1]" />
<mxswa:SetAttributeValue Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" />

<!-- br-04: AttributeName, and a SetAttributeValue on another table -->
<mxswa:SetAttributeValue AttributeName="address1_country" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" />
<mxswa:SetAttributeValue Attribute="jobtitle" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="contact" />
```

**Expected.** One step per action, in the branch where it is placed. Each step gives:

- the table (`EntityName`) and the column (`Attribute` / `AttributeName`, or the columns of the `SetEntityProperty` just before);
- whether it sets the value or a default value;
- the value, when it is known.

The tool keeps the actions that set a column of the primary table. Results expected from the test files:

| File | Primary table | Columns set, with their branch |
|---|---|---|
| br-01 | account | `creditonhold` (Then: `creditlimit GreaterThan 50000`), `paymenttermscode` (Else, default value) |
| br-02 | account | `customertypecode` (Then: `industrycode Equal 7`), `accountcategorycode` (Else) |
| br-04 | account | `address1_country` (Then: `telephone1 Like "+33"`), `address1_city` (Else, default value); `jobtitle` is on contact and is ignored |

The other activities of business rules ("Show error message", "Set business required", "Set visibility", "Lock or unlock",
"Recommendation") do not write data. The tool does not need them, but other tools may.

## 2. Business rules: SetEntityProperty without UpdateEntity

In a business rule, the platform applies the columns set on the primary record itself: there is no `UpdateEntity`. Today
the library keeps these assignments pending and never turns them into a step, so they are lost.

```xml
<!-- br-03-set-entity-property-without-update.xaml: Then of a condition "name is not null" -->
<mxswa:SetEntityProperty Attribute="description" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[v1]" />
<mxswa:SetEntityProperty Attribute="websiteurl" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[v2]" />
<!-- Else -->
<mxswa:SetEntityProperty Attribute="fax" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[v3]" />
```

**Expected.** At the end of the definition, the assignments left on the primary record are returned as an implicit step:
the table, the columns, the values and the branch of each assignment. Expected result for br-03 on account: `description`
and `websiteurl` when `name NotNull`, and `fax` otherwise.

The same situation occurs in a classic workflow when a column of the primary record is set without a later "Update
record". It is rare, and the tool keeps the former reading for it.

## 3. Calculated column definitions (FormulaDefinition)

The definition of a calculated column (`FormulaDefinition` in the metadata) uses the activities of workflows, but without
"Update record". The value is set with `SetEntityProperty` on the primary record. Today the library returns no step, so no
column read either.

```xml
<!-- formula-01-calculated-column.xaml -->
<mxswa:GetEntityProperty Attribute="revenue" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[f1]" />
<mxswa:GetEntityProperty Attribute="numberofemployees" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[f2]" />
<mxswa:GetEntityProperty Attribute="name" Entity="[InputEntities(&quot;related_parentaccountid#account&quot;)]" EntityName="account" Value="[f3]" />
<mxswa:SetEntityProperty Attribute="new_revenueperemployee" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[f1]" />
```

**Expected.**

- The columns of the primary record read by the definition: `revenue` and `numberofemployees`. The column `name` belongs to
  the parent account and is not one of them.
- The column computed: `new_revenueperemployee`, as in case 2.

The tool only uses the columns read, and gets the calculated column itself from the metadata.

## 4. Column read for a "wait until" date

A wait on a date of the record ("wait until created on + 1 day") reads the column with `GetEntityProperty`, then goes
through an `Assign` that refers to itself: `X = IIf(IsNothing(X), DateTime.MaxValue, X)`. The library does not resolve this
variable, so the `Until` value of the `WaitStep` is unknown and the column read disappears.

```xml
<!-- wmref-11-account-create-timed-waits.xaml (WaitTimeoutStep2) -->
<mxswa:GetEntityProperty Attribute="createdon" Entity="[InputEntities(&quot;primaryEntity&quot;)]" EntityName="account" Value="[WaitTimeoutStep2_4]" />
...
<mxswa:Postpone PostponeUntil="[DirectCast(WaitTimeoutStep2_2, System.DateTime)]" />
```

**Expected.** `Until` is resolved down to the column of the record: the field `createdon` of the primary record, plus the
duration when there is one. The column is then one of the `Fields` of the step.

## 5. Columns read without being used (minor)

The former reader counted every `GetEntityProperty` on the primary record as a read, even when no step used its variable.
The library only gives the fields that are used. This happens in hand-written or edited definitions (test file
`workflow-update.xaml`: `revenue` is read and never used). If it fits the model, the library could give the list of all
columns read by the definition, used or not.

## 6. Wait with several branches (to confirm)

For a `ConditionSequence` with `Wait = True`, the library only keeps the steps of the first branch. The test file
`wf-02-related-update-in-wait.xaml` is synthetic and has an "Else" branch in a wait. The steps of that branch (an update
of the primary record) are lost.

It remains to confirm whether the classic designer can produce this shape, with parallel wait branches. If it can, the
steps of every branch should be kept.

## How the tool used the library meanwhile (up to 1.2026.12.23)

- **Classic workflows.** The analysis comes from the library. Anything the former reader gave and the library does not
  (cases 2, 4, 5 and 6) is kept from the former reader, and each case is recorded and tested
  (`XamlAdapterTests.Nothing_given_by_the_former_reader_is_lost`).
- **Business rules and calculated columns** (cases 1 to 3). These are read only by the former reader.

When a version of Xrm.Workflow.Core reads these cases, the tool switches to it and removes `ProvisionalXamlReader`.

using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;
using Xrm.Workflow.Core.Model;
using WorkflowParser = Xrm.Workflow.Core.Parsing.WorkflowXamlParser;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>
    /// Columns read and written by a classic workflow, a business rule or a calculated column definition, read with
    /// Xrm.Workflow.Core: its step tree is turned into the <see cref="XamlAnalysis"/> used by the pipeline (reads, write
    /// groups with the condition of their branch, child workflows, custom activities). The conditions keep the shape of the
    /// XAML: the steps of a branch carry its condition and the negation of every branch before it; steps inside a wait
    /// also carry an unknown "wait" condition, and so do the other branches of the wait.
    /// </summary>
    internal static class WorkflowXamlAnalyzer
    {
        public static XamlAnalysis Analyze(string xaml, string primaryEntity)
        {
            var result = new XamlAnalysis();
            if (string.IsNullOrWhiteSpace(xaml)) return result;

            var parsed = WorkflowParser.Parse(xaml, primaryEntity);
            if (parsed.Error != null)
            {
                result.ParseFailed = true;
                return result;
            }
            var walker = new Walker(result, primaryEntity);
            // Every column the definition reads, in document order, then those of the steps.
            walker.Reads(parsed.FieldsRead);
            walker.Steps(parsed.Steps, new List<ConditionNode>(), 0);
            return result;
        }

        private sealed class Walker
        {
            private readonly XamlAnalysis result;
            private readonly string primary;

            public Walker(XamlAnalysis result, string primary)
            {
                this.result = result;
                this.primary = primary;
            }

            /// <param name="outer">Conditions of the enclosing branches, innermost first.</param>
            /// <param name="waits">Number of enclosing wait conditions.</param>
            public void Steps(IEnumerable<Step> steps, List<ConditionNode> outer, int waits)
            {
                foreach (var step in steps) Step(step, outer, waits);
            }

            private void Step(Step step, List<ConditionNode> outer, int waits)
            {
                switch (step)
                {
                    case ConditionStep condition:
                    {
                        // "Otherwise if" branches are nested in the Else of the previous branch: each one is under the negation of the previous ones.
                        var previous = new List<ConditionNode>();
                        foreach (var branch in condition.Branches)
                        {
                            var own = new List<ConditionNode>();
                            if (branch.Condition != null)
                            {
                                Reads(branch.Condition.Fields);
                                var c = Condition(branch.Condition);
                                own.Add(c);
                                own.AddRange(previous.AsEnumerable().Reverse().Select(ConditionNode.Not));
                                previous.Add(c);
                            }
                            else
                            {
                                own.AddRange(previous.AsEnumerable().Reverse().Select(ConditionNode.Not));
                            }
                            Steps(branch.Steps, own.Concat(outer).ToList(), waits);
                        }
                        return;
                    }
                    case WaitStep wait:
                    {
                        var own = new List<ConditionNode>();
                        if (wait.Condition != null)
                        {
                            Reads(wait.Condition.Fields);
                            own.Add(Condition(wait.Condition));
                        }
                        if (wait.Until != null) Reads(wait.Until.Fields);
                        Steps(wait.Steps, own.Concat(outer).ToList(), waits + 1);

                        // Other branches of the wait, as the branches of a condition: each one under the negation of the previous ones.
                        var previous = own.ToList();
                        foreach (var branch in wait.OtherBranches)
                        {
                            var branchOwn = new List<ConditionNode>();
                            if (branch.Condition != null)
                            {
                                Reads(branch.Condition.Fields);
                                branchOwn.Add(Condition(branch.Condition));
                            }
                            branchOwn.AddRange(previous.AsEnumerable().Reverse().Select(ConditionNode.Not));
                            previous.AddRange(branchOwn.Take(branch.Condition != null ? 1 : 0));
                            Steps(branch.Steps, branchOwn.Concat(outer).ToList(), waits + 1);
                        }
                        return;
                    }
                }

                Reads(step.Fields);
                switch (step)
                {
                    case UpdateStep update when update.Record.Entity != null:
                        Write(update.Record.Entity, "Update", update.Assignments.Select(a => a.Attribute), result.Updates, outer, waits);
                        break;
                    case CreateStep create when create.Entity != "?":
                        Write(create.Entity, "Create", create.Assignments.Select(a => a.Attribute), result.Creates, outer, waits);
                        break;
                    case SetStateStep setState:
                        result.WriteGroups.Add(new WriteGroup { Entity = (setState.Record.Entity ?? primary).ToLowerInvariant(), Operation = "SetState", Columns = { "statecode", "statuscode" }, Condition = Of(outer, waits) });
                        break;
                    case AssignStep assign:
                        result.WriteGroups.Add(new WriteGroup { Entity = (assign.Record.Entity ?? primary).ToLowerInvariant(), Operation = "Assign", Columns = { "ownerid" }, Condition = Of(outer, waits) });
                        break;
                    // Business rules and calculated columns: columns set on the primary record (other tables are not saved by the rule).
                    case SetFieldValueStep set:
                        SetOnPrimary(set.Record, set.Assignments, outer, waits);
                        break;
                    case ImplicitUpdateStep implicitUpdate:
                        SetOnPrimary(implicitUpdate.Record, implicitUpdate.Assignments, outer, waits);
                        break;
                    case ChildWorkflowStep child when child.WorkflowId.HasValue:
                        result.ChildWorkflowCalls.Add((child.WorkflowId.Value, (child.Entity ?? primary)?.ToLowerInvariant(), Of(outer, waits)));
                        break;
                    // Activities of Microsoft solutions are not custom code of the environment.
                    case CustomActivityStep activity when !activity.TypeName.StartsWith("Microsoft.", StringComparison.Ordinal)
                                                           && !activity.TypeName.StartsWith("System", StringComparison.Ordinal):
                        result.CustomActivityCalls.Add((activity.TypeName, Of(outer, waits)));
                        break;
                }
            }

            private void Write(string entity, string operation, IEnumerable<string> attributes, Dictionary<string, HashSet<string>> target, List<ConditionNode> outer, int waits)
            {
                if (!target.TryGetValue(entity, out var cols))
                    target[entity] = cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var written = new HashSet<string>(attributes, StringComparer.OrdinalIgnoreCase);
                cols.UnionWith(written);
                result.WriteGroups.Add(new WriteGroup
                {
                    Entity = entity.ToLowerInvariant(),
                    Operation = operation,
                    Columns = written.Select(c => c.ToLowerInvariant()).ToList(),
                    Condition = Of(outer, waits)
                });
            }

            private void SetOnPrimary(RecordReference record, IEnumerable<FieldAssignment> assignments, List<ConditionNode> outer, int waits)
            {
                if (record.Kind != RecordKind.Primary || (record.Entity != null && !string.Equals(record.Entity, primary, StringComparison.OrdinalIgnoreCase))) return;
                var columns = assignments.Select(a => a.Attribute.ToLowerInvariant()).Distinct().ToList();
                if (columns.Count == 0) return;
                result.BusinessRuleSets.UnionWith(columns);
                result.WriteGroups.Add(new WriteGroup { Entity = primary?.ToLowerInvariant(), Columns = columns, Condition = Of(outer, waits) });
            }

            private static ConditionNode Of(List<ConditionNode> outer, int waits)
                => ConditionNode.And(outer.Concat(Enumerable.Range(0, waits).Select(_ => ConditionNode.Unknown("wait"))));

            /// <summary>Columns of the primary record read by conditions and values.</summary>
            public void Reads(IEnumerable<FieldValue> fields)
            {
                foreach (var field in fields)
                    if (IsPrimary(field)) result.Reads.Add(field.Attribute.ToLowerInvariant());
            }

            private bool IsPrimary(FieldValue field)
                => field.Record.Kind == RecordKind.Primary
                   && (field.Record.Entity == null || string.Equals(field.Record.Entity, primary, StringComparison.OrdinalIgnoreCase));

            private ConditionNode Condition(ConditionExpression expression)
            {
                switch (expression)
                {
                    case ComparisonCondition comparison:
                        if (!(comparison.Operand is FieldValue field) || !IsPrimary(field))
                            return ConditionNode.Unknown(comparison.Operator);
                        return ConditionNode.Compare(field.Attribute, NormalizeOperator(comparison.Operator), comparison.Values.SelectMany(Literals).ToArray());
                    case LogicalCondition logical:
                        var items = new[] { Condition(logical.Left), Condition(logical.Right) };
                        return logical.IsOr ? ConditionNode.Or(items) : ConditionNode.And(items);
                    case UnknownCondition unknown:
                        return ConditionNode.Unknown(unknown.Expression);
                    default:
                        return ConditionNode.Unknown(expression.ToString());
                }
            }

            /// <summary>Texts of a compared value, as the simulation compares them with the sample values.</summary>
            private static IEnumerable<string> Literals(ValueExpression value)
            {
                if (!(value is LiteralValue literal) || literal.Text == null) yield break;
                if (literal.Type == LiteralType.EntityReference && literal.Entity != null) yield return literal.Entity;
                yield return literal.Text;
            }
        }

        internal static string NormalizeOperator(string op)
        {
            switch (op)
            {
                case "GreaterEqual": case "GreaterThanOrEqual": return "GreaterEqual";
                case "LessEqual": case "LessThanOrEqual": return "LessEqual";
                case "Like": return "Contains";
                case "NotLike": return "DoesNotContain";
                default: return op;
            }
        }
    }
}

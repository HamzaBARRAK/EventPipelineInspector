using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;

namespace EventPipelineInspector.Core.Model
{
    public enum ConditionKind
    {
        /// <summary>Column compared with values.</summary>
        Compare,
        And,
        Or,
        Not,
        /// <summary>Condition that cannot be read statically (wait condition, related record, expression...).</summary>
        Unknown
    }

    /// <summary>
    /// Condition read from a workflow / business rule XAML or a flow definition (If, Switch, trigger conditions).
    /// Evaluated with three-valued logic on the sample values of the simulation.
    /// </summary>
    public class ConditionNode
    {
        public ConditionKind Kind { get; set; }

        /// <summary>Column of the primary table (Compare).</summary>
        public string Column { get; set; }

        /// <summary>Equal, NotEqual, GreaterThan, GreaterEqual, LessThan, LessEqual, Null, NotNull, Contains, BeginsWith, EndsWith, In.</summary>
        public string Operator { get; set; }

        public List<string> Values { get; set; } = new List<string>();
        public List<ConditionNode> Children { get; set; } = new List<ConditionNode>();

        /// <summary>Readable text for unknown conditions.</summary>
        public string Text { get; set; }

        public static ConditionNode Unknown(string text) => new ConditionNode { Kind = ConditionKind.Unknown, Text = text };
        public static ConditionNode Compare(string column, string op, params string[] values)
            => new ConditionNode { Kind = ConditionKind.Compare, Column = column?.ToLowerInvariant(), Operator = op, Values = values.ToList() };
        public static ConditionNode Not(ConditionNode c) => c == null ? null : new ConditionNode { Kind = ConditionKind.Not, Children = { c } };

        public static ConditionNode And(IEnumerable<ConditionNode> items)
        {
            var list = items.Where(i => i != null).ToList();
            return list.Count == 0 ? null : list.Count == 1 ? list[0] : new ConditionNode { Kind = ConditionKind.And, Children = list };
        }

        public static ConditionNode Or(IEnumerable<ConditionNode> items)
        {
            var list = items.Where(i => i != null).ToList();
            return list.Count == 0 ? null : list.Count == 1 ? list[0] : new ConditionNode { Kind = ConditionKind.Or, Children = list };
        }

        /// <summary>Columns used by the condition.</summary>
        [JsonIgnore]
        public IEnumerable<string> ColumnsUsed
            => Kind == ConditionKind.Compare ? new[] { Column } : Children.SelectMany(c => c.ColumnsUsed).Distinct();

        /// <summary>True / false, or null when a column has no sample value or the condition is unknown.</summary>
        public bool? Evaluate(IDictionary<string, object> samples)
        {
            switch (Kind)
            {
                case ConditionKind.And:
                {
                    var results = Children.Select(c => c.Evaluate(samples)).ToList();
                    return results.Any(r => r == false) ? false : results.All(r => r == true) ? true : (bool?)null;
                }
                case ConditionKind.Or:
                {
                    var results = Children.Select(c => c.Evaluate(samples)).ToList();
                    return results.Any(r => r == true) ? true : results.All(r => r == false) ? false : (bool?)null;
                }
                case ConditionKind.Not:
                {
                    var r = Children.FirstOrDefault()?.Evaluate(samples);
                    return r.HasValue ? !r.Value : (bool?)null;
                }
                case ConditionKind.Compare:
                    return EvaluateCompare(samples);
                default:
                    return null;
            }
        }

        private bool? EvaluateCompare(IDictionary<string, object> samples)
        {
            if (samples == null || Column == null || !samples.TryGetValue(Column, out var raw)) return null;
            var actual = raw == null ? null : Convert.ToString(raw, CultureInfo.InvariantCulture);
            var isNull = string.IsNullOrEmpty(actual) || string.Equals(actual, "null", StringComparison.OrdinalIgnoreCase);
            var first = Values.FirstOrDefault();
            switch (Operator)
            {
                case "Null": return isNull;
                case "NotNull": return !isNull;
            }
            if (isNull) return Operator == "NotEqual" ? first != null : (bool?)(Operator == "Equal" ? first == null : false);
            switch (Operator)
            {
                case "Equal": return Values.Count == 0 ? (bool?)null : Values.Any(v => CompareValues(actual, v) == 0);
                case "In": return Values.Any(v => CompareValues(actual, v) == 0);
                case "NotEqual": return first == null ? (bool?)null : Values.All(v => CompareValues(actual, v) != 0);
                case "NotIn": return Values.All(v => CompareValues(actual, v) != 0);
                case "GreaterThan": return first == null ? (bool?)null : CompareValues(actual, first) > 0;
                case "GreaterEqual": return first == null ? (bool?)null : CompareValues(actual, first) >= 0;
                case "LessThan": return first == null ? (bool?)null : CompareValues(actual, first) < 0;
                case "LessEqual": return first == null ? (bool?)null : CompareValues(actual, first) <= 0;
                case "Contains": return first == null ? (bool?)null : actual.IndexOf(first, StringComparison.OrdinalIgnoreCase) >= 0;
                case "DoesNotContain": return first == null ? (bool?)null : actual.IndexOf(first, StringComparison.OrdinalIgnoreCase) < 0;
                case "BeginsWith": return first == null ? (bool?)null : actual.StartsWith(first, StringComparison.OrdinalIgnoreCase);
                case "EndsWith": return first == null ? (bool?)null : actual.EndsWith(first, StringComparison.OrdinalIgnoreCase);
                default: return null;
            }
        }

        public static int CompareValues(string a, string b)
        {
            if (decimal.TryParse(a, NumberStyles.Any, CultureInfo.InvariantCulture, out var da) && decimal.TryParse(b, NumberStyles.Any, CultureInfo.InvariantCulture, out var db))
                return da.CompareTo(db);
            if (bool.TryParse(a, out var ba) && bool.TryParse(b, out var bb)) return ba.CompareTo(bb);
            if (Guid.TryParse(a, out var ga) && Guid.TryParse(b, out var gb)) return ga.CompareTo(gb);
            if (DateTime.TryParse(a, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var ta)
                && DateTime.TryParse(b, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var tb))
                return ta.CompareTo(tb);
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case ConditionKind.Compare:
                    return Values.Count == 0 ? $"{Column} {Operator}" : $"{Column} {Operator} {string.Join("|", Values)}";
                case ConditionKind.And: return "(" + string.Join(" AND ", Children) + ")";
                case ConditionKind.Or: return "(" + string.Join(" OR ", Children) + ")";
                case ConditionKind.Not: return "NOT " + Children.FirstOrDefault();
                default: return "?" + (string.IsNullOrEmpty(Text) ? "" : $"[{Text}]");
            }
        }
    }

    /// <summary>One write of an element (update, create, delete), possibly under a condition.</summary>
    public class WriteGroup
    {
        /// <summary>Table written ("*" = table of the element).</summary>
        public string Entity { get; set; }

        /// <summary>Update, Create, Delete, Assign, SetState.</summary>
        public string Operation { get; set; } = "Update";

        public List<string> Columns { get; set; } = new List<string>();

        /// <summary>Null = always executed when the element runs.</summary>
        public ConditionNode Condition { get; set; }

        /// <summary>Origin when not the element itself: child workflow, custom activity...</summary>
        public string Via { get; set; }

        /// <summary>Written columns are unknown (custom activity, external system without annotation).</summary>
        public bool UnknownColumns { get; set; }

        public override string ToString()
            => $"{Operation} {Entity}" + (Columns.Count > 0 ? $" ({string.Join(", ", Columns)})" : "")
               + (Condition != null ? $" if {Condition}" : "") + (Via != null ? $" via {Via}" : "");
    }

    /// <summary>Cascade behaviour of a 1:N relationship (the table is the parent).</summary>
    public class RelationshipCascade
    {
        public string SchemaName { get; set; }
        public string ReferencedEntity { get; set; }
        public string ReferencingEntity { get; set; }
        public string ReferencingAttribute { get; set; }

        /// <summary>Cascade, Active, UserOwned, NoCascade.</summary>
        public string Assign { get; set; }

        /// <summary>Cascade, RemoveLink, Restrict, NoCascade.</summary>
        public string Delete { get; set; }

        public bool CascadesAssign => Assign != null && Assign != "NoCascade";
        public bool CascadesDelete => Delete == "Cascade";
        public bool RemovesLinkOnDelete => Delete == "RemoveLink";
        public bool RestrictsDelete => Delete == "Restrict";
    }
}

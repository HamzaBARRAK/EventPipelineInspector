using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;

namespace EventPipelineInspector.Compare
{
    /// <summary>Corrections of the reading of the definitions brought by Xrm.Workflow.Core (CHANGELOG, "reading corrections").</summary>
    internal static class XamlCorrections
    {
        /// <summary>1. A compared value set through a variable (the designer's way) is kept: "credit on hold = true" instead of a comparison without value.</summary>
        public const string ConditionValues = "condition-values";

        /// <summary>2. The "Otherwise" and "Otherwise, if" branches carry the negation of the previous branches ("Otherwise" is no longer an unknown condition "True").</summary>
        public const string OtherwiseBranch = "otherwise-branch";

        /// <summary>3. A wait with a timeout is an unknown "wait" condition, without the name of an internal variable.</summary>
        public const string TimeoutWait = "timeout-wait";

        /// <summary>4. Custom workflow activities called through an activity reference are detected.</summary>
        public const string CustomActivity = "custom-activity";

        /// <summary>
        /// 5. A column set without "Update record" in the "Otherwise" branch (business rules) carries the condition of that
        /// branch: the former reader gave it the condition of the first branch.
        /// </summary>
        public const string ImplicitSetBranch = "implicit-set-branch";

        /// <summary>Something the former reader gave and Xrm.Workflow.Core does not: a defect.</summary>
        public const string Lost = "lost";

        /// <summary>Any other difference: a defect.</summary>
        public const string Other = "other";

        public static readonly IReadOnlyList<string> Accepted = new[] { ConditionValues, OtherwiseBranch, TimeoutWait, CustomActivity, ImplicitSetBranch };
    }

    /// <summary>
    /// Reading of a definition (classic workflow, business rule, calculated column) by the former reader of the tool and by
    /// Xrm.Workflow.Core (what the tool uses), paired element by element: columns read, columns written (one by one, with
    /// their condition), child workflows and custom activities.
    /// </summary>
    internal sealed class XamlReading
    {
        public XamlAnalysis Legacy { get; private set; }
        public XamlAnalysis Analysis { get; private set; }

        /// <summary>Elements of the former reader missing in Xrm.Workflow.Core.</summary>
        public List<string> Lost { get; } = new List<string>();

        /// <summary>Elements of Xrm.Workflow.Core unknown to the former reader.</summary>
        public List<string> Added { get; } = new List<string>();

        /// <summary>Conditions of the same element in both readers (former, current), with a description of the element.</summary>
        internal List<(ConditionNode Legacy, ConditionNode Current, string What)> Pairs { get; } = new List<(ConditionNode, ConditionNode, string)>();

        public static XamlReading Read(string xaml, string primaryEntity)
        {
            var reading = new XamlReading { Legacy = FormerXamlReader.Parse(xaml, primaryEntity), Analysis = WorkflowXamlAnalyzer.Analyze(xaml, primaryEntity) };
            reading.Pair();
            return reading;
        }

        private void Pair()
        {
            if (Analysis.ParseFailed != Legacy.ParseFailed)
                (Analysis.ParseFailed ? Lost : Added).Add("whole definition");

            foreach (var read in Legacy.Reads.Where(r => !Analysis.Reads.Contains(r))) Lost.Add("read " + read);
            foreach (var read in Analysis.Reads.Where(r => !Legacy.Reads.Contains(r))) Added.Add("read " + read);

            // Writes column by column: the libraries may group the columns of a branch differently.
            var current = Columns(Analysis.WriteGroups);
            foreach (var (key, condition) in Columns(Legacy.WriteGroups))
            {
                var i = current.FindIndex(c => c.Key == key);
                if (i < 0) { Lost.Add("write " + key); continue; }
                Pairs.Add((condition, current[i].Condition, "write " + key));
                current.RemoveAt(i);
            }
            Added.AddRange(current.Select(c => "write " + c.Key));

            foreach (var (source, target) in new[] { (Legacy.Updates, Analysis.Updates), (Legacy.Creates, Analysis.Creates) })
                foreach (var kv in source)
                    foreach (var column in kv.Value.Where(c => !target.TryGetValue(kv.Key, out var cols) || !cols.Contains(c)))
                        Lost.Add($"column {kv.Key}.{column}");
            foreach (var column in Legacy.BusinessRuleSets.Where(c => !Analysis.BusinessRuleSets.Contains(c))) Lost.Add("set " + column);
            foreach (var column in Analysis.BusinessRuleSets.Where(c => !Legacy.BusinessRuleSets.Contains(c))) Added.Add("set " + column);

            var children = Analysis.ChildWorkflowCalls.ToList();
            foreach (var call in Legacy.ChildWorkflowCalls)
            {
                var i = children.FindIndex(c => c.Id == call.Id && string.Equals(c.Entity, call.Entity, StringComparison.OrdinalIgnoreCase));
                if (i < 0) { Lost.Add("child workflow " + call.Id); continue; }
                Pairs.Add((call.Condition, children[i].Condition, "child workflow " + call.Id));
                children.RemoveAt(i);
            }
            Added.AddRange(children.Select(c => "child workflow " + c.Id));

            var activities = Analysis.CustomActivityCalls.ToList();
            foreach (var call in Legacy.CustomActivityCalls)
            {
                var i = activities.FindIndex(c => string.Equals(c.TypeName, call.TypeName, StringComparison.Ordinal));
                if (i < 0) { Lost.Add("custom activity " + call.TypeName); continue; }
                Pairs.Add((call.Condition, activities[i].Condition, "custom activity " + call.TypeName));
                activities.RemoveAt(i);
            }
            // New activities are correction 4, see Differences.
        }

        private static List<(string Key, ConditionNode Condition)> Columns(IEnumerable<WriteGroup> groups)
            => groups.SelectMany(g => g.Columns.Count == 0
                    ? new[] { ($"{g.Entity}|{g.Operation}|", g.Condition) }
                    : g.Columns.Select(c => ($"{g.Entity}|{g.Operation}|{c.ToLowerInvariant()}", g.Condition)))
                .ToList();

        // ---- Classification of the differences with the former reader ----

        /// <summary>Every difference with the former reader, with its category (<see cref="XamlCorrections"/>).</summary>
        public List<(string Category, string Detail)> Differences()
        {
            var result = new List<(string, string)>();
            result.AddRange(Lost.Select(k => (XamlCorrections.Lost, k)));
            foreach (var added in Added) result.Add((XamlCorrections.Other, "only in Xrm.Workflow.Core: " + added));
            foreach (var call in Analysis.CustomActivityCalls.Where(c => !Legacy.CustomActivityCalls.Any(l => l.TypeName == c.TypeName)))
                result.Add((XamlCorrections.CustomActivity, call.TypeName));
            foreach (var (legacy, current, what) in Pairs)
            {
                if ((legacy?.ToString() ?? "") == (current?.ToString() ?? "")) continue;
                var categories = Explain(legacy, current);
                if (categories == null) result.Add((XamlCorrections.Other, $"{what}: condition {legacy?.ToString() ?? "(none)"} became {current?.ToString() ?? "(none)"}"));
                else foreach (var c in categories) result.Add((c, $"{what}: {legacy?.ToString() ?? "(none)"} → {current?.ToString() ?? "(none)"}"));
            }
            return result;
        }

        private static readonly Regex TimeoutVariable = new Regex(@"^Wait\w*Step\d+_\w+$", RegexOptions.CultureInvariant);

        /// <summary>Categories explaining the change of a condition, or null when it is not one of the corrections.</summary>
        internal static HashSet<string> Explain(ConditionNode legacy, ConditionNode current)
        {
            var categories = new HashSet<string>();
            var l = Flatten(legacy);
            var m = Flatten(current);

            // Column set in the "Otherwise" branch: the former reader gave the condition of the first branch, the library its negation.
            if (l.Count > 0 && m.Count == l.Count && l.Zip(m, (a, b) => b.Kind == ConditionKind.Not && b.Children.Count == 1 && Same(a, b.Children[0], new HashSet<string>())).Any(x => x))
            {
                var fixedUp = l.Zip(m, (a, b) => b.Kind == ConditionKind.Not && b.Children.Count == 1 && Same(a, b.Children[0], new HashSet<string>()) ? b : a).ToList();
                if (fixedUp.Zip(m, (a, b) => Same(a, b, categories)).All(x => x))
                {
                    categories.Add(XamlCorrections.ImplicitSetBranch);
                    return categories;
                }
            }

            // "Otherwise" and "Otherwise, if" branches: the negations of the previous branches are added (and replace the
            // unknown "True" of an "Otherwise" branch).
            l.RemoveAll(c => c.Kind == ConditionKind.Unknown && c.Text == "True");
            if (m.RemoveAll(c => c.Kind == ConditionKind.Not && !l.Any(x => Same(x, c, new HashSet<string>()))) > 0 || l.Count < Flatten(legacy).Count)
                categories.Add(XamlCorrections.OtherwiseBranch);
            if (l.RemoveAll(c => c.Kind == ConditionKind.Unknown && c.Text != null && TimeoutVariable.IsMatch(c.Text)) > 0)
                categories.Add(XamlCorrections.TimeoutWait);

            if (l.Count != m.Count) return null;
            for (var i = 0; i < l.Count; i++)
                if (!Same(l[i], m[i], categories)) return null;
            return categories;
        }

        private static List<ConditionNode> Flatten(ConditionNode c)
        {
            if (c == null) return new List<ConditionNode>();
            if (c.Kind == ConditionKind.And) return c.Children.SelectMany(Flatten).ToList();
            return new List<ConditionNode> { c };
        }

        private static bool Same(ConditionNode a, ConditionNode b, HashSet<string> categories)
        {
            if (a == null || b == null) return a == b;
            if (a.Kind == ConditionKind.And || b.Kind == ConditionKind.And)
            {
                var fa = Flatten(a);
                var fb = Flatten(b);
                return fa.Count == fb.Count && fa.Zip(fb, (x, y) => Same(x, y, categories)).All(x => x);
            }
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case ConditionKind.Compare:
                    if (a.Column != b.Column || a.Operator != b.Operator) return false;
                    if (a.Values.SequenceEqual(b.Values)) return true;
                    if (a.Values.Count == 0 && b.Values.Count > 0)
                    {
                        categories.Add(XamlCorrections.ConditionValues);
                        return true;
                    }
                    return false;
                case ConditionKind.Unknown:
                    return a.Text == b.Text;
                default:
                    return a.Children.Count == b.Children.Count && a.Children.Zip(b.Children, (x, y) => Same(x, y, categories)).All(x => x);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>Corrections of the reading of classic workflows brought by Xrm.Workflow.Core (CHANGELOG, "Workflow reading corrections").</summary>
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

        /// <summary>Not a correction: something the former reader gave and Xrm.Workflow.Core does not; kept from the former reader.</summary>
        public const string KeptFromFormerReader = "kept-from-former-reader";

        /// <summary>Any other difference: a defect.</summary>
        public const string Other = "other";

        public static readonly IReadOnlyList<string> Accepted = new[] { ConditionValues, OtherwiseBranch, TimeoutWait, CustomActivity, KeptFromFormerReader };
    }

    /// <summary>
    /// Reading of a classic workflow by both readers. The analysis is the one of Xrm.Workflow.Core, completed by the former
    /// reader (PROVISIONAL) with what the library does not give, so that nothing the former reader read correctly is lost:
    /// columns read, writes, child workflows and custom activities missing in the library are taken from the former reader.
    /// Lists keep the order of the former reader (document order); the conditions are the ones of the library.
    /// </summary>
    internal sealed class XamlReading
    {
        public XamlAnalysis Legacy { get; set; }
        public XamlAnalysis Library { get; set; }
        public XamlAnalysis Analysis { get; set; }

        /// <summary>What was taken from the former reader because the library does not give it.</summary>
        public List<string> Kept { get; } = new List<string>();

        /// <summary>Conditions of the same element in both readers (former, merged), with a description of the element.</summary>
        internal List<(ConditionNode Legacy, ConditionNode Merged, string What)> Pairs { get; } = new List<(ConditionNode, ConditionNode, string)>();

        /// <summary>Elements of the library unknown to the former reader.</summary>
        internal List<string> Added { get; } = new List<string>();

        public static XamlAnalysis Merge(XamlReading reading)
        {
            var legacy = reading.Legacy;
            var library = reading.Library;
            var result = new XamlAnalysis();
            if (library.ParseFailed && !legacy.ParseFailed)
            {
                reading.Kept.Add("whole definition: not read by Xrm.Workflow.Core");
                library = new XamlAnalysis();
            }
            result.ParseFailed = legacy.ParseFailed;

            foreach (var read in legacy.Reads)
            {
                result.Reads.Add(read);
                if (!library.Reads.Contains(read)) reading.Kept.Add("read " + read);
            }
            foreach (var read in library.Reads.Where(r => !legacy.Reads.Contains(r)))
            {
                result.Reads.Add(read);
                reading.Added.Add("read " + read);
            }

            var free = library.WriteGroups.ToList();
            foreach (var group in legacy.WriteGroups)
            {
                var match = free.FirstOrDefault(g => Key(g) == Key(group));
                if (match == null)
                {
                    result.WriteGroups.Add(group);
                    reading.Kept.Add("write " + Key(group));
                    continue;
                }
                free.Remove(match);
                result.WriteGroups.Add(new WriteGroup { Entity = group.Entity, Operation = group.Operation, Columns = group.Columns.ToList(), Condition = match.Condition });
                reading.Pairs.Add((group.Condition, match.Condition, "write " + Key(group)));
            }
            foreach (var group in free)
            {
                result.WriteGroups.Add(group);
                reading.Added.Add("write " + Key(group));
            }

            foreach (var (source, target) in new[] { (legacy.Updates, result.Updates), (legacy.Creates, result.Creates), (library.Updates, result.Updates), (library.Creates, result.Creates) })
                foreach (var kv in source)
                {
                    if (!target.TryGetValue(kv.Key, out var cols)) target[kv.Key] = cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    cols.UnionWith(kv.Value);
                }

            var children = library.ChildWorkflowCalls.ToList();
            foreach (var call in legacy.ChildWorkflowCalls)
            {
                var i = children.FindIndex(c => c.Id == call.Id && string.Equals(c.Entity, call.Entity, StringComparison.OrdinalIgnoreCase));
                if (i < 0)
                {
                    result.ChildWorkflowCalls.Add(call);
                    reading.Kept.Add("child workflow " + call.Id);
                    continue;
                }
                result.ChildWorkflowCalls.Add((call.Id, call.Entity, children[i].Condition));
                reading.Pairs.Add((call.Condition, children[i].Condition, "child workflow " + call.Id));
                children.RemoveAt(i);
            }
            foreach (var call in children)
            {
                result.ChildWorkflowCalls.Add(call);
                reading.Added.Add("child workflow " + call.Id);
            }

            var activities = library.CustomActivityCalls.ToList();
            foreach (var call in legacy.CustomActivityCalls)
            {
                var i = activities.FindIndex(c => string.Equals(c.TypeName, call.TypeName, StringComparison.Ordinal));
                if (i < 0)
                {
                    result.CustomActivityCalls.Add(call);
                    reading.Kept.Add("custom activity " + call.TypeName);
                    continue;
                }
                result.CustomActivityCalls.Add((call.TypeName, activities[i].Condition));
                reading.Pairs.Add((call.Condition, activities[i].Condition, "custom activity " + call.TypeName));
                activities.RemoveAt(i);
            }
            foreach (var call in activities) result.CustomActivityCalls.Add(call);

            result.BusinessRuleSets.UnionWith(legacy.BusinessRuleSets);
            result.BusinessRuleSets.UnionWith(library.BusinessRuleSets);
            return result;
        }

        private static string Key(WriteGroup g)
            => $"{g.Entity}|{g.Operation}|{string.Join(",", g.Columns.Select(c => c.ToLowerInvariant()).Distinct().OrderBy(c => c, StringComparer.Ordinal))}";

        // ---- Classification of the differences with the former reader ----

        /// <summary>Every difference between the merged analysis and the former reader, with its category (<see cref="XamlCorrections"/>).</summary>
        public List<(string Category, string Detail)> Differences()
        {
            var result = new List<(string, string)>();
            result.AddRange(Kept.Select(k => (XamlCorrections.KeptFromFormerReader, k)));
            foreach (var added in Added) result.Add((XamlCorrections.Other, "only in Xrm.Workflow.Core: " + added));
            foreach (var call in Analysis.CustomActivityCalls.Where(c => !Legacy.CustomActivityCalls.Any(l => l.TypeName == c.TypeName)))
                result.Add((XamlCorrections.CustomActivity, call.TypeName));
            foreach (var (legacy, merged, what) in Pairs)
            {
                var categories = Explain(legacy, merged);
                if (categories == null) result.Add((XamlCorrections.Other, $"{what}: condition {legacy?.ToString() ?? "(none)"} became {merged?.ToString() ?? "(none)"}"));
                else foreach (var c in categories) result.Add((c, $"{what}: {legacy?.ToString() ?? "(none)"} → {merged?.ToString() ?? "(none)"}"));
            }
            return result;
        }

        private static readonly Regex TimeoutVariable = new Regex(@"^Wait\w*Step\d+_\w+$", RegexOptions.CultureInvariant);

        /// <summary>Categories explaining the change of a condition, or null when it is not one of the corrections.</summary>
        internal static HashSet<string> Explain(ConditionNode legacy, ConditionNode merged)
        {
            var categories = new HashSet<string>();
            var l = Flatten(legacy);
            var m = Flatten(merged);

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

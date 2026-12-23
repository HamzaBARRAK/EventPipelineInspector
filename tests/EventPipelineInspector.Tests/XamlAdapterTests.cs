using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;
using Newtonsoft.Json;
using Xunit;

namespace EventPipelineInspector.Tests
{
    /// <summary>
    /// Classic workflows read with Xrm.Workflow.Core: compared with the former XAML reader of 1.2026.12.18
    /// (<see cref="LegacyWorkflowXamlParser"/>, kept in the tests as the reference), every difference is one of the four
    /// accepted corrections, and nothing the former reader gave is lost.
    /// </summary>
    public class XamlAdapterTests
    {
        public static IEnumerable<object[]> Workflows()
            => GoldenMasterTests.XamlFiles()
                .Where(f => !Path.GetFileName(f).StartsWith("br-", StringComparison.Ordinal) && !Path.GetFileName(f).StartsWith("formula-", StringComparison.Ordinal))
                .SelectMany(f => new[] { "account", "contact" }.Select(p => new object[] { Path.GetFileName(f), p }));

        private static string Xaml(string file) => File.ReadAllText(GoldenMasterTests.XamlFiles().Single(f => Path.GetFileName(f) == file));

        [Theory]
        [MemberData(nameof(Workflows))]
        public void Differences_are_only_the_accepted_corrections(string file, string primary)
        {
            var reading = WorkflowXamlAnalyzer.Read(Xaml(file), primary);
            var other = reading.Differences().Where(d => d.Category == XamlCorrections.Other).Select(d => d.Detail).ToList();
            Assert.True(other.Count == 0, string.Join("\n", other));
        }

        [Theory]
        [MemberData(nameof(Workflows))]
        public void Nothing_given_by_the_former_reader_is_lost(string file, string primary)
        {
            var legacy = LegacyWorkflowXamlParser.Parse(Xaml(file), primary);
            var current = WorkflowXamlAnalyzer.Analyze(Xaml(file), primary);
            Assert.Equal(legacy.ParseFailed, current.ParseFailed);
            Assert.Equal(legacy.Reads.ToList(), current.Reads.Take(legacy.Reads.Count).ToList());
            Assert.Equal(legacy.WriteGroups.Select(Key), current.WriteGroups.Take(legacy.WriteGroups.Count).Select(Key));
            Assert.Equal(legacy.ChildWorkflowCalls.Select(c => c.Id), current.ChildWorkflowCalls.Select(c => c.Id));
            Assert.Equal(legacy.CustomActivityCalls.Select(c => c.TypeName), current.CustomActivityCalls.Take(legacy.CustomActivityCalls.Count).Select(c => c.TypeName));
            Assert.Equal(Json(legacy.Updates), Json(current.Updates));
            Assert.Equal(Json(legacy.Creates), Json(current.Creates));
            Assert.Equal(legacy.BusinessRuleSets.ToList(), current.BusinessRuleSets.ToList());
        }

        [Fact]
        public void Empty_and_invalid_xaml_give_the_same_analysis()
        {
            foreach (var xaml in new[] { null, "", "   ", "<not xml", "<Activity />" })
                Assert.Equal(Json(LegacyWorkflowXamlParser.Parse(xaml, "account")), Json(WorkflowXamlAnalyzer.Analyze(xaml, "account")));
        }

        // ---- One test per correction (CHANGELOG, "Workflow reading corrections") ----

        [Fact]
        public void Correction_1_compared_values_set_through_a_variable_are_kept()
        {
            var reading = WorkflowXamlAnalyzer.Read(Xaml("wmref-07-account-credit-hold-categorize.xaml"), "account");
            var legacy = reading.Legacy.WriteGroups.First().Condition;
            var current = reading.Analysis.WriteGroups.First().Condition;
            Assert.Empty(legacy.Values);
            Assert.Equal(new[] { "true" }, current.Values);
            Assert.True(current.Evaluate(new Dictionary<string, object> { ["creditonhold"] = "true" }));
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.ConditionValues);
        }

        [Fact]
        public void Correction_2_the_otherwise_branch_is_the_negation_of_the_previous_branches()
        {
            var reading = WorkflowXamlAnalyzer.Read(Xaml("syn-02-conditions.xaml"), "account");
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.OtherwiseBranch);
            Assert.DoesNotContain(reading.Analysis.WriteGroups, g => Unknowns(g.Condition).Contains("True"));
            Assert.Contains(reading.Legacy.WriteGroups, g => Unknowns(g.Condition).Contains("True"));
        }

        /// <summary>Case found on a real environment (PopulateDeactivatedOnForCase): an "Otherwise, if" branch.</summary>
        [Fact]
        public void Correction_2_an_otherwise_if_branch_carries_the_negation_of_the_previous_branches()
        {
            var legacy = ConditionNode.Compare("statecode", "NotEqual");
            var merged = ConditionNode.And(new[] { ConditionNode.Compare("statecode", "NotEqual", "1"), ConditionNode.Not(ConditionNode.Compare("statecode", "Equal", "1")) });
            var categories = XamlReading.Explain(legacy, merged);
            Assert.NotNull(categories);
            Assert.Contains(XamlCorrections.OtherwiseBranch, categories);
            Assert.Contains(XamlCorrections.ConditionValues, categories);
            Assert.False(merged.Evaluate(new Dictionary<string, object> { ["statecode"] = "1" }));
            Assert.True(merged.Evaluate(new Dictionary<string, object> { ["statecode"] = "2" }));

            // Anything else stays a defect: another column, or a negation added where the former reader had another condition.
            Assert.Null(XamlReading.Explain(legacy, ConditionNode.Compare("statuscode", "NotEqual", "1")));
            Assert.Null(XamlReading.Explain(ConditionNode.Compare("statecode", "Equal", "1"), ConditionNode.Compare("statecode", "Equal", "2")));
        }

        [Fact]
        public void Correction_3_a_timeout_wait_is_an_unknown_wait_condition()
        {
            var reading = WorkflowXamlAnalyzer.Read(Xaml("wmref-11-account-create-timed-waits.xaml"), "account");
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.TimeoutWait);
            Assert.Contains(reading.Legacy.WriteGroups, g => Unknowns(g.Condition).Any(t => t.StartsWith("WaitTimeoutStep")));
            Assert.All(reading.Analysis.WriteGroups, g => Assert.DoesNotContain(Unknowns(g.Condition), t => t.StartsWith("WaitTimeoutStep")));
            // The column read for the timeout (createdon) is not given by the library: it is kept from the former reader.
            Assert.Contains("createdon", reading.Analysis.Reads);
            Assert.Contains("read createdon", reading.Kept);
        }

        [Fact]
        public void Correction_4_custom_activities_called_through_an_activity_reference_are_detected()
        {
            var reading = WorkflowXamlAnalyzer.Read(Xaml("syn-03-waits-custom-v5.xaml"), "account");
            Assert.DoesNotContain("WMRef.Activities.CalculateDiscount", reading.Legacy.CustomActivities);
            Assert.Contains("WMRef.Activities.CalculateDiscount", reading.Analysis.CustomActivities);
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.CustomActivity);
        }

        private static IEnumerable<string> Unknowns(ConditionNode c)
            => c == null ? Enumerable.Empty<string>() : c.Kind == ConditionKind.Unknown ? new[] { c.Text } : c.Children.SelectMany(Unknowns);

        private static string Key(WriteGroup g) => $"{g.Entity}|{g.Operation}|{string.Join(",", g.Columns)}";

        private static string Json(object value) => JsonConvert.SerializeObject(value, JsonExporter.Settings);
    }
}

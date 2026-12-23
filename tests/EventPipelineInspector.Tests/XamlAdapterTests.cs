using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EventPipelineInspector.Compare;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;
using Newtonsoft.Json;
using Xunit;

namespace EventPipelineInspector.Tests
{
    /// <summary>
    /// Classic workflows, business rules and calculated columns read with Xrm.Workflow.Core only: compared with the former
    /// XAML reader of the tool (<see cref="FormerXamlReader"/>, frozen, the reference), every difference is one of the
    /// accepted corrections, and nothing the former reader gave is lost.
    /// </summary>
    public class XamlAdapterTests
    {
        public static IEnumerable<object[]> Definitions()
            => GoldenMasterTests.XamlFiles().SelectMany(f => new[] { "account", "contact" }.Select(p => new object[] { Path.GetFileName(f), p }));

        private static string Xaml(string file) => File.ReadAllText(GoldenMasterTests.XamlFiles().Single(f => Path.GetFileName(f) == file));

        [Theory]
        [MemberData(nameof(Definitions))]
        public void Differences_are_only_the_accepted_corrections(string file, string primary)
        {
            var defects = XamlReading.Read(Xaml(file), primary).Differences()
                .Where(d => !XamlCorrections.Accepted.Contains(d.Category)).Select(d => d.Category + ": " + d.Detail).ToList();
            Assert.True(defects.Count == 0, string.Join("\n", defects));
        }

        [Theory]
        [MemberData(nameof(Definitions))]
        public void Nothing_given_by_the_former_reader_is_lost(string file, string primary)
        {
            var reading = XamlReading.Read(Xaml(file), primary);
            Assert.Empty(reading.Lost);
            Assert.Equal(reading.Legacy.ParseFailed, reading.Analysis.ParseFailed);
            Assert.Equal(reading.Legacy.Reads.OrderBy(r => r), reading.Analysis.Reads.OrderBy(r => r));
            Assert.Equal(reading.Legacy.BusinessRuleSets.OrderBy(r => r), reading.Analysis.BusinessRuleSets.OrderBy(r => r));
        }

        [Fact]
        public void Empty_and_invalid_xaml_give_the_same_analysis()
        {
            foreach (var xaml in new[] { null, "", "   ", "<not xml", "<Activity />" })
                Assert.Equal(Json(FormerXamlReader.Parse(xaml, "account")), Json(WorkflowXamlAnalyzer.Analyze(xaml, "account")));
        }

        // ---- One test per correction (CHANGELOG, "reading corrections") ----

        [Fact]
        public void Correction_1_compared_values_set_through_a_variable_are_kept()
        {
            var reading = XamlReading.Read(Xaml("wmref-07-account-credit-hold-categorize.xaml"), "account");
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
            var reading = XamlReading.Read(Xaml("syn-02-conditions.xaml"), "account");
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.OtherwiseBranch);
            Assert.DoesNotContain(reading.Analysis.WriteGroups, g => Unknowns(g.Condition).Contains("True"));
            Assert.Contains(reading.Legacy.WriteGroups, g => Unknowns(g.Condition).Contains("True"));
        }

        /// <summary>Case found on a real environment (PopulateDeactivatedOnForCase): an "Otherwise, if" branch.</summary>
        [Fact]
        public void Correction_2_an_otherwise_if_branch_carries_the_negation_of_the_previous_branches()
        {
            var legacy = ConditionNode.Compare("statecode", "NotEqual");
            var current = ConditionNode.And(new[] { ConditionNode.Compare("statecode", "NotEqual", "1"), ConditionNode.Not(ConditionNode.Compare("statecode", "Equal", "1")) });
            var categories = XamlReading.Explain(legacy, current);
            Assert.NotNull(categories);
            Assert.Contains(XamlCorrections.OtherwiseBranch, categories);
            Assert.Contains(XamlCorrections.ConditionValues, categories);
            Assert.False(current.Evaluate(new Dictionary<string, object> { ["statecode"] = "1" }));
            Assert.True(current.Evaluate(new Dictionary<string, object> { ["statecode"] = "2" }));

            // Anything else stays a defect: another column, or a negation added where the former reader had another condition.
            Assert.Null(XamlReading.Explain(legacy, ConditionNode.Compare("statuscode", "NotEqual", "1")));
            Assert.Null(XamlReading.Explain(ConditionNode.Compare("statecode", "Equal", "1"), ConditionNode.Compare("statecode", "Equal", "2")));
        }

        [Fact]
        public void Correction_3_a_timeout_wait_is_an_unknown_wait_condition()
        {
            var reading = XamlReading.Read(Xaml("wmref-11-account-create-timed-waits.xaml"), "account");
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.TimeoutWait);
            Assert.Contains(reading.Legacy.WriteGroups, g => Unknowns(g.Condition).Any(t => t.StartsWith("WaitTimeoutStep")));
            Assert.All(reading.Analysis.WriteGroups, g => Assert.DoesNotContain(Unknowns(g.Condition), t => t.StartsWith("WaitTimeoutStep")));
        }

        [Fact]
        public void Correction_4_custom_activities_called_through_an_activity_reference_are_detected()
        {
            var reading = XamlReading.Read(Xaml("syn-03-waits-custom-v5.xaml"), "account");
            Assert.DoesNotContain("WMRef.Activities.CalculateDiscount", reading.Legacy.CustomActivities);
            Assert.Contains("WMRef.Activities.CalculateDiscount", reading.Analysis.CustomActivities);
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.CustomActivity);
        }

        /// <summary>Business rule: "fax" is set in the Otherwise branch; the former reader gave it the condition of the first branch.</summary>
        [Fact]
        public void Correction_5_a_column_set_in_the_otherwise_branch_of_a_business_rule_carries_its_condition()
        {
            var reading = XamlReading.Read(Xaml("br-03-set-entity-property-without-update.xaml"), "account");
            var fax = reading.Analysis.WriteGroups.Single(g => g.Columns.Contains("fax")).Condition;
            var description = reading.Analysis.WriteGroups.Single(g => g.Columns.Contains("description")).Condition;
            Assert.True(description.Evaluate(new Dictionary<string, object> { ["name"] = "Contoso" }));
            Assert.False(fax.Evaluate(new Dictionary<string, object> { ["name"] = "Contoso" }));
            Assert.True(fax.Evaluate(new Dictionary<string, object> { ["name"] = null }));
            Assert.True(reading.Legacy.WriteGroups.Single(g => g.Columns.Contains("fax")).Condition.Evaluate(new Dictionary<string, object> { ["name"] = "Contoso" }));
            Assert.Contains(reading.Differences(), d => d.Category == XamlCorrections.ImplicitSetBranch);
        }

        // ---- Fixes of Xrm.Workflow.Core 1.2026.12.24 ----

        /// <summary>1.2026.12.23 read the date of a wait on the inner wait: the column of the outer one (createdon) was missing.</summary>
        [Fact]
        public void The_date_of_nested_waits_is_read_on_each_wait()
        {
            var xaml = Xaml("wmref-11-account-create-timed-waits.xaml");
            var steps = Xrm.Workflow.Core.Parsing.WorkflowXamlParser.Parse(xaml, "account").Steps;
            var outer = Assert.IsType<Xrm.Workflow.Core.Model.WaitStep>(Assert.Single(steps));
            var inner = Assert.Single(outer.Steps.OfType<Xrm.Workflow.Core.Model.WaitStep>());
            Assert.Contains(outer.Until.Fields, f => f.Attribute == "createdon");
            Assert.DoesNotContain(inner.Until.Fields, f => f.Attribute == "createdon");

            var analysis = WorkflowXamlAnalyzer.Analyze(xaml, "account");
            Assert.Contains("createdon", analysis.Reads);
            Assert.Equal("?[wait]", analysis.WriteGroups.Single(g => g.Columns.Contains("description")).Condition.ToString());
            Assert.Equal("(?[wait] AND ?[wait])", analysis.WriteGroups.Single(g => g.Entity == "task").Condition.ToString());
        }

        /// <summary>1.2026.12.23 lost the steps of the other branch of a wait: the update of the account name was missing.</summary>
        [Fact]
        public void The_steps_of_the_other_branch_of_a_wait_are_read()
        {
            var analysis = WorkflowXamlAnalyzer.Analyze(Xaml("wf-02-related-update-in-wait.xaml"), "account");
            var waited = analysis.WriteGroups.Single(g => g.Entity == "contact");
            var other = analysis.WriteGroups.Single(g => g.Entity == "account" && g.Columns.SequenceEqual(new[] { "name" }));
            Assert.Equal("(statuscode In 1|2 AND ?[wait])", waited.Condition.ToString());
            Assert.Equal("(NOT statuscode In 1|2 AND ?[wait])", other.Condition.ToString());
            Assert.Contains("name", analysis.Updates["account"]);
        }

        [Fact]
        public void A_business_rule_sets_only_columns_of_its_own_table()
        {
            var analysis = WorkflowXamlAnalyzer.Analyze(Xaml("br-04-attribute-name-and-other-table.xaml"), "account");
            Assert.Equal(new[] { "address1_city", "address1_country" }, analysis.BusinessRuleSets.OrderBy(c => c));
            Assert.All(analysis.WriteGroups, g => Assert.Equal("account", g.Entity));
        }

        private static IEnumerable<string> Unknowns(ConditionNode c)
            => c == null ? Enumerable.Empty<string>() : c.Kind == ConditionKind.Unknown ? new[] { c.Text } : c.Children.SelectMany(Unknowns);

        private static string Json(object value) => JsonConvert.SerializeObject(value, JsonExporter.Settings);
    }
}

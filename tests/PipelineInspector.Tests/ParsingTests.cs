using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xrm.Sdk;
using PipelineInspector.Core.Parsing;
using Xunit;

namespace PipelineInspector.Tests
{
    public class ParsingTests
    {
        private static string Data(string file) => File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", file));

        [Fact]
        public void Workflow_xaml_reads_conditions_and_writes()
        {
            var result = WorkflowXamlParser.Parse(Data("workflow-update.xaml"), "account");

            Assert.False(result.ParseFailed);
            Assert.Equal(new[] { "revenue" }, result.Reads.ToArray());
            Assert.Equal(new[] { "creditonhold", "customertypecode" }, result.Updates["account"].OrderBy(c => c).ToArray());
            Assert.Equal(new[] { "description" }, result.Updates["contact"].ToArray());
            Assert.True(result.Creates.ContainsKey("task"));
            Assert.Single(result.ChildWorkflows);
            Assert.Contains("Contoso.Workflows.ComputeScore", result.CustomActivities);
            Assert.DoesNotContain(result.CustomActivities, a => a.StartsWith("Microsoft."));
        }

        [Fact]
        public void Workflow_xaml_invalid_is_reported()
        {
            Assert.True(WorkflowXamlParser.Parse("<not xml", "account").ParseFailed);
            Assert.False(WorkflowXamlParser.Parse(null, "account").ParseFailed);
        }

        [Fact]
        public void Flow_clientdata_reads_trigger_and_nested_actions()
        {
            var flow = FlowClientDataParser.Parse(Data("flow-clientdata.json"));

            var trigger = Assert.Single(flow.Triggers);
            Assert.Equal("account", trigger.EntityName);
            Assert.Equal(4, trigger.MessageCode);
            Assert.Equal(new[] { "revenue", "creditlimit" }, trigger.FilteringAttributes);
            Assert.Equal("revenue gt 1000000", trigger.FilterExpression);
            Assert.Equal(4, trigger.Scope);
            Assert.Equal(3, trigger.RunAs);
            Assert.Single(trigger.TriggerConditions);

            var update = flow.Writes.Single(w => w.Operation == "Update" && w.EntityName == "accounts");
            Assert.Equal(new[] { "description", "primarycontactid" }, update.Columns.OrderBy(c => c).ToArray());
            Assert.Contains(flow.Writes, w => w.Operation == "Create" && w.EntityName == "tasks");
            Assert.Contains(flow.Writes, w => w.Operation == "Update" && w.EntityName == "contacts" && w.Columns.Contains("jobtitle"));
        }

        [Theory]
        [InlineData(1, "Create")]
        [InlineData(4, "Create,Update")]
        [InlineData(6, "Update,Delete")]
        [InlineData(7, "Create,Update,Delete")]
        public void Callback_message_codes(int code, string expected)
            => Assert.Equal(expected, string.Join(",", FlowClientDataParser.Messages(code)));

        [Fact]
        public void OData_filter_is_three_valued()
        {
            var values = new Dictionary<string, object> { ["revenue"] = "2000000", ["name"] = "Contoso", ["statecode"] = "0" };

            Assert.True(ODataFilterEvaluator.Evaluate("revenue gt 1000000", values));
            Assert.False(ODataFilterEvaluator.Evaluate("revenue gt 1000000 and statecode eq 1", values));
            Assert.True(ODataFilterEvaluator.Evaluate("(revenue lt 10 or contains(name,'tos')) and not (statecode eq 1)", values));
            Assert.Null(ODataFilterEvaluator.Evaluate("creditlimit gt 0", values));
            Assert.True(ODataFilterEvaluator.Evaluate("creditlimit gt 0 or revenue gt 0", values));
            Assert.Null(ODataFilterEvaluator.Evaluate("revenue gt", values));
            Assert.Equal(new[] { "revenue", "name", "parentaccountid" }, ODataFilterEvaluator.Columns("revenue gt 1 and startswith(name,'A') and _parentaccountid_value ne null"));
        }

        [Fact]
        public void Assembly_scan_finds_columns_written_on_entities()
        {
            var bytes = File.ReadAllBytes(typeof(FakeAccountPlugin).Assembly.Location);
            var columns = new HashSet<string> { "creditlimit", "revenue", "description", "name" };
            var scan = AssemblyScanner.Scan(bytes, e => e == "account" || e == "contact", (e, c) => columns.Contains(c));

            var result = scan[typeof(FakeAccountPlugin).FullName];
            Assert.Contains("creditlimit", result.WrittenColumns[""]);
            Assert.DoesNotContain("revenue", result.WrittenColumns[""]); // only read
            Assert.Contains("description", result.WrittenColumns["contact"]);
            Assert.Contains("Update", result.ServiceCalls);
            Assert.Contains("revenue", result.Literals);
        }
    }

    /// <summary>Plugin-like code scanned by <see cref="ParsingTests.Assembly_scan_finds_columns_written_on_entities"/>.</summary>
    public class FakeAccountPlugin
    {
        public void Execute(Entity target, IOrganizationService service)
        {
            var revenue = target.GetAttributeValue<Money>("revenue");
            target["creditlimit"] = new Money(revenue == null ? 0 : revenue.Value / 10);

            var contact = new Entity("contact", Guid.NewGuid());
            contact["description"] = "Key account";
            service.Update(contact);
        }
    }
}

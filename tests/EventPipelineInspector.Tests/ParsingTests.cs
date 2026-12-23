using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xrm.Sdk;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;
using EventPipelineInspector.Core.Sources;
using EventPipelineInspector.Dataverse;
using EventPipelineInspector.Scanning;
using Xunit;

namespace EventPipelineInspector.Tests
{
    public class ParsingTests
    {
        private static string Data(string file) => File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", file));

        [Fact]
        public void Workflow_xaml_reads_conditions_and_writes()
        {
            var result = WorkflowXamlAnalyzer.Analyze(Data("workflow-update.xaml"), "account");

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
            Assert.True(WorkflowXamlAnalyzer.Analyze("<not xml", "account").ParseFailed);
            Assert.False(WorkflowXamlAnalyzer.Analyze(null, "account").ParseFailed);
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
            Assert.True(result.UsesDepth);
            Assert.False(result.UsesPreImage);
        }

        [Fact]
        public void Workflow_xaml_writes_carry_the_condition_of_their_branch()
        {
            var result = WorkflowXamlAnalyzer.Analyze(Data("workflow-conditional.xaml"), "account");

            var then = result.WriteGroups.Single(g => g.Columns.Contains("customertypecode"));
            var otherwise = result.WriteGroups.Single(g => g.Columns.Contains("creditonhold"));
            Assert.Equal("(revenue GreaterThan 1000000 AND industrycode Equal 7)", then.Condition.ToString());
            Assert.Equal(ConditionKind.Not, otherwise.Condition.Kind);

            var samples = new Dictionary<string, object> { ["revenue"] = "2000000", ["industrycode"] = "7" };
            Assert.True(then.Condition.Evaluate(samples));
            Assert.False(otherwise.Condition.Evaluate(samples));
            Assert.Null(then.Condition.Evaluate(new Dictionary<string, object> { ["revenue"] = "2000000" }));
            Assert.False(then.Condition.Evaluate(new Dictionary<string, object> { ["revenue"] = "10" }));

            Assert.Contains("revenue", result.Reads);
            Assert.Contains("industrycode", result.Reads);
            var child = Assert.Single(result.ChildWorkflowCalls);
            Assert.NotNull(child.Condition);
            var activity = Assert.Single(result.CustomActivityCalls);
            Assert.Equal("Contoso.Workflows.ComputeScore", activity.TypeName);
            Assert.Equal(ConditionKind.Not, activity.Condition.Kind);
        }

        [Fact]
        public void Child_workflows_are_followed_with_the_condition_of_the_call()
        {
            var childId = new Guid("b0a1c2d3-0000-4000-8000-123456789abc");
            var child = new WorkflowRecord { Id = childId, Name = "Child: notify", PrimaryEntity = "account", Xaml = Data("workflow-update.xaml") };
            var analysis = WorkflowXamlAnalyzer.Analyze(Data("workflow-conditional.xaml"), "account");
            var groups = WorkflowNodes.WriteGroups(analysis, "account", new Dictionary<Guid, WorkflowRecord> { [childId] = child }, new HashSet<Guid>());

            var fromChild = groups.Where(g => g.Via == "Child: notify").ToList();
            Assert.Contains(fromChild, g => g.Entity == "contact" && g.Columns.Contains("description"));
            Assert.Contains(fromChild, g => g.Operation == "Create" && g.Entity == "task");
            Assert.All(fromChild, g => Assert.NotNull(g.Condition)); // started inside the "Then" branch
            Assert.Contains(groups, g => g.UnknownColumns && g.Via == "Contoso.Workflows.ComputeScore");
        }

        [Fact]
        public void Flow_writes_carry_if_and_switch_conditions()
        {
            var flow = FlowClientDataParser.Parse(Data("flow-clientdata.json"));

            var update = flow.Writes.Single(w => w.EntityName == "accounts");
            var create = flow.Writes.Single(w => w.Operation == "Create");
            var contact = flow.Writes.Single(w => w.EntityName == "contacts");
            Assert.Equal("revenue GreaterThan 5000000", update.Condition.ToString());
            Assert.Equal(ConditionKind.Not, create.Condition.Kind);
            Assert.Null(contact.Condition);

            var big = new Dictionary<string, object> { ["revenue"] = "9000000", ["name"] = "Contoso" };
            Assert.True(update.Condition.Evaluate(big));
            Assert.False(create.Condition.Evaluate(big));

            // Trigger condition: @not(equals(triggerOutputs()?['body/name'], 'Test'))
            var trigger = flow.Triggers.Single().TriggerCondition;
            Assert.True(trigger.Evaluate(big));
            Assert.False(trigger.Evaluate(new Dictionary<string, object> { ["name"] = "Test" }));
            Assert.Null(trigger.Evaluate(new Dictionary<string, object>()));
        }

        [Theory]
        [InlineData("@equals(triggerBody()?['statuscode'], 3)", "statuscode", "3", true)]
        [InlineData("@greater(triggerOutputs()?['body/revenue'], 100)", "revenue", "50", false)]
        [InlineData("@less(10, triggerOutputs()?['body/revenue'])", "revenue", "50", true)]
        [InlineData("@and(startsWith(triggerBody()?['name'], 'Con'), not(empty(triggerBody()?['name'])))", "name", "Contoso", true)]
        [InlineData("@equals(triggerOutputs()?['body/_parentaccountid_value'], null)", "parentaccountid", "", true)]
        public void Flow_expressions_are_evaluated(string expression, string column, string value, bool expected)
        {
            var condition = FlowExpressionParser.FromString(expression);
            Assert.Equal(expected, condition.Evaluate(new Dictionary<string, object> { [column] = value }));
        }

        [Fact]
        public void Unsupported_flow_expressions_are_unknown()
        {
            var condition = FlowExpressionParser.FromString("@equals(variables('x'), 1)");
            Assert.Equal(ConditionKind.Unknown, condition.Kind);
            Assert.Null(condition.Evaluate(new Dictionary<string, object> { ["x"] = "1" }));
        }
    }

    /// <summary>Plugin-like code scanned by <see cref="ParsingTests.Assembly_scan_finds_columns_written_on_entities"/>.</summary>
    public class FakeAccountPlugin
    {
        public void Execute(IPluginExecutionContext context, Entity target, IOrganizationService service)
        {
            if (context.Depth > 1) return;
            var revenue = target.GetAttributeValue<Money>("revenue");
            target["creditlimit"] = new Money(revenue == null ? 0 : revenue.Value / 10);

            var contact = new Entity("contact", Guid.NewGuid());
            contact["description"] = "Key account";
            service.Update(contact);
        }
    }
}

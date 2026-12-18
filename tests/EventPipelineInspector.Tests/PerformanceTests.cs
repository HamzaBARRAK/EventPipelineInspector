using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using Xunit;
using Xunit.Abstractions;

namespace EventPipelineInspector.Tests
{
    public class PerformanceTests
    {
        private readonly ITestOutputHelper output;

        public PerformanceTests(ITestOutputHelper output)
        {
            this.output = output;
            Core.Localization.L.Language = "en";
        }

        /// <summary>Volume of a Dynamics 365 environment with the first-party apps: ~25,000 Microsoft steps.</summary>
        internal static EnvironmentSnapshot LargeEnvironment(int tables = 900, int stepsPerTable = 26, int genericSteps = 300)
        {
            var messages = new[] { "Create", "Update", "Delete", "Retrieve", "RetrieveMultiple", "Assign", "SetState", "Associate", "Disassociate", "GrantAccess", "Merge", "QualifyLead" };
            var random = new Random(42);
            var snapshot = new EnvironmentSnapshot { EnvironmentName = "Large", OrganizationId = Guid.NewGuid() };
            for (var t = 0; t < tables; t++)
            {
                var entity = t == 0 ? "account" : $"msdyn_table{t}";
                for (var s = 0; s < stepsPerTable; s++)
                    snapshot.Nodes.Add(Step(entity, messages[random.Next(messages.Length)], random, microsoft: s > 2));
            }
            for (var s = 0; s < genericSteps; s++)
                snapshot.Nodes.Add(Step("*", messages[random.Next(5)], random, microsoft: true));
            return snapshot;
        }

        private static EventNode Step(string entity, string message, Random random, bool microsoft) => new EventNode
        {
            Id = Guid.NewGuid(),
            Kind = EventKind.PluginStep,
            Name = $"Microsoft.Dynamics.Step{random.Next(100000)}",
            TypeName = "Microsoft.Dynamics.Plugin",
            Entity = entity,
            Message = message,
            Stage = random.Next(2) == 0 ? 20 : 40,
            RegisteredStage = 20,
            Mode = random.Next(4) == 0 ? ExecutionMode.Async : ExecutionMode.Sync,
            Rank = random.Next(3),
            State = NodeState.Active,
            IsMicrosoft = microsoft,
            // Writes of Microsoft steps are never scanned or annotated
            Writes = microsoft ? new List<string>() : new List<string> { "description", "modifiedon" }
        };

        [Fact]
        public void Navigation_tree_of_a_large_environment_is_fast()
        {
            var snapshot = LargeEnvironment();
            var all = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true, IncludeInformational = true, IncludeClientScripts = true };

            var watch = Stopwatch.StartNew();
            var tree = NavigationSummary.Build(snapshot, new EventGraphBuilder(), new RuleEngine(), new RuleSettings(), all, all);
            watch.Stop();
            output.WriteLine($"{snapshot.Nodes.Count} nodes, {tree.Count} tables, {tree.Sum(t => t.Messages.Count)} messages: {watch.ElapsedMilliseconds} ms");

            Assert.Equal(900, tree.Count(t => t.Entity != "*"));
            // 17 s on the UI thread before the fix; ~2 s now (in the background)
            Assert.True(watch.ElapsedMilliseconds < 8000, $"{watch.ElapsedMilliseconds} ms");
        }
    }
}

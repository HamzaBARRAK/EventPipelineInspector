using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using Newtonsoft.Json;
using Xunit;
using Xunit.Abstractions;

namespace EventPipelineInspector.Tests
{
    /// <summary>Additions of the phase 2 of the core package (Audit 360): none of them changes what the tool shows.</summary>
    public class ApiAdditionsTests
    {
        private readonly ITestOutputHelper output;

        public ApiAdditionsTests(ITestOutputHelper output)
        {
            this.output = output;
            Core.Localization.L.Language = "en";
        }

        private static readonly PipelineQuery All = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };

        // ---------- CoreVersion ----------

        [Fact]
        public void The_core_version_is_the_package_version()
        {
            Assert.Matches(@"^1\.\d{4}\.\d{1,2}\.\d{1,2}$", EventGraphBuilder.CoreVersion);
            // Same value here; once merged into a host, ToolVersion is the host's version and CoreVersion does not change.
            Assert.Equal(EventGraphBuilder.ToolVersion, EventGraphBuilder.CoreVersion);
        }

        // ---------- Fingerprint ----------

        [Fact]
        public void The_fingerprint_depends_on_the_core_version_the_rules_and_the_settings_that_change_the_alerts()
        {
            var rules = new RuleEngine();
            var reference = rules.Fingerprint(new RuleSettings());
            Assert.StartsWith(EventGraphBuilder.CoreVersion + "-", reference);
            Assert.Matches("^[0-9.]+-[0-9a-f]{16}$", reference);
            Assert.Equal(reference, new RuleEngine().Fingerprint(new RuleSettings()));
            Assert.Equal(reference, rules.Fingerprint(null));

            // Pinned: a change of this value means the fingerprint changed for every audit already stored.
            Assert.Equal("0.0.0-897d56ccdafe4a07", rules.Fingerprint(new RuleSettings(), "0.0.0"));
            Assert.NotEqual(reference, rules.Fingerprint(new RuleSettings(), "9.9.9.9"));

            foreach (var change in new Action<RuleSettings>[]
            {
                s => s.SlowPluginThresholdMs = 1000,
                s => s.FailureRateThreshold = 0.1,
                s => s.MinimumExecutionsForFailureRate = 5,
                s => s.IgnoredPrefixes.Add("contoso_"),
                s => s.DisabledRules.Add("A14"),
                s => s.SeverityOverrides["A02"] = Severity.Info,
                s => s.Ignore(Guid.NewGuid(), "A02:x"),
                s => s.MaxSimulationWaves = 4,
                s => s.AssumeUnknownWrites = false,
                s => s.ScanAssemblies = false,
                s => s.CheckComponentLayers = false
            })
            {
                var settings = new RuleSettings();
                change(settings);
                Assert.NotEqual(reference, rules.Fingerprint(settings));
            }

            // Order, case of the codes, display settings: same analysis.
            var same = new RuleSettings { Language = "fr", AnnotationsPath = @"C:\x.json" };
            same.IgnoredPrefixes.Reverse();
            same.LastSelection[Guid.NewGuid()] = new[] { "account", "Update" };
            Assert.Equal(reference, rules.Fingerprint(same));
            var a = new RuleSettings { DisabledRules = { "A14", "a02" } };
            var b = new RuleSettings { DisabledRules = { "A02", "A14" } };
            Assert.Equal(rules.Fingerprint(a), rules.Fingerprint(b));
        }

        [Fact]
        public void A_rule_added_by_the_caller_changes_the_fingerprint()
        {
            Assert.NotEqual(new RuleEngine().Fingerprint(null), new RuleEngine(typeof(ApiAdditionsTests).Assembly).Fingerprint(null));
        }

        /// <summary>Found by <see cref="RuleEngine"/> in the test assembly only.</summary>
        public class Z99TestRule : AlertRuleBase
        {
            public override string Code => "Z99";
            public override Severity DefaultSeverity => Severity.Info;
            public override IEnumerable<Alert> Evaluate(EventGraph graph, RuleSettings settings) => Enumerable.Empty<Alert>();
        }

        // ---------- Facts of the alerts ----------

        private static EventNode Looping(string name, bool guarded, ConditionNode condition)
        {
            var node = new EventNode
            {
                Id = Guid.NewGuid(), Kind = EventKind.PluginStep, Name = name, Entity = "account", Message = "Update", Stage = 40, RegisteredStage = 40,
                Mode = ExecutionMode.Sync, State = NodeState.Active, FilteringAttributes = { "new_x" }, Writes = { "new_x" }, HasDepthGuard = guarded,
                WritesSource = WritesSource.Annotation
            };
            if (condition != null) node.WriteGroups.Add(new WriteGroup { Entity = "account", Columns = { "new_x" }, Condition = condition });
            return node;
        }

        [Fact]
        public void A01_of_a_graph_gives_its_facts_whatever_the_language()
        {
            var graph = new EventGraph
            {
                Entity = "account", Message = "Update",
                Nodes = { Looping("plain", false, null), Looping("guarded", true, null), Looping("conditional", false, ConditionNode.Compare("revenue", "GreaterThan", "10")) }
            };
            Dictionary<string, string> Facts(string name) => new RuleEngine().Evaluate(graph, null)
                .Single(a => a.Code == "A01" && a.NodeKeys.Count == 1 && a.NodeKeys[0] == graph.Nodes.Single(n => n.Name == name).Key).Facts;

            Assert.Equal("false", Facts("plain")[AlertFacts.Guarded]);
            Assert.Equal("false", Facts("plain")[AlertFacts.Conditional]);
            Assert.Equal("true", Facts("guarded")[AlertFacts.Guarded]);
            Assert.Equal("false", Facts("guarded")[AlertFacts.Conditional]);
            Assert.Equal("false", Facts("conditional")[AlertFacts.Guarded]);
            Assert.Equal("true", Facts("conditional")[AlertFacts.Conditional]);
            Assert.False(Facts("plain").ContainsKey(AlertFacts.Wave));

            var english = new RuleEngine().Evaluate(graph, null).Select(a => a.IgnoreKey + JsonConvert.SerializeObject(a.Facts)).ToList();
            try
            {
                Core.Localization.L.Language = "fr";
                Assert.Equal(english, new RuleEngine().Evaluate(graph, null).Select(a => a.IgnoreKey + JsonConvert.SerializeObject(a.Facts)));
            }
            finally { Core.Localization.L.Language = "en"; }

            // The other rules give no fact for now.
            Assert.All(new RuleEngine().Evaluate(graph, null).Where(a => a.Code != "A01"), a => Assert.Empty(a.Facts));
        }

        [Fact]
        public void A01_of_a_simulation_gives_its_facts()
        {
            var snapshot = SweepEnvironment(tables: 2, stepsPerTable: 5, loopEvery: 1);
            var looping = AllColumnsSweep.Run(snapshot, null, null, new SweepOptions { Messages = { "Update" }, KeepResults = true }).Entries.First();
            var alert = Assert.Single(looping.Alerts, a => a.Code == "A01");
            Assert.Equal("false", alert.Facts[AlertFacts.Guarded]);
            Assert.Equal("false", alert.Facts[AlertFacts.Conditional]);
            Assert.Equal("false", alert.Facts[AlertFacts.DepthLimitReached]);
            Assert.Equal(looping.Result.LoopDetectedAtWave.ToString(), alert.Facts[AlertFacts.Wave]);
            Assert.Equal(alert.Wave.ToString(), alert.Facts[AlertFacts.Wave]);

            var limited = AllColumnsSweep.Run(snapshot, null, null, new SweepOptions { Messages = { "Update" }, MaxWaves = 1 }).Entries.First();
            Assert.Equal("true", Assert.Single(limited.Alerts, a => a.Code == "A01").Facts[AlertFacts.DepthLimitReached]);
        }

        [Fact]
        public void The_facts_are_not_part_of_the_document_format()
        {
            var alert = new Alert { Code = "A01", Facts = { [AlertFacts.Guarded] = "true" } };
            var json = JsonConvert.SerializeObject(alert, JsonExporter.Settings);
            Assert.DoesNotContain("Facts", json);
            Assert.DoesNotContain("guarded", json);
            Assert.Empty(JsonConvert.DeserializeObject<Alert>(json, JsonExporter.Settings).Facts);
        }

        // ---------- Origin ----------

        [Fact]
        public void The_caller_marks_the_origin_of_the_nodes()
        {
            var snapshot = DemoEnvironment.Create();
            var settings = new RuleSettings();
            var target = snapshot.Nodes.First(n => !n.IsMicrosoft && n.Entity == "account");
            var microsoft = snapshot.Nodes.First(n => n != target && n.Entity == "account");
            microsoft.IsMicrosoft = true;
            var untouched = snapshot.Nodes.Where(n => n != target && n != microsoft).Select(n => (n, n.IsMicrosoft)).ToList();

            EventGraphBuilder.ApplyOrigins(snapshot.Nodes, n => n == target ? NodeOrigin.Microsoft : n == microsoft ? NodeOrigin.ThirdParty : (NodeOrigin?)null);

            Assert.Equal(NodeOrigin.Microsoft, target.Origin);
            Assert.True(target.IsMicrosoft);
            Assert.Equal(NodeOrigin.ThirdParty, microsoft.Origin);
            Assert.False(microsoft.IsMicrosoft);
            Assert.All(untouched, u => { Assert.Null(u.n.Origin); Assert.Equal(u.IsMicrosoft, u.n.IsMicrosoft); });

            // The prefixes of the settings do not override the caller.
            microsoft.Name = "msdyn_" + microsoft.Name;
            EventGraphBuilder.ApplyMicrosoftFlag(snapshot.Nodes, settings);
            Assert.False(microsoft.IsMicrosoft);

            // The filters follow the marking; the clones made for other messages keep it.
            var graph = new EventGraphBuilder().BuildGraph(snapshot, target.Entity, target.Message, new PipelineQuery());
            Assert.DoesNotContain(graph.Nodes, n => n.Id == target.Id);
            Assert.Equal(NodeOrigin.ThirdParty, microsoft.CloneFor("Assign").Origin);
        }

        [Fact]
        public void The_origin_is_not_part_of_the_document_format()
        {
            var node = new EventNode { Id = Guid.NewGuid(), Name = "x", Origin = NodeOrigin.ThirdParty };
            var json = JsonConvert.SerializeObject(node, JsonExporter.Settings);
            Assert.DoesNotContain("Origin", json);
            Assert.DoesNotContain("ThirdParty", json);
        }

        // ---------- Document of a subgraph ----------

        [Fact]
        public void A_document_is_built_from_a_part_of_a_graph()
        {
            var snapshot = DemoEnvironment.Create();
            var graph = new EventGraphBuilder().BuildGraph(snapshot, "account", "Update", All);
            var alerts = new RuleEngine().Evaluate(graph, new RuleSettings());
            var alert = alerts.First(a => a.NodeKeys.Count > 0 && a.NodeKeys.Count < graph.Nodes.Count);
            var keys = alert.NodeKeys.Concat(new[] { "PluginStep:unknown:Update" }).Reverse().ToList();
            var before = JsonConvert.SerializeObject(new { graph, alerts }, JsonExporter.Settings);

            var document = PipelineDocument.FromSubgraph(graph, keys, alerts);

            var part = Assert.Single(document.Graphs);
            Assert.Equal(graph.Nodes.Where(n => alert.NodeKeys.Contains(n.Key)).Select(n => n.Key), part.Nodes.Select(n => n.Key));
            Assert.Equal(graph.Entity, part.Entity);
            Assert.Equal(graph.Columns.Count, part.Columns.Count);
            Assert.Contains(alert, document.Alerts);
            Assert.All(document.Alerts, a => Assert.All(a.NodeKeys, k => Assert.Contains(part.Nodes, n => n.Key == k)));
            Assert.Equal("EventPipelineInspector/1", document.Format);
            Assert.Null(document.Simulation);
            Assert.Null(document.Snapshot);
            Assert.Equal(before, JsonConvert.SerializeObject(new { graph, alerts }, JsonExporter.Settings));

            // Reopened like any document.
            var reopened = JsonExporter.Read(JsonConvert.SerializeObject(document, JsonExporter.Settings));
            Assert.Equal(part.Nodes.Select(n => n.Key), reopened.Graphs[0].Nodes.Select(n => n.Key));
            Assert.Equal(document.Alerts.Select(a => a.IgnoreKey), reopened.Alerts.Select(a => a.IgnoreKey));

            Assert.Empty(PipelineDocument.FromSubgraph(graph, null, alerts).Graphs[0].Nodes);
            Assert.Empty(PipelineDocument.FromSubgraph(graph, null, alerts).Alerts);
        }

        // ---------- All columns sweep ----------

        [Fact]
        public void The_sweep_finds_the_loops_of_every_table()
        {
            var snapshot = SweepEnvironment(tables: 20, stepsPerTable: 10, loopEvery: 5);
            var result = AllColumnsSweep.Run(snapshot, new RuleEngine(), new RuleSettings(), new SweepOptions { Messages = { "Update" }, KeepResults = true });

            Assert.True(result.Completed);
            Assert.Equal(20, result.Entries.Count);
            Assert.All(result.Entries, e => Assert.Equal("Update", e.Message));
            var looping = result.Entries.Where(e => e.Alerts.Any(a => a.Code == "A01")).Select(e => e.Entity).ToList();
            Assert.Equal(Enumerable.Range(0, 20).Where(t => t % 5 == 0).Select(Table), looping);
            Assert.All(result.Entries, e => Assert.NotNull(e.Result));
            Assert.All(result.Entries, e => Assert.True(e.Result.Request.CallerSendsAllColumns));

            // Same result as one simulation of the tool with "the caller sends every column".
            var builder = new EventGraphBuilder();
            var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, new PipelineQuery()), e => snapshot.RelationshipsOf(e, false));
            var entry = result.Entries.First(e => e.Entity == Table(5));
            var alone = engine.Simulate(new SimulationRequest { Entity = Table(5), Message = "Update", CallerSendsAllColumns = true });
            Assert.Equal(JsonConvert.SerializeObject(alone), JsonConvert.SerializeObject(entry.Result));
        }

        [Fact]
        public void The_sweep_is_limited_in_duration()
        {
            var snapshot = SweepEnvironment(tables: 200, stepsPerTable: 20, loopEvery: 3);

            var stopped = AllColumnsSweep.Run(snapshot, null, null, new SweepOptions { MaxDurationPerSimulation = TimeSpan.Zero });
            Assert.NotEmpty(stopped.Entries);
            Assert.All(stopped.Entries, e => { Assert.True(e.TimeLimitReached); Assert.Equal(0, e.Waves); Assert.Null(e.Result); });

            var watch = Stopwatch.StartNew();
            var partial = AllColumnsSweep.Run(snapshot, null, null, new SweepOptions { MaxDuration = TimeSpan.FromMilliseconds(1) });
            Assert.False(partial.Completed);
            Assert.True(partial.Skipped > 0);
            Assert.True(watch.ElapsedMilliseconds < 5000, watch.ElapsedMilliseconds + " ms");

            using (var cancel = new System.Threading.CancellationTokenSource())
            {
                cancel.Cancel();
                Assert.Throws<OperationCanceledException>(() => AllColumnsSweep.Run(snapshot, null, null, null, cancel.Token));
            }
        }

        /// <summary>Volume of the largest environment audited by Audit 360: about 71,000 steps.</summary>
        [Fact]
        public void The_sweep_of_71000_steps_is_fast()
        {
            var snapshot = SweepEnvironment(tables: 2000, stepsPerTable: 35, loopEvery: 50, genericSteps: 1000);
            Assert.InRange(snapshot.Nodes.Count, 70000, 72000);

            var watch = Stopwatch.StartNew();
            var result = AllColumnsSweep.Run(snapshot, new RuleEngine(), new RuleSettings(), new SweepOptions { MaxDuration = TimeSpan.FromMinutes(5) });
            watch.Stop();
            output.WriteLine($"{snapshot.Nodes.Count} steps, {result.Entries.Count} tables x messages, {result.Entries.Sum(e => e.Waves)} waves, "
                             + $"{result.Entries.Count(e => e.Alerts.Any(a => a.Code == "A01"))} with A01, {result.Entries.Count(e => e.TimeLimitReached)} stopped: {watch.ElapsedMilliseconds} ms");

            Assert.True(result.Completed);
            Assert.DoesNotContain(result.Entries, e => e.TimeLimitReached);
            Assert.Equal(2000, result.Entries.Count(e => e.Message == "Update"));
            Assert.Equal(40, result.Entries.Count(e => e.Message == "Update" && e.Alerts.Any(a => a.Code == "A01")));
            Assert.True(watch.ElapsedMilliseconds < 60000, $"{watch.ElapsedMilliseconds} ms");
        }

        private static string Table(int t) => $"new_table{t:0000}";

        /// <summary>
        /// Each table: customer steps on Update that write the column filtered by the next one (a chain), one write on the next table,
        /// a loop on every <paramref name="loopEvery"/>-th table, and Microsoft steps on the other messages.
        /// </summary>
        internal static EnvironmentSnapshot SweepEnvironment(int tables, int stepsPerTable, int loopEvery, int genericSteps = 0)
        {
            var messages = new[] { "Create", "Delete", "Retrieve", "RetrieveMultiple", "Assign", "SetState", "Associate" };
            var random = new Random(71);
            var snapshot = new EnvironmentSnapshot { EnvironmentName = "Sweep", OrganizationId = Guid.NewGuid() };
            EventNode Step(string entity, string message, int rank, bool microsoft) => new EventNode
            {
                Id = Guid.NewGuid(),
                Kind = EventKind.PluginStep,
                Name = microsoft ? $"Microsoft.Dynamics.Step{rank}" : $"Contoso.{entity}.Step{rank}",
                TypeName = microsoft ? "Microsoft.Dynamics.Plugin" : "Contoso.Plugin",
                Entity = entity,
                Message = message,
                Stage = 40,
                RegisteredStage = 40,
                Mode = ExecutionMode.Sync,
                Rank = rank,
                State = NodeState.Active,
                IsMicrosoft = microsoft,
                WritesSource = WritesSource.Annotation
            };
            for (var t = 0; t < tables; t++)
            {
                var entity = Table(t);
                const int chain = 5;
                for (var s = 0; s < chain; s++)
                {
                    var step = Step(entity, "Update", s + 1, microsoft: false);
                    step.FilteringAttributes = new List<string> { $"new_col{s}" };
                    // The last step writes the first column again on the looping tables, otherwise nothing.
                    if (s < chain - 1) step.Writes = new List<string> { $"new_col{s + 1}" };
                    else if (t % loopEvery == 0) step.Writes = new List<string> { "new_col0" };
                    if (s == 0 && t + 1 < tables) step.WritesOtherTables[Table(t + 1)] = new List<string> { "new_other" };
                    snapshot.Nodes.Add(step);
                }
                for (var s = chain; s < stepsPerTable; s++)
                {
                    var message = s % 3 == 0 ? "Update" : messages[random.Next(messages.Length)];
                    var step = Step(entity, message, s, microsoft: true);
                    if (message == "Update") step.FilteringAttributes = new List<string> { "statecode" };
                    snapshot.Nodes.Add(step);
                }
            }
            for (var s = 0; s < genericSteps; s++)
                snapshot.Nodes.Add(Step("*", messages[random.Next(messages.Length)], s, microsoft: true));
            return snapshot;
        }
    }
}

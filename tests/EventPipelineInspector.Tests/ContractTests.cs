using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using Newtonsoft.Json;
using Xunit;

namespace EventPipelineInspector.Tests
{
    /// <summary>Guarantees of the public API of the core package, used by other tools (Audit 360).</summary>
    public class ContractTests
    {
        public ContractTests()
        {
            Core.Localization.L.Language = "en";
        }

        private static readonly PipelineQuery All = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };

        /// <summary>
        /// Evaluating the rules and simulating change no static field of the core and leave their inputs (snapshot, graph,
        /// settings) unchanged. The display language (L.Language) is the only global setting, and the analysis does not change it.
        /// </summary>
        [Fact]
        public void Rules_and_simulation_change_no_global_state_nor_their_inputs()
        {
            var snapshot = DemoEnvironment.Create();
            var settings = new RuleSettings();
            var builder = new EventGraphBuilder();
            var graphs = snapshot.TablesWithMessages(n => true).SelectMany(t => t.Messages.Select(m => builder.BuildGraph(snapshot, t.Entity, m, All))).ToList();
            var before = (Statics: Statics(), Snapshot: Json(snapshot), Graphs: Json(graphs), Settings: Json(settings));

            var rules = new RuleEngine();
            foreach (var graph in graphs) rules.Evaluate(graph, settings);
            var engine = new SimulationEngine((e, m) => graphs.FirstOrDefault(g => g.Entity == e && g.Message == m) ?? builder.BuildGraph(snapshot, e, m, All),
                e => snapshot.RelationshipsOf(e, allowNetwork: false));
            foreach (var graph in graphs.Where(g => g.Message == "Update" && g.Entity != "*"))
            {
                var request = new SimulationRequest { Entity = graph.Entity, Message = "Update", ChangedColumns = graph.Nodes.SelectMany(n => n.FilteringAttributes).Distinct().Take(3).ToList() };
                request.SampleValues["revenue"] = "2500000";
                rules.EvaluateSimulation(engine.Simulate(request), graph, settings);
            }
            NavigationSummary.Build(snapshot, builder, rules, settings, All, new PipelineQuery());

            Assert.Equal(before.Statics, Statics());
            Assert.Equal(before.Snapshot, Json(snapshot));
            Assert.Equal(before.Graphs, Json(graphs));
            Assert.Equal(before.Settings, Json(settings));
        }

        /// <summary>Values of every static field of the core assembly (constants excluded).</summary>
        private static Dictionary<string, string> Statics()
        {
            var result = new Dictionary<string, string>();
            foreach (var type in typeof(EventGraphBuilder).Assembly.GetTypes().Where(t => !t.IsGenericTypeDefinition))
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(f => !f.IsLiteral))
                {
                    var value = field.GetValue(null);
                    string text;
                    try { text = value is System.Text.RegularExpressions.Regex r ? r.ToString() : JsonConvert.SerializeObject(value); }
                    catch (Exception) { text = value?.ToString(); }
                    result[$"{type.FullName}.{field.Name}"] = text;
                }
            return result;
        }

        [Fact]
        public void Rule_settings_are_built_by_default_without_file()
        {
            var settings = new RuleSettings();
            Assert.Equal(2000, settings.SlowPluginThresholdMs);
            Assert.Empty(settings.DisabledRules);
            Assert.Contains("msdyn_", settings.IgnoredPrefixes);

            var graph = new EventGraphBuilder().BuildGraph(DemoEnvironment.Create(), "account", "Update", All);
            Assert.Equal(Json(new RuleEngine().Evaluate(graph, settings)), Json(new RuleEngine().Evaluate(graph, null)));
            Assert.Equal(Json(settings), Json(RuleSettings.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json"))));
        }

        [Fact]
        public void Alerts_carry_facts_readable_by_a_program()
        {
            var snapshot = DemoEnvironment.Create();
            var builder = new EventGraphBuilder();
            var graph = builder.BuildGraph(snapshot, "account", "Update", All);
            var alerts = new RuleEngine().Evaluate(graph, new RuleSettings());

            var loop = alerts.First(a => a.Code == "A01");
            Assert.NotEmpty(loop.Columns);
            Assert.All(loop.NodeKeys, k => Assert.NotNull(graph.Find(k)));
            var conflict = alerts.FirstOrDefault(a => a.Code == "A11");
            if (conflict != null) Assert.Single(conflict.Columns);

            var engine = new SimulationEngine((e, m) => builder.BuildGraph(snapshot, e, m, new PipelineQuery()));
            var simulation = engine.Simulate(new SimulationRequest { Entity = "account", Message = "Update", ChangedColumns = { "name" } });
            var simulated = new RuleEngine().EvaluateSimulation(simulation, graph, new RuleSettings()).Single();
            Assert.Equal(simulation.LoopDetectedAtWave, simulated.Wave);
            Assert.NotNull(simulated.Wave);
            Assert.NotEmpty(simulated.Columns);

            // The facts are not part of the document format EventPipelineInspector/1.
            var json = Json(new PipelineDocument { Alerts = { simulated } });
            Assert.DoesNotContain("\"Columns\"", json);
            Assert.DoesNotContain("\"Wave\"", json);
        }

        /// <summary>Ignored alerts stay ignored whatever the reading of the definitions: the key is the code and the first node id.</summary>
        [Fact]
        public void The_key_of_an_alert_depends_only_on_its_code_and_nodes()
        {
            var id = Guid.NewGuid();
            var a = new Alert { Code = "A01", Reason = "before", NodeIds = { id }, NodeKeys = { "x" } };
            var b = new Alert { Code = "A01", Reason = "after the reading corrections", NodeIds = { id }, NodeKeys = { "y" }, Columns = { "name" }, Wave = 2 };
            Assert.Equal(a.IgnoreKey, b.IgnoreKey);
            Assert.Equal($"A01:{id:N}", a.IgnoreKey);

            var settings = new RuleSettings();
            var organization = Guid.NewGuid();
            settings.Ignore(organization, a.IgnoreKey);
            Assert.True(settings.IsIgnored(organization, b.IgnoreKey));
        }

        private static string Json(object value) => JsonConvert.SerializeObject(value, JsonExporter.Settings);
    }
}

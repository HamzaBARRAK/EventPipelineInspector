using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using Newtonsoft.Json;

namespace EventPipelineInspector.Compare
{
    /// <summary>
    /// Everything the tool shows for an environment, written as text files that can be compared line by line:
    /// the snapshot, every graph with its alerts and exports, the navigation tree and a series of simulations.
    /// Generation dates and the tool version are fixed: they are the only expected differences between two versions.
    /// </summary>
    internal static class Capture
    {
        public static readonly DateTime FixedDate = new DateTime(2026, 1, 1, 12, 0, 0);
        public const string FixedVersion = "0.0.0.0";

        private static readonly PipelineQuery All = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };

        public static void Write(EnvironmentSnapshot snapshot, string folder, Action<string> log, int maxSimulatedTables)
        {
            Directory.CreateDirectory(folder);
            snapshot.LoadedOn = FixedDate;
            snapshot.ToolVersion = FixedVersion;
            snapshot.Warnings = snapshot.Warnings.OrderBy(w => w, StringComparer.Ordinal).ToList();
            var builder = new EventGraphBuilder();
            var rules = new RuleEngine();
            var settings = new RuleSettings();

            var tables = snapshot.TablesWithMessages(n => true).Select(t => (t.Entity, Messages: t.Messages.ToList())).ToList();
            log($"{snapshot.Nodes.Count} elements, {tables.Count} tables");

            // Columns of the tables with elements: calculated columns become nodes of the graphs.
            foreach (var t in tables.Where(t => t.Entity != "*" && t.Entity != "none")) snapshot.ColumnsOf(t.Entity);
            File.WriteAllText(Path.Combine(folder, "snapshot.json"), Json(snapshot), Utf8);

            var navigation = new Dictionary<string, object>
            {
                ["all"] = NavigationSummary.Build(snapshot, builder, rules, settings, All, All),
                ["default"] = NavigationSummary.Build(snapshot, builder, rules, settings, All, new PipelineQuery())
            };
            File.WriteAllText(Path.Combine(folder, "navigation.json"), Json(navigation), Utf8);

            using (var graphs = Lines(folder, "graphs.jsonl"))
            using (var exports = Lines(folder, "exports.jsonl"))
            {
                var done = 0;
                foreach (var (entity, messages) in tables)
                {
                    foreach (var message in messages)
                        foreach (var (name, filters) in new[] { ("all", All), ("default", new PipelineQuery()) })
                        {
                            var graph = Graph(builder, snapshot, entity, message, filters);
                            var alerts = rules.Evaluate(graph, settings);
                            var key = $"{entity}|{message}|{name}";
                            graphs.WriteLine(key + "\t" + OneLine(new { graph.Nodes, graph.Warnings, Alerts = alerts }));
                            if (name == "all")
                                exports.WriteLine(key + "\t" + OneLine(new
                                {
                                    Markdown = new MarkdownExporter().Build(graph, alerts, null, includeMermaid: true),
                                    Text = TextSummaryExporter.Build(graph, alerts, null, null)
                                }));
                        }
                    if (++done % 100 == 0) log($"graphs: {done}/{tables.Count} tables");
                }
            }

            using (var simulations = Lines(folder, "simulations.jsonl"))
            {
                var engine = new SimulationEngine((e, m) => Graph(builder, snapshot, e, m, new PipelineQuery()), e => snapshot.RelationshipsOf(e, allowNetwork: false));
                var candidates = tables
                    .Where(t => t.Entity != "*" && t.Entity != "none" && t.Messages.Contains("Update"))
                    .Where(t => snapshot.NodesOf(t.Entity).Any(n => !n.IsMicrosoft && n.Message == "Update"))
                    .Take(maxSimulatedTables)
                    .ToList();
                var done = 0;
                foreach (var (entity, _) in candidates)
                {
                    var columns = snapshot.NodesOf(entity).Where(n => n.Message == "Update" && !n.IsMicrosoft).SelectMany(n => n.FilteringAttributes)
                        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.Ordinal).Take(5).ToList();
                    var requests = columns.Select(c => (c, new SimulationRequest { Entity = entity, Message = "Update", ChangedColumns = { c } }))
                        .Concat(new[] { ("all-columns", new SimulationRequest { Entity = entity, Message = "Update", ChangedColumns = { "name" }, CallerSendsAllColumns = true }) });
                    foreach (var (name, request) in requests)
                    {
                        var result = engine.Simulate(request);
                        var graph = Graph(builder, snapshot, entity, "Update", new PipelineQuery());
                        simulations.WriteLine($"{entity}|Update|{name}\t" + OneLine(new { Result = result, Alerts = rules.EvaluateSimulation(result, graph, settings) }));
                    }
                    if (++done % 50 == 0) log($"simulations: {done}/{candidates.Count} tables");
                }
            }
            log("capture written to " + folder);
        }

        private static EventGraph Graph(EventGraphBuilder builder, EnvironmentSnapshot snapshot, string entity, string message, PipelineQuery filters)
        {
            var graph = builder.BuildGraph(snapshot, entity, message, filters);
            graph.GeneratedOn = FixedDate;
            graph.ToolVersion = FixedVersion;
            return graph;
        }

        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        private static StreamWriter Lines(string folder, string file) => new StreamWriter(Path.Combine(folder, file), false, Utf8) { NewLine = "\n" };

        private static string Json(object value) => JsonConvert.SerializeObject(value, JsonExporter.Settings);

        private static string OneLine(object value)
        {
            var settings = JsonExporter.Settings;
            settings.Formatting = Formatting.None;
            return JsonConvert.SerializeObject(value, settings);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Text;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using Newtonsoft.Json;

namespace EventPipelineInspector.Compare
{
    /// <summary>
    /// Measures the "all columns" sweep of the core on the real environment (in memory, after the capture). Not compared:
    /// the version before has no sweep. The report shows it in its own section.
    /// </summary>
    internal static class Sweep
    {
        public const string FileName = "sweep.jsonl";

        public static void Write(EnvironmentSnapshot snapshot, string folder, Action<string> log)
        {
            var rules = new RuleEngine();
            var settings = new RuleSettings();
            using (var file = new StreamWriter(Path.Combine(folder, FileName), false, new UTF8Encoding(false)) { NewLine = "\n" })
            {
                // Default filters of the tool, then with the Microsoft elements (the volume of a full audit).
                foreach (var (name, filters) in new[] { ("default", new PipelineQuery()), ("microsoft", new PipelineQuery { IncludeMicrosoft = true }) })
                {
                    var result = AllColumnsSweep.Run(snapshot, rules, settings, new SweepOptions { Filters = filters, MaxDuration = TimeSpan.FromMinutes(10) });
                    var steps = snapshot.Nodes.Count(n => n.Kind == EventKind.PluginStep && EventGraphBuilder.IsVisible(n, filters));
                    var summary = new
                    {
                        Sweep = name,
                        Steps = steps,
                        Elements = snapshot.Nodes.Count(n => EventGraphBuilder.IsVisible(n, filters)),
                        Simulations = result.Entries.Count,
                        result.Skipped,
                        Waves = result.Entries.Sum(e => e.Waves),
                        WithA01 = result.Entries.Count(e => e.Alerts.Any(a => a.Code == "A01")),
                        DepthLimitReached = result.Entries.Count(e => e.DepthLimitReached),
                        TimeLimitReached = result.Entries.Count(e => e.TimeLimitReached),
                        Seconds = Math.Round(result.Elapsed.TotalSeconds, 1)
                    };
                    file.WriteLine(name + "\t" + JsonConvert.SerializeObject(summary));
                    foreach (var e in result.Entries.Where(e => e.Alerts.Count > 0 || e.TimeLimitReached))
                        file.WriteLine($"{name}|{e.Entity}|{e.Message}\t" + JsonConvert.SerializeObject(new { e.Waves, e.DepthLimitReached, e.TimeLimitReached, e.LoopNodeKeys, Alerts = e.Alerts.Select(a => a.Code + " " + a.Severity) }));
                    log($"sweep {name}: {summary.Simulations} tables x messages, {summary.Steps} steps, {summary.WithA01} with A01, {summary.TimeLimitReached} stopped, {summary.Skipped} skipped, {summary.Seconds} s");
                }
            }
        }

        /// <summary>Markdown section of the report: the summary lines of the sweep file.</summary>
        public static string Report(string folder)
        {
            var path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return null;
            var sb = new StringBuilder();
            sb.AppendLine("## All columns sweep of the core (second capture only, not compared)");
            sb.AppendLine();
            sb.AppendLine("| Sweep | Plugin steps | Elements | Tables × messages | Skipped | Waves | With A01 | Depth limit | Stopped by time | Seconds |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var line in File.ReadLines(path).Where(l => !l.Split('\t')[0].Contains("|")))
            {
                var s = Newtonsoft.Json.Linq.JObject.Parse(line.Split('\t')[1]);
                sb.AppendLine($"| {s["Sweep"]} | {s["Steps"]} | {s["Elements"]} | {s["Simulations"]} | {s["Skipped"]} | {s["Waves"]} | {s["WithA01"]} | {s["DepthLimitReached"]} | {s["TimeLimitReached"]} | {s["Seconds"]} |");
            }
            return sb.ToString();
        }
    }
}

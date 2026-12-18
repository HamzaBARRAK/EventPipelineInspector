using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.Core.Export
{
    /// <summary>Summary line of a multi-table export.</summary>
    public class TableExportSummary
    {
        public string Entity { get; set; }
        public string Message { get; set; }
        public string File { get; set; }
        public int Elements { get; set; }
        public int Critical { get; set; }
        public int High { get; set; }
        public int Medium { get; set; }
        public int Info { get; set; }
    }

    /// <summary>Exports several tables (or a whole solution): one file per table and message, plus an index with alert counts.</summary>
    public class MultiTableExporter
    {
        private readonly EventGraphBuilder builder = new EventGraphBuilder();
        private readonly RuleEngine rules = new RuleEngine();

        public List<TableExportSummary> Export(EnvironmentSnapshot snapshot, IEnumerable<string> entities, PipelineQuery filters,
            RuleSettings settings, IExporter exporter, string folder, IProgress<int> progress, CancellationToken ct)
        {
            Directory.CreateDirectory(folder);
            var summaries = new List<TableExportSummary>();
            var list = entities.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            for (var i = 0; i < list.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var entity = list[i];
                snapshot.ColumnsOf(entity); // background thread: loads the columns (calculated columns) when connected
                foreach (var message in snapshot.MessagesOf(entity))
                {
                    var graph = builder.BuildGraph(snapshot, entity, message, filters);
                    if (!graph.ServerNodes.Any()) continue;
                    var alerts = rules.Evaluate(graph, settings);
                    var file = $"{Safe(entity == "*" ? "all-tables" : entity)}_{Safe(message)}{exporter.FileExtension}";
                    using (var fs = File.Create(Path.Combine(folder, file)))
                        exporter.Export(graph, alerts, null, fs);
                    var active = alerts.Where(a => !a.IsIgnored).ToList();
                    summaries.Add(new TableExportSummary
                    {
                        Entity = entity,
                        Message = message,
                        File = file,
                        Elements = graph.ServerNodes.Count(),
                        Critical = active.Count(a => a.Severity == Severity.Critical),
                        High = active.Count(a => a.Severity == Severity.High),
                        Medium = active.Count(a => a.Severity == Severity.Medium),
                        Info = active.Count(a => a.Severity == Severity.Info)
                    });
                }
                progress?.Report((i + 1) * 100 / Math.Max(1, list.Count));
            }

            File.WriteAllText(Path.Combine(folder, "index.md"), Index(snapshot, summaries), new UTF8Encoding(false));
            return summaries;
        }

        public static string Index(EnvironmentSnapshot snapshot, IEnumerable<TableExportSummary> summaries)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# {L.T("Export.IndexTitle")} – {snapshot.EnvironmentName}");
            sb.AppendLine($"{L.T("Export.GeneratedOn")} {DateTime.Now:yyyy-MM-dd HH:mm} · Event Pipeline Inspector {snapshot.ToolVersion}");
            sb.AppendLine();
            sb.AppendLine($"| {L.T("Col.Table")} | {L.T("Col.Message")} | {L.T("Col.Elements")} | {L.Severity(Severity.Critical)} | {L.Severity(Severity.High)} | {L.Severity(Severity.Medium)} | {L.Severity(Severity.Info)} |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var s in summaries.OrderByDescending(s => s.Critical).ThenByDescending(s => s.High).ThenBy(s => s.Entity))
                sb.AppendLine($"| [{s.Entity}]({Uri.EscapeDataString(s.File)}) | {s.Message} | {s.Elements} | {s.Critical} | {s.High} | {s.Medium} | {s.Info} |");
            sb.AppendLine();
            sb.AppendLine("| " + L.T("Col.Table") + " | " + L.T("Export.TotalAlerts") + " |");
            sb.AppendLine("|---|---|");
            foreach (var g in summaries.GroupBy(s => s.Entity).OrderByDescending(g => g.Sum(s => s.Critical + s.High + s.Medium + s.Info)))
                sb.AppendLine($"| {g.Key} | {g.Sum(s => s.Critical + s.High + s.Medium + s.Info)} |");
            return sb.ToString();
        }

        /// <summary>Tables of a solution: tables of the elements it contains.</summary>
        public static IEnumerable<string> EntitiesOfSolution(EnvironmentSnapshot snapshot, Guid solutionId)
            => snapshot.Nodes.Where(n => n.SolutionIds.Contains(solutionId)).Select(n => n.Entity).Distinct(StringComparer.OrdinalIgnoreCase);

        private static string Safe(string s) => string.Concat((s ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    }
}

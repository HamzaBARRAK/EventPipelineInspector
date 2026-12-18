using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using ClosedXML.Excel;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using PipelineInspector.Core.Engine;
using PipelineInspector.Core.Model;
using static PipelineInspector.Core.Export.ExportHelper;
using L = PipelineInspector.Core.Localization.L;

namespace PipelineInspector.Core.Export
{
    /// <summary>Excel workbook: Timeline, Alerts, Simulation, Steps and images, Flows.</summary>
    public class ExcelExporter : IExporter
    {
        public string Format => "xlsx";
        public string DisplayName => "Excel (.xlsx)";
        public string FileExtension => ".xlsx";

        public void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output)
        {
            using (var wb = new XLWorkbook())
            {
                var timeline = wb.Worksheets.Add(L.T("Sheet.Timeline"));
                Table(timeline, Header(graph),
                    new[] { L.T("Col.Lane"), L.T("Col.Stage"), L.T("Col.Rank"), L.T("Col.Type"), L.T("Col.Name"), L.T("Col.Mode"), L.T("Col.Filter"),
                            L.T("Col.RunAs"), L.T("Col.Writes"), L.T("Col.State"), L.T("Col.Managed"), L.T("Col.Solutions"), L.T("Col.Duration") },
                    graph.Nodes.Select(n => new object[]
                    {
                        LaneTitle(n.Lane), Stages.Name(n.RegisteredStage), n.Rank, n.KindLabel, n.Name, n.Mode.ToString(), Filter(n),
                        n.RunAs, Writes(n), L.State(n.State), n.IsManaged, string.Join(", ", n.Solutions), Duration(n)
                    }));

                var alertSheet = wb.Worksheets.Add(L.T("Sheet.Alerts"));
                Table(alertSheet, null,
                    new[] { L.T("Col.Code"), L.T("Col.Severity"), L.T("Col.Title"), L.T("Col.Reason"), L.T("Col.Recommendation"), L.T("Col.Ignored") },
                    (alerts ?? new List<Alert>()).Select(a => new object[] { a.Code, Severity(a.Severity), a.Title, a.Reason, a.Recommendation, a.IsIgnored }));
                ColorSeverity(alertSheet, alerts);

                var simSheet = wb.Worksheets.Add(L.T("Sheet.Simulation"));
                if (simulation != null)
                {
                    simSheet.Cell(1, 1).Value = $"{L.T("Export.ChangedColumns")}: {string.Join(", ", simulation.Request.ChangedColumns)}";
                    simSheet.Cell(2, 1).Value = SimulationSummary(simulation);
                    Table(simSheet, null,
                        new[] { L.T("Export.Wave"), L.T("Col.Table"), L.T("Col.Message"), L.T("Col.Outcome"), L.T("Col.Type"), L.T("Col.Name"), L.T("Col.Reason"), L.T("Col.Writes") },
                        simulation.Waves.SelectMany(w => w.Items.Select(i => new object[]
                        {
                            w.Number, w.Entity, w.Message, Outcome(i.Outcome), L.Kind(i.Kind), i.NodeName, i.Reason, string.Join(", ", i.WrittenColumns)
                        })), startRow: 4);
                }

                var steps = wb.Worksheets.Add(L.T("Sheet.Steps"));
                Table(steps, null,
                    new[] { L.T("Col.Name"), L.T("Col.Stage"), L.T("Col.Mode"), L.T("Col.Rank"), "Type", "Assembly", "Version", "Isolation", L.T("Col.Filter"),
                            L.T("Col.Images"), "Async auto delete", "Configuration", L.T("Col.Duration"), L.T("Col.Executions"), L.T("Col.Failures") },
                    graph.Nodes.Where(n => n.Kind == EventKind.PluginStep || n.Kind == EventKind.Webhook || n.Kind == EventKind.ServiceEndpoint || n.Kind == EventKind.CustomApiMain)
                        .Select(n => new object[]
                        {
                            n.Name, Stages.Name(n.RegisteredStage), n.Mode.ToString(), n.Rank, n.TypeName, n.AssemblyName, n.AssemblyVersion, n.IsolationMode,
                            Filter(n), Images(n), n.AsyncAutoDelete, n.Configuration, Duration(n), n.Statistics?.ExecuteCount, n.Statistics?.FailureCount
                        }));

                var flows = wb.Worksheets.Add(L.T("Sheet.Flows"));
                Table(flows, null,
                    new[] { L.T("Col.Name"), L.T("Col.Message"), L.T("Col.Filter"), "Filter expression", "Scope", L.T("Col.RunAs"), L.T("Col.Subscription"), L.T("Col.Writes"), L.T("Col.OutsideSolution") },
                    graph.Nodes.Where(n => n.Kind == EventKind.CloudFlow).Select(n => new object[]
                    {
                        n.Name, n.Message, Filter(n), n.FilterExpression, n.Scope, n.RunAs, n.SubscriptionConfirmed, Writes(n), n.OutsideSolution
                    }));

                wb.SaveAs(output);
            }
        }

        private static void Table(IXLWorksheet sheet, string title, string[] headers, IEnumerable<object[]> rows, int startRow = 1)
        {
            var row = startRow;
            if (title != null)
            {
                sheet.Cell(row, 1).Value = title;
                sheet.Cell(row, 1).Style.Font.Bold = true;
                row += 2;
            }
            for (var c = 0; c < headers.Length; c++) sheet.Cell(row, c + 1).Value = headers[c];
            var headerRow = row;
            foreach (var values in rows)
            {
                row++;
                for (var c = 0; c < values.Length; c++) sheet.Cell(row, c + 1).Value = XLCellValue.FromObject(values[c]);
            }
            var range = sheet.Range(headerRow, 1, Math.Max(row, headerRow + 1), headers.Length);
            var table = range.CreateTable();
            table.Theme = XLTableTheme.TableStyleLight9;
            sheet.Columns(1, headers.Length).AdjustToContents(1, Math.Min(row, 500), 8, 70);
            sheet.SheetView.FreezeRows(headerRow);
        }

        private static void ColorSeverity(IXLWorksheet sheet, IReadOnlyList<Alert> alerts)
        {
            if (alerts == null) return;
            for (var i = 0; i < alerts.Count; i++)
            {
                var color = alerts[i].Severity == Model.Severity.Critical ? XLColor.FromHtml("#F8D7DA")
                    : alerts[i].Severity == Model.Severity.High ? XLColor.FromHtml("#FDE2C8")
                    : alerts[i].Severity == Model.Severity.Medium ? XLColor.FromHtml("#FFF3CD") : XLColor.FromHtml("#E2E8F0");
                sheet.Cell(i + 2, 2).Style.Fill.BackgroundColor = color;
            }
        }
    }

    /// <summary>Plain text summary for a ticket or a Teams message (clipboard).</summary>
    public class TextSummaryExporter : IExporter
    {
        public string Format => "txt";
        public string DisplayName => L.T("Export.Clipboard");
        public string FileExtension => ".txt";

        public void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output)
        {
            var bytes = new UTF8Encoding(false).GetBytes(Build(graph, alerts, simulation, null));
            output.Write(bytes, 0, bytes.Length);
        }

        /// <param name="selection">Keys of the selected nodes; null = whole graph.</param>
        public static string Build(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, ICollection<string> selection)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Pipeline {graph.Entity} / {graph.Message} – {graph.EnvironmentName}");
            var nodes = graph.Nodes.Where(n => selection == null || selection.Contains(n.Key)).ToList();
            foreach (var lane in nodes.GroupBy(n => n.Lane).OrderBy(g => Array.IndexOf(PipelineOrderer.LaneOrder, g.Key)))
            {
                sb.AppendLine();
                sb.AppendLine($"[{LaneTitle(lane.Key)}]");
                foreach (var n in lane)
                {
                    sb.AppendLine($"  {n.Rank,3}  {n.KindLabel} – {n.Name}  ({L.T("Col.Filter")}: {Filter(n)})" + (n.State == NodeState.Disabled ? $" [{L.State(n.State)}]" : ""));
                    if (selection != null)
                    {
                        if (!string.IsNullOrEmpty(n.TypeName)) sb.AppendLine($"       {n.TypeName} {n.AssemblyVersion}");
                        if (n.Images.Count > 0) sb.AppendLine($"       {L.T("Col.Images")}: {Images(n)}");
                        if (!string.IsNullOrEmpty(n.RunAs)) sb.AppendLine($"       {L.T("Col.RunAs")}: {n.RunAs}");
                        var w = Writes(n);
                        if (!string.IsNullOrEmpty(w)) sb.AppendLine($"       {L.T("Col.Writes")}: {w}");
                    }
                }
            }
            var relevant = (alerts ?? new List<Alert>()).Where(a => !a.IsIgnored && (selection == null || a.NodeKeys.Any(selection.Contains))).ToList();
            if (relevant.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(L.T("Export.Alerts") + ":");
                foreach (var a in relevant) sb.AppendLine($"  {a.Code} ({Severity(a.Severity)}) {a.Reason}");
            }
            if (simulation != null && selection == null && simulation.Waves.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"{L.T("Export.Simulation")} ({string.Join(", ", simulation.Request.ChangedColumns)}): {SimulationSummary(simulation)}");
            }
            return sb.ToString();
        }
    }

    /// <summary>Standalone HTML report, no dependency.</summary>
    public class HtmlExporter : IExporter
    {
        public string Format => "html";
        public string DisplayName => "HTML";
        public string FileExtension => ".html";

        public void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output)
        {
            var bytes = new UTF8Encoding(false).GetBytes(Build(graph, alerts, simulation));
            output.Write(bytes, 0, bytes.Length);
        }

        private static string H(string s) => WebUtility.HtmlEncode(s ?? "");

        public static string Build(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation)
        {
            var maxSeverity = Rules.RuleEngine.MaxSeverityByNode(alerts ?? new List<Alert>());
            var nonDeterministic = PipelineOrderer.NonDeterministicKeys(graph.Nodes);
            var sb = new StringBuilder();
            sb.AppendLine("<!doctype html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            sb.AppendLine($"<title>Pipeline {H(graph.Entity)} / {H(graph.Message)}</title><style>");
            sb.AppendLine(@":root{--bg:#f7f7f5;--fg:#1f2328;--muted:#656d76;--card:#fff;--line:#d8dee4;--crit:#c62828;--high:#e8590c;--med:#d4a106;--info:#5b6b7c;--tx:#eef4ff}
@media (prefers-color-scheme:dark){:root{--bg:#16181c;--fg:#e6e6e6;--muted:#9aa4ae;--card:#1f2228;--line:#30363d;--tx:#1b2433}}
body{margin:0;padding:24px;font:14px/1.5 'Segoe UI',system-ui,sans-serif;background:var(--bg);color:var(--fg)}
h1{font-size:22px;margin:0 0 4px}h2{font-size:16px;margin:28px 0 8px}.muted{color:var(--muted)}
.lane{border:1px solid var(--line);border-radius:8px;margin:10px 0;padding:10px;background:var(--card)}
.lane.tx{background:var(--tx)}.lane h3{margin:0 0 8px;font-size:13px;text-transform:uppercase;letter-spacing:.04em;color:var(--muted)}
.cards{display:flex;flex-wrap:wrap;gap:8px}.card{border:1px solid var(--line);border-left:4px solid var(--line);border-radius:6px;padding:6px 10px;min-width:200px;max-width:340px;background:var(--card)}
.card.Critical{border-left-color:var(--crit)}.card.High{border-left-color:var(--high)}.card.Medium{border-left-color:var(--med)}.card.Info{border-left-color:var(--info)}
.card.off{opacity:.5}.card b{display:block}.badge{display:inline-block;font-size:11px;border:1px solid var(--line);border-radius:10px;padding:0 6px;margin:2px 2px 0 0;color:var(--muted)}
.commit{border-top:2px dashed var(--muted);margin:14px 0;text-align:center;color:var(--muted);font-size:12px}
table{border-collapse:collapse;width:100%;background:var(--card)}td,th{border:1px solid var(--line);padding:4px 8px;text-align:left;vertical-align:top}
.sev{font-weight:600}.sev.Critical{color:var(--crit)}.sev.High{color:var(--high)}.sev.Medium{color:var(--med)}.sev.Info{color:var(--info)}
@media (max-width:600px){body{padding:16px}.card{min-width:0;max-width:100%;flex:1 1 100%}}");
            sb.AppendLine("</style></head><body>");
            sb.AppendLine($"<h1>Pipeline – {H(graph.Entity)} / {H(graph.Message)}</h1><div class=\"muted\">{H(Header(graph))}</div>");
            foreach (var w in graph.Warnings) sb.AppendLine($"<p class=\"muted\">⚠ {H(w)}</p>");

            var commitDone = false;
            foreach (var lane in ByLane(graph))
            {
                if (!commitDone && (lane.Key == Lane.Async || lane.Key == Lane.Informational || lane.Key == Lane.Client))
                {
                    sb.AppendLine($"<div class=\"commit\">— Commit —</div>");
                    commitDone = true;
                }
                var tx = lane.Key == Lane.PreOperation || lane.Key == Lane.MainOperation || lane.Key == Lane.PostOperation;
                sb.AppendLine($"<div class=\"lane{(tx ? " tx" : "")}\"><h3>{H(LaneTitle(lane.Key))}</h3><div class=\"cards\">");
                foreach (var n in lane)
                {
                    var sev = maxSeverity.TryGetValue(n.Key, out var s) ? s.ToString() : "";
                    sb.Append($"<div class=\"card {sev}{(n.State == NodeState.Disabled ? " off" : "")}\"><b>{H(n.Name)}</b>");
                    sb.Append($"<span class=\"muted\">{H(n.KindLabel)} · {L.T("Col.Rank")} {n.Rank}</span><br>");
                    sb.Append($"<span class=\"badge\">{H(Filter(n))}</span>");
                    if (n.Images.Count > 0) sb.Append($"<span class=\"badge\">{H(Images(n))}</span>");
                    if (n.ImpersonatingUserId.HasValue) sb.Append($"<span class=\"badge\">{H(n.RunAs)}</span>");
                    if (n.IsManaged) sb.Append("<span class=\"badge\">managed</span>");
                    if (nonDeterministic.Contains(n.Key)) sb.Append($"<span class=\"badge\">{H(L.T("Badge.NonDeterministic"))}</span>");
                    sb.AppendLine("</div>");
                }
                sb.AppendLine("</div></div>");
            }

            sb.AppendLine($"<h2>{H(L.T("Export.Alerts"))}</h2>");
            var visible = (alerts ?? new List<Alert>()).Where(a => !a.IsIgnored).ToList();
            if (visible.Count == 0) sb.AppendLine($"<p>{H(L.T("Export.NoAlert"))}</p>");
            else
            {
                sb.AppendLine($"<table><tr><th>{L.T("Col.Code")}</th><th>{L.T("Col.Severity")}</th><th>{L.T("Col.Reason")}</th><th>{L.T("Col.Recommendation")}</th></tr>");
                foreach (var a in visible)
                    sb.AppendLine($"<tr><td>{a.Code}</td><td class=\"sev {a.Severity}\">{H(Severity(a.Severity))}</td><td>{H(a.Reason)}</td><td>{H(a.Recommendation)}</td></tr>");
                sb.AppendLine("</table>");
            }

            if (simulation != null && simulation.Waves.Count > 0)
            {
                sb.AppendLine($"<h2>{H(L.T("Export.Simulation"))}</h2><p>{H(L.T("Export.ChangedColumns"))}: {H(string.Join(", ", simulation.Request.ChangedColumns))}<br>{H(SimulationSummary(simulation))}</p>");
                foreach (var wave in simulation.Waves)
                {
                    sb.AppendLine($"<h3>{H(L.T("Export.Wave"))} {wave.Number} – {H(wave.Entity)} / {H(wave.Message)}</h3><table>");
                    foreach (var i in wave.Items.OrderBy(i => i.Outcome))
                        sb.AppendLine($"<tr><td>{H(Outcome(i.Outcome))}</td><td>{H(i.NodeName)}</td><td>{H(i.Reason)}</td></tr>");
                    sb.AppendLine("</table>");
                }
                foreach (var note in simulation.Notes) sb.AppendLine($"<p class=\"muted\">{H(note)}</p>");
            }

            sb.AppendLine("</body></html>");
            return sb.ToString();
        }
    }

    /// <summary>Mermaid sequence diagram (rendered natively by Azure DevOps wikis).</summary>
    public class MermaidExporter : IExporter
    {
        public string Format => "mmd";
        public string DisplayName => "Mermaid";
        public string FileExtension => ".mmd";

        public void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output)
        {
            var bytes = new UTF8Encoding(false).GetBytes(Build(graph));
            output.Write(bytes, 0, bytes.Length);
        }

        private static string M(string s) => (s ?? "").Replace(";", ",").Replace("#", "").Replace("\n", " ").Replace("\r", "");

        public static string Build(EventGraph graph)
        {
            var sb = new StringBuilder();
            sb.AppendLine("sequenceDiagram");
            sb.AppendLine("    autonumber");
            sb.AppendLine("    participant C as Caller");
            sb.AppendLine("    participant P as Dataverse");
            sb.AppendLine("    participant A as Async service");
            sb.AppendLine($"    C->>P: {M(graph.Message)} {M(graph.Entity)}");
            var transactionOpen = false;
            foreach (var lane in ByLane(graph).Where(l => l.Key != Lane.Informational && l.Key != Lane.Client))
            {
                var active = lane.Where(n => n.State == NodeState.Active).ToList();
                if (active.Count == 0) continue;
                if (lane.Key == Lane.PreOperation && !transactionOpen)
                {
                    sb.AppendLine("    rect rgba(100, 150, 255, 0.1)");
                    sb.AppendLine("    Note over P: Transaction");
                    transactionOpen = true;
                }
                if (lane.Key == Lane.Async && transactionOpen)
                {
                    sb.AppendLine("    end");
                    transactionOpen = false;
                    sb.AppendLine("    P-->>C: Commit");
                }
                sb.AppendLine($"    Note over P: {M(LaneTitle(lane.Key))}");
                foreach (var n in active)
                {
                    var target = lane.Key == Lane.Async ? "A" : "P";
                    sb.AppendLine($"    P->>{target}: {n.Rank} {M(n.KindLabel)} – {M(n.Name)}");
                }
                if (lane.Key == Lane.MainOperation || (lane.Key == Lane.PreOperation && !graph.Nodes.Any(x => x.Lane == Lane.MainOperation)))
                    sb.AppendLine("    Note over P: Platform operation");
            }
            if (transactionOpen)
            {
                sb.AppendLine("    end");
                sb.AppendLine("    P-->>C: Commit");
            }
            return sb.ToString();
        }
    }

    /// <summary>Full EventNode model, for environment comparison and CI.</summary>
    public class JsonExporter : IExporter
    {
        public string Format => "json";
        public string DisplayName => "JSON";
        public string FileExtension => ".json";

        public static JsonSerializerSettings Settings => new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            Converters = { new StringEnumConverter() }
        };

        public void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output)
        {
            var doc = new PipelineDocument { Graphs = { graph }, Alerts = alerts?.ToList() ?? new List<Alert>(), Simulation = simulation };
            Write(doc, output);
        }

        public static void Write(object value, Stream output)
        {
            var bytes = new UTF8Encoding(false).GetBytes(JsonConvert.SerializeObject(value, Settings));
            output.Write(bytes, 0, bytes.Length);
        }

        public static PipelineDocument Read(string json) => JsonConvert.DeserializeObject<PipelineDocument>(json, Settings);
    }

    /// <summary>JSON document: one or several graphs of an environment.</summary>
    public class PipelineDocument
    {
        public string Format { get; set; } = "PipelineInspector/1";
        public List<EventGraph> Graphs { get; set; } = new List<EventGraph>();
        public List<Alert> Alerts { get; set; } = new List<Alert>();
        public SimulationResult Simulation { get; set; }

        /// <summary>Full environment (snapshot export): enables offline analysis and comparison of every table.</summary>
        public EnvironmentSnapshot Snapshot { get; set; }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PipelineInspector.Core.Engine;
using PipelineInspector.Core.Model;
using static PipelineInspector.Core.Export.ExportHelper;
using L = PipelineInspector.Core.Localization.L;

namespace PipelineInspector.Core.Export
{
    /// <summary>Markdown for Azure DevOps wikis, GitHub and solution READMEs.</summary>
    public class MarkdownExporter : IExporter
    {
        public string Format => "md";
        public string DisplayName => "Markdown (.md)";
        public string FileExtension => ".md";

        public void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output)
        {
            var text = Build(graph, alerts, simulation);
            var bytes = new UTF8Encoding(false).GetBytes(text);
            output.Write(bytes, 0, bytes.Length);
        }

        public string Build(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, bool includeMermaid = false)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# Pipeline – {graph.Entity} / {graph.Message}");
            sb.AppendLine(Header(graph));
            sb.AppendLine();
            foreach (var w in graph.Warnings) sb.AppendLine($"> {w}");
            if (graph.Warnings.Count > 0) sb.AppendLine();

            var nonDeterministic = PipelineOrderer.NonDeterministicKeys(graph.Nodes);
            foreach (var lane in ByLane(graph))
            {
                sb.AppendLine($"## {LaneTitle(lane.Key)}");
                sb.AppendLine($"| {L.T("Col.Rank")} | {L.T("Col.Type")} | {L.T("Col.Name")} | {L.T("Col.Filter")} | {L.T("Col.RunAs")} | {L.T("Col.Images")} | {L.T("Col.Writes")} | {L.T("Col.State")} |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (var n in lane)
                {
                    var name = Md(n.Name) + (nonDeterministic.Contains(n.Key) ? " ⚠" : "");
                    sb.AppendLine($"| {(n.Mode == ExecutionMode.Sync || n.Mode == ExecutionMode.Async ? n.Rank.ToString() : "")} | {n.KindLabel} | {name} | {Md(Filter(n))} | {Md(n.RunAs)} | {Md(Images(n))} | {Md(Writes(n))} | {L.State(n.State)} |");
                }
                sb.AppendLine();
            }

            sb.AppendLine($"## {L.T("Export.Alerts")}");
            var visible = (alerts ?? new List<Alert>()).Where(a => !a.IsIgnored).ToList();
            if (visible.Count == 0) sb.AppendLine(L.T("Export.NoAlert"));
            foreach (var a in visible)
                sb.AppendLine($"- **{a.Code}** ({Severity(a.Severity)}) {Md(a.Reason)} → _{Md(a.Recommendation)}_");
            sb.AppendLine();

            if (simulation != null && simulation.Waves.Count > 0)
            {
                sb.AppendLine($"## {L.T("Export.Simulation")}");
                sb.AppendLine($"{L.T("Export.ChangedColumns")} : {string.Join(", ", simulation.Request.ChangedColumns)}"
                              + (simulation.Request.CallerSendsAllColumns ? $" ({L.T("Sim.AllColumnsOption")})" : ""));
                sb.AppendLine();
                sb.AppendLine(SimulationSummary(simulation));
                sb.AppendLine();
                foreach (var wave in simulation.Waves)
                {
                    sb.AppendLine($"### {L.T("Export.Wave")} {wave.Number} – {wave.Entity} / {wave.Message} ({string.Join(", ", wave.Columns)})");
                    sb.AppendLine($"| {L.T("Col.Outcome")} | {L.T("Col.Type")} | {L.T("Col.Name")} | {L.T("Col.Reason")} |");
                    sb.AppendLine("|---|---|---|---|");
                    foreach (var i in wave.Items.OrderBy(i => i.Outcome))
                        sb.AppendLine($"| {Outcome(i.Outcome)} | {L.Kind(i.Kind)} | {Md(i.NodeName)} | {Md(i.Reason)} |");
                    sb.AppendLine();
                }
                foreach (var note in simulation.Notes) sb.AppendLine($"> {Md(note)}");
                sb.AppendLine();
            }

            if (includeMermaid)
            {
                sb.AppendLine("```mermaid");
                sb.Append(MermaidExporter.Build(graph));
                sb.AppendLine("```");
            }
            return sb.ToString();
        }
    }
}

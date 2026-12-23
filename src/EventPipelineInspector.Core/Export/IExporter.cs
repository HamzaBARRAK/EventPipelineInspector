using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.Core.Export
{
    public interface IExporter
    {
        /// <summary>"md", "xlsx", "json", "html", "mmd", "txt".</summary>
        string Format { get; }

        /// <summary>Label of the export menu.</summary>
        string DisplayName { get; }

        string FileExtension { get; }

        void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output);
    }

    /// <summary>Helpers shared by the exporters.</summary>
    public static class ExportHelper
    {
        public static IEnumerable<EventGraph> None => Enumerable.Empty<EventGraph>();

        /// <summary>Exports discovered by reflection in the core and the given assemblies (the Excel export is in its own assembly).</summary>
        public static IEnumerable<IExporter> All(params System.Reflection.Assembly[] extraAssemblies)
            => EventGraphBuilder.Discover<IExporter>(extraAssemblies).OrderBy(e => Order(e.Format));

        private static int Order(string format)
        {
            var order = new[] { "md", "xlsx", "html", "mmd", "json", "txt" };
            var i = Array.IndexOf(order, format);
            return i < 0 ? 99 : i;
        }

        public static string LaneTitle(Lane lane)
        {
            switch (lane)
            {
                case Lane.PreValidation: return $"PreValidation (10) – {L.T("Lane.OutsideTransaction")}";
                case Lane.PreOperation: return $"PreOperation (20) – {L.T("Lane.InTransaction")}";
                case Lane.MainOperation: return $"MainOperation (30) – {L.T("Lane.InTransaction")}";
                case Lane.PostOperation: return $"PostOperation (40) – {L.T("Lane.InTransaction")}";
                case Lane.Async: return $"{L.T("Lane.Async")} – {L.T("Lane.AsyncNote")}";
                case Lane.Declarative: return L.T("Lane.Declarative");
                case Lane.Informational: return L.T("Lane.Informational");
                case Lane.Client: return L.T("Lane.Client");
                default: return lane.ToString();
            }
        }

        public static string Filter(EventNode n)
        {
            if (n.Kind == EventKind.RealtimeWorkflow || n.Kind == EventKind.BackgroundWorkflow)
                return n.TriggerAttributes.Count == 0 ? (n.Message == "Update" ? L.T("Filter.All") : "–") : string.Join(", ", n.TriggerAttributes);
            if (n.Kind == EventKind.BusinessRule || n.Kind == EventKind.CalculatedColumn || n.Kind == EventKind.RollupColumn || n.Kind == EventKind.FormScript)
                return n.Reads.Count == 0 ? "–" : string.Join(", ", n.Reads);
            var text = n.HasFilter ? string.Join(", ", n.FilteringAttributes) : (n.Message == "Update" ? L.T("Filter.All") : "–");
            if (!string.IsNullOrWhiteSpace(n.FilterExpression)) text += $" [{n.FilterExpression}]";
            if (n.ViaMessage != null) text += $" ({L.T("Filter.Via")} {n.ViaMessage}: {string.Join(", ", n.ImplicitTriggerColumns)})";
            return text;
        }

        public static string Images(EventNode n) => n.Images.Count == 0 ? "" : string.Join("; ", n.Images);

        public static string Writes(EventNode n)
        {
            var parts = new List<string>();
            if (n.Writes.Count > 0) parts.Add(string.Join(", ", n.Writes));
            parts.AddRange(n.WritesOtherTables.Select(kv => $"{kv.Key}: {string.Join(", ", kv.Value)}"));
            parts.AddRange(n.CreatesRecords.Select(t => $"+{t}"));
            parts.AddRange(n.DeletesRecords.Select(t => $"-{t}"));
            if (parts.Count == 0) return n.WritesSource == WritesSource.Unknown && (n.Kind == EventKind.PluginStep || n.Kind == EventKind.CustomApiMain) ? L.T("Writes.Unknown") : "";
            var text = string.Join("; ", parts);
            return n.WritesSource == WritesSource.AssemblyScan ? text + $" ({L.T("Writes.Heuristic")})" : text;
        }

        public static string Duration(EventNode n)
            => n.Statistics == null ? "" : $"{Math.Round(n.Statistics.AverageExecuteTimeMs)} ms";

        public static string Severity(Severity s) => L.Severity(s);

        public static string Outcome(SimulationOutcome o) => L.T("Outcome." + o);

        public static string Header(EventGraph graph)
            => string.Format(L.T("Export.Header"), graph.EnvironmentName ?? "?", graph.GeneratedOn.ToString("yyyy-MM-dd HH:mm"), graph.ToolVersion);

        public static IEnumerable<IGrouping<Lane, EventNode>> ByLane(EventGraph graph)
            => graph.Nodes.GroupBy(n => n.Lane).OrderBy(g => Array.IndexOf(PipelineOrderer.LaneOrder, g.Key));

        /// <summary>"Wave 2 – contact / Update (description; if: jobtitle) – conditional – cascade X".</summary>
        public static string WaveTitle(SimulationWave wave)
        {
            var columns = string.Join(", ", wave.Columns);
            if (wave.ConditionalColumns.Count > 0) columns += (columns.Length > 0 ? "; " : "") + L.T("Sim.IfPrefix") + " " + string.Join(", ", wave.ConditionalColumns);
            if (wave.UnknownWritesBy.Count > 0) columns += (columns.Length > 0 ? "; " : "") + "? " + string.Join(", ", wave.UnknownWritesBy);
            var text = $"{L.T("Export.Wave")} {wave.Number} – {wave.Entity} / {wave.Message}" + (columns.Length > 0 ? $" ({columns})" : "");
            if (wave.IsConditional) text += " – " + L.T("Outcome.Conditional").ToLowerInvariant();
            if (wave.Cascade != null) text += " – cascade " + wave.Cascade;
            return text;
        }

        public static string SimulationSummary(SimulationResult sim)
        {
            var text = string.Format(L.T("Sim.Summary"), sim.TriggeredCount, sim.SyncTriggeredCount, Math.Round(sim.EstimatedSyncDurationMs));
            if (sim.UnknownDurationCount > 0) text += " " + string.Format(L.T("Sim.UnknownDurations"), sim.UnknownDurationCount);
            return text;
        }

        /// <summary>Escapes a value for a Markdown table cell.</summary>
        public static string Md(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("|", "\\|").Replace("\r", "").Replace("\n", "<br>");
    }
}

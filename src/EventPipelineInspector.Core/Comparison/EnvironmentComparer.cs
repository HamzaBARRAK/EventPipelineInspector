using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.Core.Comparison
{
    public enum DifferenceKind
    {
        OnlyInSource,
        OnlyInTarget,
        Rank,
        Stage,
        Mode,
        Filtering,
        State,
        Images,
        RunAs,
        Version
    }

    public class ComparisonDifference
    {
        public DifferenceKind Kind { get; set; }
        public string Entity { get; set; }
        public string Message { get; set; }
        public EventKind ElementKind { get; set; }
        public string Name { get; set; }
        public string SourceValue { get; set; }
        public string TargetValue { get; set; }
    }

    public class ComparisonResult
    {
        public string SourceName { get; set; }
        public string TargetName { get; set; }
        public List<ComparisonDifference> Differences { get; set; } = new List<ComparisonDifference>();
        public int Compared { get; set; }
    }

    /// <summary>
    /// Compares two JSON exports (e.g. DEV and PROD): elements present on one side only, different ranks,
    /// filtering, state... Elements are matched by id (same id when deployed through a solution), then by name.
    /// </summary>
    public static class EnvironmentComparer
    {
        public static ComparisonResult Compare(PipelineDocument source, PipelineDocument target)
        {
            var a = Nodes(source);
            var b = Nodes(target);
            var result = new ComparisonResult
            {
                SourceName = Name(source),
                TargetName = Name(target)
            };

            var unmatchedB = new List<EventNode>(b);
            foreach (var x in a)
            {
                var y = unmatchedB.FirstOrDefault(n => n.Id == x.Id && Same(n.Message, x.Message) && Same(n.Entity, x.Entity))
                        ?? unmatchedB.FirstOrDefault(n => NameKey(n) == NameKey(x));
                if (y == null)
                {
                    result.Differences.Add(Diff(DifferenceKind.OnlyInSource, x, Describe(x), ""));
                    continue;
                }
                unmatchedB.Remove(y);
                result.Compared++;

                if (x.Rank != y.Rank) result.Differences.Add(Diff(DifferenceKind.Rank, x, x.Rank.ToString(), y.Rank.ToString()));
                if (x.RegisteredStage != y.RegisteredStage) result.Differences.Add(Diff(DifferenceKind.Stage, x, Stages.Name(x.RegisteredStage), Stages.Name(y.RegisteredStage)));
                if (x.Mode != y.Mode) result.Differences.Add(Diff(DifferenceKind.Mode, x, x.Mode.ToString(), y.Mode.ToString()));
                var fx = Filter(x);
                var fy = Filter(y);
                if (fx != fy) result.Differences.Add(Diff(DifferenceKind.Filtering, x, fx, fy));
                if (x.State != y.State) result.Differences.Add(Diff(DifferenceKind.State, x, L.State(x.State), L.State(y.State)));
                var ix = string.Join("; ", x.Images.Select(i => i.ToString()).OrderBy(s => s));
                var iy = string.Join("; ", y.Images.Select(i => i.ToString()).OrderBy(s => s));
                if (ix != iy) result.Differences.Add(Diff(DifferenceKind.Images, x, ix, iy));
                if (x.ImpersonatingUserId.HasValue != y.ImpersonatingUserId.HasValue)
                    result.Differences.Add(Diff(DifferenceKind.RunAs, x, x.RunAs, y.RunAs));
                if (!string.IsNullOrEmpty(x.AssemblyVersion) && !Same(x.AssemblyVersion, y.AssemblyVersion))
                    result.Differences.Add(Diff(DifferenceKind.Version, x, x.AssemblyVersion, y.AssemblyVersion));
            }
            foreach (var y in unmatchedB)
                result.Differences.Add(Diff(DifferenceKind.OnlyInTarget, y, "", Describe(y)));

            result.Differences = result.Differences.OrderBy(d => d.Entity).ThenBy(d => d.Message).ThenBy(d => d.Kind).ThenBy(d => d.Name).ToList();
            return result;
        }

        public static string ToMarkdown(ComparisonResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# {L.T("Compare.Title")} – {r.SourceName} ↔ {r.TargetName}");
            sb.AppendLine(string.Format(L.T("Compare.Summary"), r.Compared, r.Differences.Count));
            sb.AppendLine();
            sb.AppendLine($"| {L.T("Col.Table")} | {L.T("Col.Message")} | {L.T("Col.Difference")} | {L.T("Col.Type")} | {L.T("Col.Name")} | {r.SourceName} | {r.TargetName} |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var d in r.Differences)
                sb.AppendLine($"| {d.Entity} | {d.Message} | {L.T("Diff." + d.Kind)} | {L.Kind(d.ElementKind)} | {ExportHelper.Md(d.Name)} | {ExportHelper.Md(d.SourceValue)} | {ExportHelper.Md(d.TargetValue)} |");
            return sb.ToString();
        }

        public static string ToHtml(ComparisonResult r)
        {
            string H(string s) => WebUtility.HtmlEncode(s ?? "");
            var sb = new StringBuilder();
            sb.AppendLine("<!doctype html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            sb.AppendLine($"<title>{H(L.T("Compare.Title"))}</title><style>body{{font:14px 'Segoe UI',sans-serif;margin:0;padding:24px;background:#f7f7f5;color:#1f2328}}table{{border-collapse:collapse;width:100%;background:#fff}}td,th{{border:1px solid #d8dee4;padding:4px 8px;text-align:left}}@media (prefers-color-scheme:dark){{body{{background:#16181c;color:#e6e6e6}}table{{background:#1f2228}}td,th{{border-color:#30363d}}}}</style></head><body>");
            sb.AppendLine($"<h1>{H(L.T("Compare.Title"))} – {H(r.SourceName)} ↔ {H(r.TargetName)}</h1><p>{H(string.Format(L.T("Compare.Summary"), r.Compared, r.Differences.Count))}</p>");
            sb.AppendLine($"<table><tr><th>{H(L.T("Col.Table"))}</th><th>{H(L.T("Col.Message"))}</th><th>{H(L.T("Col.Difference"))}</th><th>{H(L.T("Col.Name"))}</th><th>{H(r.SourceName)}</th><th>{H(r.TargetName)}</th></tr>");
            foreach (var d in r.Differences)
                sb.AppendLine($"<tr><td>{H(d.Entity)}</td><td>{H(d.Message)}</td><td>{H(L.T("Diff." + d.Kind))}</td><td>{H(d.Name)}</td><td>{H(d.SourceValue)}</td><td>{H(d.TargetValue)}</td></tr>");
            sb.AppendLine("</table></body></html>");
            return sb.ToString();
        }

        private static List<EventNode> Nodes(PipelineDocument doc)
        {
            var nodes = doc.Snapshot?.Nodes ?? doc.Graphs.SelectMany(g => g.Nodes).ToList();
            return nodes.Where(n => n.ViaMessage == null && (n.Mode == ExecutionMode.Sync || n.Mode == ExecutionMode.Async))
                        .GroupBy(n => n.Key).Select(g => g.First()).ToList();
        }

        private static string Name(PipelineDocument doc)
            => doc.Snapshot?.EnvironmentName ?? doc.Graphs.FirstOrDefault()?.EnvironmentName ?? "?";

        private static string NameKey(EventNode n) => $"{n.Kind}|{n.Entity}|{n.Message}|{n.Name}|{n.TypeName}".ToLowerInvariant();

        private static string Filter(EventNode n)
            => string.Join(",", (n.Kind == EventKind.RealtimeWorkflow || n.Kind == EventKind.BackgroundWorkflow ? n.TriggerAttributes : n.FilteringAttributes).OrderBy(c => c))
               + (string.IsNullOrEmpty(n.FilterExpression) ? "" : " [" + n.FilterExpression + "]");

        private static string Describe(EventNode n) => $"{Stages.Name(n.RegisteredStage)} #{n.Rank} {n.Mode}";

        private static bool Same(string a, string b) => string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);

        private static ComparisonDifference Diff(DifferenceKind kind, EventNode n, string a, string b) => new ComparisonDifference
        {
            Kind = kind,
            Entity = n.Entity,
            Message = n.Message,
            ElementKind = n.Kind,
            Name = n.Name,
            SourceValue = a,
            TargetValue = b
        };
    }
}

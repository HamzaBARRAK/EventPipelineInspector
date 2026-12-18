using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using PipelineInspector.Core.Model;
using PipelineInspector.Core.Parsing;
using PipelineInspector.Core.Readers;
using PipelineInspector.Core.Settings;

namespace PipelineInspector.Core.Engine
{
    /// <summary>
    /// Columns written by plugins: unknown by default, declared in the annotations file, or detected by reading the assembly.
    /// Annotations always win over the heuristic.
    /// </summary>
    public static class PluginWritesResolver
    {
        public static void ApplyAnnotations(IEnumerable<EventNode> nodes, PluginAnnotations annotations)
        {
            if (annotations == null || annotations.Count == 0) return;
            foreach (var node in nodes.Where(n => n.TypeName != null && (n.Kind == EventKind.PluginStep || n.Kind == EventKind.CustomApiMain)))
            {
                if (!annotations.TryGetValue(node.TypeName, out var a)) continue;
                node.Writes = new List<string>();
                node.WritesOtherTables = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in a.Writes)
                {
                    var cols = kv.Value.Select(c => c.ToLowerInvariant()).Distinct().ToList();
                    if (string.Equals(kv.Key, node.Entity, StringComparison.OrdinalIgnoreCase) || kv.Key == "*" || kv.Key == "target") node.Writes.AddRange(cols);
                    else node.WritesOtherTables[kv.Key.ToLowerInvariant()] = cols;
                }
                node.Writes = node.Writes.Distinct().ToList();
                node.CreatesRecords = a.Creates.Select(c => c.ToLowerInvariant()).ToList();
                node.DeletesRecords = a.Deletes.Select(c => c.ToLowerInvariant()).ToList();
                node.WritesSource = WritesSource.Annotation;
                if (!string.IsNullOrEmpty(a.Notes))
                    node.Detail = string.IsNullOrEmpty(node.Detail) ? a.Notes : node.Detail + Environment.NewLine + a.Notes;
            }
        }

        /// <summary>
        /// Downloads the assemblies used by the steps (database storage or NuGet package) and detects written columns.
        /// Only nodes without annotation are completed.
        /// </summary>
        public static void ScanAssemblies(ReadContext context, IList<EventNode> nodes, EntityMetadataCache metadata, CancellationToken ct)
        {
            var targets = nodes.Where(n => n.AssemblyId.HasValue && n.TypeName != null && n.WritesSource == WritesSource.Unknown && !n.IsMicrosoft).ToList();
            if (targets.Count == 0) return;

            var columnSets = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> ColumnsOf(string entity)
            {
                if (!columnSets.TryGetValue(entity, out var set))
                    columnSets[entity] = set = new HashSet<string>(metadata.Columns(entity, ct).Select(c => c.LogicalName), StringComparer.OrdinalIgnoreCase);
                return set;
            }

            foreach (var byAssembly in targets.GroupBy(n => n.AssemblyId.Value))
            {
                ct.ThrowIfCancellationRequested();
                var stepEntities = byAssembly.Select(n => n.Entity).Where(e => e != "*" && e != "none").Distinct().ToList();
                bool IsColumn(string entity, string literal)
                    => entity != null ? ColumnsOf(entity).Contains(literal) : stepEntities.Any(e => ColumnsOf(e).Contains(literal));

                Dictionary<string, TypeScanResult> scan;
                try
                {
                    var bytes = DownloadAssembly(context, byAssembly.Key, byAssembly.First().AssemblyName, ct);
                    if (bytes == null) continue;
                    scan = AssemblyScanner.Scan(bytes, metadata.IsEntity, IsColumn);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    context.Warnings.Add($"Assembly scan {byAssembly.First().AssemblyName}: {ex.Message}");
                    continue;
                }

                foreach (var node in byAssembly)
                {
                    if (!scan.TryGetValue(node.TypeName, out var result)) continue;
                    var writes = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                    void Merge(Dictionary<string, HashSet<string>> source)
                    {
                        foreach (var kv in source)
                        {
                            var entity = string.IsNullOrEmpty(kv.Key) ? node.Entity : kv.Key;
                            if (!writes.TryGetValue(entity, out var set)) writes[entity] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            set.UnionWith(kv.Value);
                        }
                    }
                    Merge(result.WrittenColumns);
                    Merge(result.EarlyBoundWrites);

                    node.Writes = writes.TryGetValue(node.Entity, out var own) ? own.Where(c => ColumnsOf(node.Entity).Contains(c)).ToList() : new List<string>();
                    node.WritesOtherTables = writes.Where(kv => !string.Equals(kv.Key, node.Entity, StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(kv => kv.Key, kv => kv.Value.ToList(), StringComparer.OrdinalIgnoreCase);
                    if (result.ServiceCalls.Contains("Create"))
                        node.Detail = AppendLine(node.Detail, Localization.L.T("Detail.ScanCreate"));
                    node.Detail = AppendLine(node.Detail, $"{Localization.L.T("Detail.ScanCalls")}: {string.Join(", ", result.ServiceCalls.DefaultIfEmpty("-"))}");
                    node.WritesSource = WritesSource.AssemblyScan;
                }
            }
        }

        /// <summary>Text search in the string literals of a plugin assembly ("which plugins reference this column?").</summary>
        public static Dictionary<string, List<string>> SearchLiterals(ReadContext context, Guid assemblyId, string assemblyName, string text, CancellationToken ct)
        {
            var bytes = DownloadAssembly(context, assemblyId, assemblyName, ct);
            if (bytes == null) return new Dictionary<string, List<string>>();
            return AssemblyScanner.Scan(bytes)
                .Select(kv => (kv.Key, Matches: kv.Value.Literals.Where(l => l.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0).ToList()))
                .Where(x => x.Matches.Count > 0)
                .ToDictionary(x => x.Key, x => x.Matches);
        }

        public static byte[] DownloadAssembly(ReadContext context, Guid assemblyId, string assemblyName, CancellationToken ct)
        {
            var asm = context.Execute("Assembly scan", new Microsoft.Xrm.Sdk.Messages.RetrieveRequest
            {
                Target = new EntityReference("pluginassembly", assemblyId),
                ColumnSet = new ColumnSet("content", "packageid", "sourcetype")
            }, ct) as Microsoft.Xrm.Sdk.Messages.RetrieveResponse;
            var entity = asm?.Entity;
            var content = entity?.Text("content");
            if (!string.IsNullOrEmpty(content)) return Convert.FromBase64String(content);

            var package = entity?.Ref("packageid");
            if (package == null) return null;
            var pkg = context.Execute("Assembly scan", new Microsoft.Xrm.Sdk.Messages.RetrieveRequest
            {
                Target = new EntityReference("pluginpackage", package.Id),
                ColumnSet = new ColumnSet("content")
            }, ct) as Microsoft.Xrm.Sdk.Messages.RetrieveResponse;
            var nupkg = pkg?.Entity?.Text("content");
            if (string.IsNullOrEmpty(nupkg)) return null;
            var dlls = AssemblyScanner.ExtractFromPackage(Convert.FromBase64String(nupkg)).ToList();
            return (dlls.FirstOrDefault(d => string.Equals(d.Name, assemblyName, StringComparison.OrdinalIgnoreCase)).Content)
                   ?? dlls.FirstOrDefault().Content;
        }

        private static string AppendLine(string text, string line)
            => string.IsNullOrEmpty(text) ? line : text + Environment.NewLine + line;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Sources;
using EventPipelineInspector.Scanning;

namespace EventPipelineInspector.Dataverse
{
    /// <summary>Columns written by plugins, detected by reading their assemblies. Annotations always win for the columns.</summary>
    public static class AssemblyWritesScanner
    {
        /// <summary>
        /// Downloads the assemblies used by the steps and the custom workflow activities (database storage or NuGet package)
        /// and detects written columns and loop guards (context.Depth, PreImage). Annotations always win for the columns.
        /// </summary>
        public static void ScanAssemblies(ReadContext context, IList<EventNode> nodes, EntityMetadataCache metadata, CancellationToken ct)
        {
            var columnSets = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> ColumnsOf(string entity)
            {
                if (!columnSets.TryGetValue(entity, out var set))
                    columnSets[entity] = set = new HashSet<string>(metadata.Columns(entity, ct).Select(c => c.LogicalName), StringComparer.OrdinalIgnoreCase);
                return set;
            }

            // Custom activities still unknown: find their assemblies through plugintype.
            var activityTypes = nodes.SelectMany(n => n.WriteGroups.Where(g => g.UnknownColumns && g.Via != null).Select(g => g.Via))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var activityAssemblies = new Dictionary<string, (Guid Id, string Name)>(StringComparer.OrdinalIgnoreCase);
            if (activityTypes.Count > 0)
            {
                var q = new QueryExpression("plugintype") { ColumnSet = new ColumnSet("typename", "pluginassemblyid", "assemblyname") };
                q.Criteria.AddCondition("isworkflowactivity", ConditionOperator.Equal, true);
                foreach (var t in context.TryRetrieveAll("Assembly scan", q, ct))
                {
                    var name = t.Text("typename");
                    var asm = t.Ref("pluginassemblyid");
                    if (name != null && asm != null && activityTypes.Contains(name, StringComparer.OrdinalIgnoreCase))
                        activityAssemblies[name] = (asm.Id, t.Text("assemblyname") ?? asm.Name);
                }
            }

            var steps = nodes.Where(n => n.AssemblyId.HasValue && n.TypeName != null && IsCodeElement(n) && !n.IsMicrosoft).ToList();
            var assemblies = steps.Select(n => (Id: n.AssemblyId.Value, Name: n.AssemblyName))
                .Concat(activityAssemblies.Values)
                .GroupBy(a => a.Id).Select(g => g.First()).ToList();

            foreach (var assembly in assemblies)
            {
                ct.ThrowIfCancellationRequested();
                var stepEntities = steps.Where(n => n.AssemblyId == assembly.Id).Select(n => n.Entity)
                    .Concat(nodes.Where(n => n.WriteGroups.Any(g => g.UnknownColumns && g.Via != null && activityAssemblies.TryGetValue(g.Via, out var a) && a.Id == assembly.Id)).Select(n => n.Entity))
                    .Where(e => e != "*" && e != "none").Distinct().ToList();
                bool IsColumn(string entity, string literal)
                    => entity != null ? ColumnsOf(entity).Contains(literal) : stepEntities.Any(e => ColumnsOf(e).Contains(literal));

                Dictionary<string, TypeScanResult> scan;
                try
                {
                    var bytes = DownloadAssembly(context, assembly.Id, assembly.Name, ct);
                    if (bytes == null) continue;
                    scan = AssemblyScanner.Scan(bytes, metadata.IsEntity, IsColumn);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    context.Warnings.Add($"Assembly scan {assembly.Name}: {ex.Message}");
                    continue;
                }

                foreach (var node in steps.Where(n => n.AssemblyId == assembly.Id))
                {
                    if (!scan.TryGetValue(node.TypeName, out var result)) continue;
                    node.HasDepthGuard |= result.UsesDepth;
                    node.ComparesPreImage |= result.UsesPreImage;
                    if (node.WritesSource != WritesSource.Unknown) continue; // annotations win
                    var writes = Writes(result, node.Entity);
                    node.Writes = writes.TryGetValue(node.Entity, out var own) ? own.Where(c => ColumnsOf(node.Entity).Contains(c)).ToList() : new List<string>();
                    node.WritesOtherTables = writes.Where(kv => !string.Equals(kv.Key, node.Entity, StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(kv => kv.Key, kv => kv.Value.ToList(), StringComparer.OrdinalIgnoreCase);
                    if (result.ServiceCalls.Contains("Create"))
                        node.Detail = AppendLine(node.Detail, Core.Localization.L.T("Detail.ScanCreate"));
                    node.Detail = AppendLine(node.Detail, $"{Core.Localization.L.T("Detail.ScanCalls")}: {string.Join(", ", result.ServiceCalls.DefaultIfEmpty("-"))}");
                    node.WritesSource = WritesSource.AssemblyScan;
                }

                foreach (var node in nodes.Where(n => n.WriteGroups.Any(g => g.UnknownColumns && g.Via != null && scan.ContainsKey(g.Via))))
                {
                    node.WriteGroups = node.WriteGroups.SelectMany(g =>
                    {
                        if (!g.UnknownColumns || g.Via == null || !scan.TryGetValue(g.Via, out var result)) return new[] { g };
                        return Writes(result, g.Entity).Select(kv => new WriteGroup
                        {
                            Entity = kv.Key,
                            Columns = kv.Value.Where(c => ColumnsOf(kv.Key).Contains(c)).ToList(),
                            Condition = g.Condition,
                            Via = g.Via
                        }).Where(x => x.Columns.Count > 0).ToArray();
                    }).ToList();
                    WorkflowNodes.ApplyFlatWrites(node);
                }
            }
        }

        /// <summary>Columns written per table (literal assignments and early-bound setters); "" = the table of the element.</summary>
        private static Dictionary<string, HashSet<string>> Writes(TypeScanResult result, string ownEntity)
        {
            var writes = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in new[] { result.WrittenColumns, result.EarlyBoundWrites })
                foreach (var kv in source)
                {
                    var entity = string.IsNullOrEmpty(kv.Key) ? ownEntity : kv.Key;
                    if (!writes.TryGetValue(entity, out var set)) writes[entity] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    set.UnionWith(kv.Value);
                }
            return writes;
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

        private static bool IsCodeElement(EventNode n)
            => n.Kind == EventKind.PluginStep || n.Kind == EventKind.CustomApiMain || n.Kind == EventKind.Webhook || n.Kind == EventKind.ServiceEndpoint;

        private static string AppendLine(string text, string line)
            => string.IsNullOrEmpty(text) ? line : text + Environment.NewLine + line;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Settings;
using EventPipelineInspector.Core.Sources;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>
    /// Columns written by plugins: unknown by default, declared in the annotations file, or detected by reading the assembly
    /// (assembly scan: EventPipelineInspector.Dataverse).
    /// Annotations always win over the heuristic.
    /// </summary>
    public static class PluginWritesResolver
    {
        /// <summary>
        /// Applies the annotations file: plugin steps, Custom APIs, webhooks / service endpoints (writes of the external system,
        /// keyed by the endpoint name) and custom workflow activities used by workflows.
        /// </summary>
        public static void ApplyAnnotations(IEnumerable<EventNode> nodes, PluginAnnotations annotations)
        {
            if (annotations == null || annotations.Count == 0) return;
            foreach (var node in nodes)
            {
                if (node.TypeName != null && IsCodeElement(node) && annotations.TryGetValue(node.TypeName, out var a))
                {
                    node.Writes = new List<string>();
                    node.WritesOtherTables = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in a.Writes)
                    {
                        var cols = kv.Value.Select(c => c.ToLowerInvariant()).Distinct().ToList();
                        if (IsOwnTable(kv.Key, node.Entity)) node.Writes.AddRange(cols);
                        else node.WritesOtherTables[kv.Key.ToLowerInvariant()] = cols;
                    }
                    node.Writes = node.Writes.Distinct().ToList();
                    node.CreatesRecords = a.Creates.Select(c => c.ToLowerInvariant()).ToList();
                    node.DeletesRecords = a.Deletes.Select(c => c.ToLowerInvariant()).ToList();
                    node.WriteGroups = new List<WriteGroup>();
                    node.WritesSource = WritesSource.Annotation;
                    ApplyGuards(node, a.Guards);
                    if (!string.IsNullOrEmpty(a.Notes) && (node.Detail == null || !node.Detail.Contains(a.Notes)))
                        node.Detail = AppendLine(node.Detail, a.Notes);
                }

                // Custom activities of workflows: replace the "unknown columns" groups by the declared writes.
                if (node.WriteGroups.Any(g => g.UnknownColumns && g.Via != null && annotations.ContainsKey(g.Via)))
                {
                    node.WriteGroups = node.WriteGroups.SelectMany(g =>
                        g.UnknownColumns && g.Via != null && annotations.TryGetValue(g.Via, out var activity)
                            ? Groups(activity, g.Entity, g.Condition, g.Via)
                            : new[] { g }).ToList();
                    WorkflowNodes.ApplyFlatWrites(node);
                }
            }
        }

        private static IEnumerable<WriteGroup> Groups(PluginAnnotation a, string entity, ConditionNode condition, string via)
        {
            foreach (var kv in a.Writes)
                yield return new WriteGroup
                {
                    Entity = IsOwnTable(kv.Key, entity) ? entity : kv.Key.ToLowerInvariant(),
                    Columns = kv.Value.Select(c => c.ToLowerInvariant()).ToList(),
                    Condition = condition,
                    Via = via
                };
            foreach (var t in a.Creates) yield return new WriteGroup { Entity = t.ToLowerInvariant(), Operation = "Create", Condition = condition, Via = via };
            foreach (var t in a.Deletes) yield return new WriteGroup { Entity = t.ToLowerInvariant(), Operation = "Delete", Condition = condition, Via = via };
        }

        internal static bool IsOwnTable(string key, string entity)
            => string.Equals(key, entity, StringComparison.OrdinalIgnoreCase) || key == "*" || string.Equals(key, "target", StringComparison.OrdinalIgnoreCase);

        internal static bool IsCodeElement(EventNode n)
            => n.Kind == EventKind.PluginStep || n.Kind == EventKind.CustomApiMain || n.Kind == EventKind.Webhook || n.Kind == EventKind.ServiceEndpoint;

        private static void ApplyGuards(EventNode node, IEnumerable<string> guards)
        {
            foreach (var g in guards ?? Enumerable.Empty<string>())
            {
                if (string.Equals(g, "depth", StringComparison.OrdinalIgnoreCase)) node.HasDepthGuard = true;
                if (string.Equals(g, "preimage", StringComparison.OrdinalIgnoreCase)) node.ComparesPreImage = true;
            }
        }


        internal static string AppendLine(string text, string line)
            => string.IsNullOrEmpty(text) ? line : text + Environment.NewLine + line;
    }
}

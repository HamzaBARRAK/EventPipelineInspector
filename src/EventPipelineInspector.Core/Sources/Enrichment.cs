using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Sources
{
    /// <summary>Completes the nodes read by every source: statistics, solutions, users, layers, Plugin Trace Log.</summary>
    public static class Enrichment
    {
        /// <summary>Execution statistics (plugintypestatistic) for the A04 / A05 rules and the duration estimate.</summary>
        public static void ApplyStatistics(IEnumerable<EventNode> nodes, IEnumerable<PluginTypeStatisticRecord> statistics)
        {
            var stats = statistics
                .GroupBy(s => s.PluginTypeId)
                .ToDictionary(g => g.Key, g => new ExecutionStatistics
                {
                    ExecuteCount = g.Sum(s => s.ExecuteCount ?? 0),
                    FailureCount = g.Sum(s => s.FailureCount ?? 0),
                    CrashCount = g.Sum(s => s.CrashCount ?? 0),
                    AverageExecuteTimeMs = Weighted(g)
                });

            foreach (var node in nodes.Where(n => n.PluginTypeId.HasValue))
                if (stats.TryGetValue(node.PluginTypeId.Value, out var s)) node.Statistics = s;
        }

        private static double Weighted(IEnumerable<PluginTypeStatisticRecord> rows)
        {
            var list = rows.Select(r => (Avg: (double)(r.AverageExecuteTimeMs ?? 0), Count: r.ExecuteCount ?? 0)).ToList();
            var total = list.Sum(x => x.Count);
            return total == 0 ? list.Select(x => x.Avg).DefaultIfEmpty(0).Average() : list.Sum(x => x.Avg * x.Count) / total;
        }

        /// <summary>
        /// Solutions containing each element (solution components 29 workflow and 92 step).
        /// Returns the solutions of each component (object id → solution ids).
        /// </summary>
        public static Dictionary<Guid, List<Guid>> ApplySolutions(IEnumerable<EventNode> nodes, IEnumerable<SolutionComponentRecord> components)
        {
            var byObject = components
                .GroupBy(c => c.ObjectId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var node in nodes)
            {
                if (!byObject.TryGetValue(node.Id, out var list))
                {
                    node.OutsideSolution = true;
                    continue;
                }
                var real = list.Where(c => !IsSystemSolution(c.SolutionUniqueName)).ToList();
                node.SolutionIds = real.Select(c => c.SolutionId).Distinct().ToList();
                node.Solutions = real.Select(c => c.SolutionFriendlyName).Distinct().ToList();
                node.ManagedSolutions = real.Where(c => c.SolutionIsManaged).Select(c => c.SolutionUniqueName).Distinct().ToList();
                node.OutsideSolution = node.Solutions.Count == 0;
            }
            return byObject.ToDictionary(k => k.Key, v => v.Value.Select(c => c.SolutionId).ToList());
        }

        public static bool IsSystemSolution(string uniqueName)
            => uniqueName == "Default" || uniqueName == "Active" || uniqueName == "Basic" || uniqueName == "System";

        /// <summary>Users and teams to read for the validity of run-as users (A09).</summary>
        public static List<Guid> RunAsUserIds(IEnumerable<EventNode> nodes)
            => nodes.Where(n => n.ImpersonatingUserId.HasValue).Select(n => n.ImpersonatingUserId.Value).Distinct().ToList();

        /// <summary>Validity of impersonated / run-as users (A09). Owners of workflows can also be teams: a team owner is always valid.</summary>
        public static void ApplyUsers(IEnumerable<EventNode> nodes, IEnumerable<UserRecord> users, IEnumerable<Guid> teamIds)
        {
            var byId = new Dictionary<Guid, UserRecord>();
            foreach (var u in users) byId[u.Id] = u;
            var teams = new HashSet<Guid>(teamIds ?? Enumerable.Empty<Guid>());
            foreach (var node in nodes.Where(n => n.ImpersonatingUserId.HasValue))
            {
                var id = node.ImpersonatingUserId.Value;
                if (teams.Contains(id)) { node.RunAsUserIsValid = true; continue; }
                if (!byId.TryGetValue(id, out var user)) { node.RunAsUserIsValid = false; continue; }
                node.RunAsUserIsValid = !user.IsDisabled;
                if (node.RunAs == null || node.RunAs == id.ToString()) node.RunAs = user.FullName;
            }
        }

        /// <summary>Managed elements whose layers are read (A13), grouped by component, with the solution component name to query.</summary>
        public static List<(Guid ComponentId, string ComponentName, List<EventNode> Nodes)> LayerCandidates(IEnumerable<EventNode> nodes, int maxComponents)
            => nodes.Where(n => n.IsManaged && !n.IsMicrosoft &&
                                (n.Kind == EventKind.PluginStep || n.Kind == EventKind.Webhook || n.Kind == EventKind.ServiceEndpoint
                                 || n.Kind == EventKind.RealtimeWorkflow || n.Kind == EventKind.BackgroundWorkflow
                                 || n.Kind == EventKind.CloudFlow || n.Kind == EventKind.BusinessRule))
                .GroupBy(n => n.Id)
                .Take(maxComponents)
                .Select(g =>
                {
                    var kind = g.First().Kind;
                    var name = kind == EventKind.PluginStep || kind == EventKind.Webhook || kind == EventKind.ServiceEndpoint ? "SdkMessageProcessingStep" : "Workflow";
                    return (g.Key, name, g.ToList());
                })
                .ToList();

        /// <summary>Unmanaged (Active) layer on a managed element (A13), from the solution names of its layers.</summary>
        public static void ApplyLayers(IEnumerable<EventNode> nodes, IEnumerable<string> layerSolutionNames)
        {
            var active = layerSolutionNames.Any(l => string.Equals(l, "Active", StringComparison.OrdinalIgnoreCase));
            foreach (var node in nodes) node.HasUnmanagedLayer = active;
        }

        /// <summary>"Observed mode": groups Plugin Trace Log executions by correlation id and nests child pipelines by depth.</summary>
        public static List<ObservedOperation> ObservedOperations(IEnumerable<ObservedExecution> executions)
        {
            var result = new List<ObservedOperation>();
            foreach (var group in executions.GroupBy(e => e.CorrelationId))
            {
                var ordered = group.OrderBy(e => e.StartTime ?? DateTime.MinValue).ThenBy(e => e.Depth).ToList();
                var operation = new ObservedOperation
                {
                    CorrelationId = group.Key,
                    StartTime = ordered.First().StartTime,
                    ExecutionCount = ordered.Count,
                    MaxDepth = ordered.Max(e => e.Depth),
                    TotalDurationMs = ordered.Where(e => e.Depth == ordered.Min(x => x.Depth)).Sum(e => e.DurationMs),
                    HasFailure = ordered.Any(e => e.Failed)
                };

                var stack = new Stack<ObservedExecution>();
                foreach (var e in ordered)
                {
                    while (stack.Count > 0 && stack.Peek().Depth >= e.Depth) stack.Pop();
                    if (stack.Count == 0) operation.Roots.Add(e);
                    else stack.Peek().Children.Add(e);
                    stack.Push(e);
                }
                result.Add(operation);
            }
            return result.OrderByDescending(o => o.StartTime).ToList();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Readers
{
    /// <summary>Execution statistics (plugintypestatistic) for the A04 / A05 rules and the duration estimate.</summary>
    public class StatisticsReader : INodeEnricher
    {
        public string Name => "Statistics";
        public int Order => 10;

        public void Enrich(ReadContext context, IList<EventNode> nodes, CancellationToken ct)
        {
            var stats = context.TryRetrieveAll(Name, new QueryExpression("plugintypestatistic")
            {
                ColumnSet = new ColumnSet("plugintypeid", "averageexecutetimeinmilliseconds", "executecount", "failurecount", "crashcount")
            }, ct)
            .GroupBy(s => s.Ref("plugintypeid")?.Id ?? Guid.Empty)
            .ToDictionary(g => g.Key, g => new ExecutionStatistics
            {
                ExecuteCount = g.Sum(s => s.Get<int?>("executecount") ?? 0),
                FailureCount = g.Sum(s => s.Get<int?>("failurecount") ?? 0),
                CrashCount = g.Sum(s => s.Get<int?>("crashcount") ?? 0),
                AverageExecuteTimeMs = Weighted(g)
            });

            foreach (var node in nodes.Where(n => n.PluginTypeId.HasValue))
                if (stats.TryGetValue(node.PluginTypeId.Value, out var s)) node.Statistics = s;
        }

        private static double Weighted(IEnumerable<Entity> rows)
        {
            var list = rows.Select(r => (Avg: (double)(r.Get<int?>("averageexecutetimeinmilliseconds") ?? 0), Count: r.Get<int?>("executecount") ?? 0)).ToList();
            var total = list.Sum(x => x.Count);
            return total == 0 ? list.Select(x => x.Avg).DefaultIfEmpty(0).Average() : list.Sum(x => x.Avg * x.Count) / total;
        }
    }

    /// <summary>Solutions containing each element (29 workflow, 90 plugin type, 91 assembly, 92 step).</summary>
    public class SolutionMembershipReader : INodeEnricher
    {
        public string Name => "Solutions";
        public int Order => 20;

        public void Enrich(ReadContext context, IList<EventNode> nodes, CancellationToken ct)
        {
            var q = new QueryExpression("solutioncomponent") { ColumnSet = new ColumnSet("objectid", "componenttype", "solutionid") };
            q.Criteria.AddCondition("componenttype", ConditionOperator.In, 29, 92);
            var sol = q.AddLink("solution", "solutionid", "solutionid");
            sol.EntityAlias = "sol";
            sol.Columns = new ColumnSet("uniquename", "friendlyname", "ismanaged", "isvisible");
            var components = context.TryRetrieveAll(Name, q, ct);

            var byObject = components
                .GroupBy(c => c.Get<Guid>("objectid"))
                .ToDictionary(g => g.Key, g => g.ToList());
            context.Items[SharedItems.SolutionMembership] = byObject.ToDictionary(k => k.Key, v => v.Value.Select(c => c.Get<EntityReference>("solutionid")?.Id ?? Guid.Empty).ToList());

            foreach (var node in nodes)
            {
                if (!byObject.TryGetValue(node.Id, out var list))
                {
                    node.OutsideSolution = true;
                    continue;
                }
                var real = list.Where(c => !IsSystemSolution(c.Text("sol.uniquename"))).ToList();
                node.SolutionIds = real.Select(c => c.Get<EntityReference>("solutionid")?.Id ?? Guid.Empty).Distinct().ToList();
                node.Solutions = real.Select(c => c.Text("sol.friendlyname")).Distinct().ToList();
                node.ManagedSolutions = real.Where(c => c.Bool("sol.ismanaged")).Select(c => c.Text("sol.uniquename")).Distinct().ToList();
                node.OutsideSolution = node.Solutions.Count == 0;
            }
        }

        public static bool IsSystemSolution(string uniqueName)
            => uniqueName == "Default" || uniqueName == "Active" || uniqueName == "Basic" || uniqueName == "System";
    }

    /// <summary>Validity of impersonated / run-as users (A09).</summary>
    public class UserValidityReader : INodeEnricher
    {
        public string Name => "Users";
        public int Order => 30;

        public void Enrich(ReadContext context, IList<EventNode> nodes, CancellationToken ct)
        {
            var ids = nodes.Where(n => n.ImpersonatingUserId.HasValue).Select(n => n.ImpersonatingUserId.Value).Distinct().ToList();
            if (ids.Count == 0) return;

            var users = new Dictionary<Guid, Entity>();
            foreach (var chunk in Chunk(ids, 400))
            {
                var q = new QueryExpression("systemuser") { ColumnSet = new ColumnSet("fullname", "isdisabled", "accessmode") };
                q.Criteria.AddCondition("systemuserid", ConditionOperator.In, chunk.Cast<object>().ToArray());
                foreach (var u in context.TryRetrieveAll(Name, q, ct)) users[u.Id] = u;
            }

            // Owners of workflows can also be teams: a team owner is always valid.
            var teamIds = new HashSet<Guid>();
            var missing = ids.Where(i => !users.ContainsKey(i)).ToList();
            foreach (var chunk in Chunk(missing, 400))
            {
                var q = new QueryExpression("team") { ColumnSet = new ColumnSet("name") };
                q.Criteria.AddCondition("teamid", ConditionOperator.In, chunk.Cast<object>().ToArray());
                foreach (var t in context.TryRetrieveAll(Name, q, ct)) teamIds.Add(t.Id);
            }

            foreach (var node in nodes.Where(n => n.ImpersonatingUserId.HasValue))
            {
                var id = node.ImpersonatingUserId.Value;
                if (teamIds.Contains(id)) { node.RunAsUserIsValid = true; continue; }
                if (!users.TryGetValue(id, out var user)) { node.RunAsUserIsValid = false; continue; }
                node.RunAsUserIsValid = !user.Bool("isdisabled");
                if (node.RunAs == null || node.RunAs == id.ToString()) node.RunAs = user.Text("fullname");
            }
        }

        private static IEnumerable<List<T>> Chunk<T>(List<T> source, int size)
        {
            for (var i = 0; i < source.Count; i += size) yield return source.Skip(i).Take(size).ToList();
        }
    }

    /// <summary>Unmanaged (Active) layers on managed steps and workflows (A13).</summary>
    public class ComponentLayerReader : INodeEnricher
    {
        public string Name => "Component layers";
        public int Order => 40;

        /// <summary>Layers are read one component at a time: limit the cost on large environments.</summary>
        public int MaxComponents { get; set; } = 400;

        public void Enrich(ReadContext context, IList<EventNode> nodes, CancellationToken ct)
        {
            var candidates = nodes.Where(n => n.IsManaged && !n.IsMicrosoft &&
                                              (n.Kind == EventKind.PluginStep || n.Kind == EventKind.Webhook || n.Kind == EventKind.ServiceEndpoint
                                               || n.Kind == EventKind.RealtimeWorkflow || n.Kind == EventKind.BackgroundWorkflow
                                               || n.Kind == EventKind.CloudFlow || n.Kind == EventKind.BusinessRule))
                .GroupBy(n => n.Id)
                .Take(MaxComponents)
                .ToList();

            foreach (var group in candidates)
            {
                ct.ThrowIfCancellationRequested();
                var componentName = group.First().Kind == EventKind.PluginStep || group.First().Kind == EventKind.Webhook || group.First().Kind == EventKind.ServiceEndpoint
                    ? "SdkMessageProcessingStep" : "Workflow";
                var q = new QueryExpression("msdyn_componentlayer") { ColumnSet = new ColumnSet("msdyn_solutionname", "msdyn_order") };
                q.Criteria.AddCondition("msdyn_componentid", ConditionOperator.Equal, group.Key.ToString());
                q.Criteria.AddCondition("msdyn_solutioncomponentname", ConditionOperator.Equal, componentName);
                List<Entity> layers;
                try
                {
                    layers = context.RetrieveAll(Name, q, ct);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    context.Warnings.Add($"{Name}: {ex.Message}");
                    return; // virtual table unavailable: skip A13 for the whole load
                }
                var active = layers.Any(l => string.Equals(l.Text("msdyn_solutionname"), "Active", StringComparison.OrdinalIgnoreCase));
                foreach (var node in group) node.HasUnmanagedLayer = active;
            }
        }
    }
}

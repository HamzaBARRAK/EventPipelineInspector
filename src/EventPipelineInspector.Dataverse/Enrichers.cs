using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Sources;

namespace EventPipelineInspector.Dataverse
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
            }, ct).Select(s => new PluginTypeStatisticRecord
            {
                PluginTypeId = s.Ref("plugintypeid")?.Id ?? Guid.Empty,
                AverageExecuteTimeMs = s.Get<int?>("averageexecutetimeinmilliseconds"),
                ExecuteCount = s.Get<int?>("executecount"),
                FailureCount = s.Get<int?>("failurecount"),
                CrashCount = s.Get<int?>("crashcount")
            }).ToList();
            Enrichment.ApplyStatistics(nodes, stats);
        }
    }

    /// <summary>Solutions containing each element (29 workflow, 92 step).</summary>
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
            var components = context.TryRetrieveAll(Name, q, ct).Select(c => new SolutionComponentRecord
            {
                ObjectId = c.Get<Guid>("objectid"),
                SolutionId = c.Get<EntityReference>("solutionid")?.Id ?? Guid.Empty,
                SolutionUniqueName = c.Text("sol.uniquename"),
                SolutionFriendlyName = c.Text("sol.friendlyname"),
                SolutionIsManaged = c.Bool("sol.ismanaged")
            }).ToList();
            context.Items[SharedItems.SolutionMembership] = Enrichment.ApplySolutions(nodes, components);
        }
    }

    /// <summary>Validity of impersonated / run-as users (A09).</summary>
    public class UserValidityReader : INodeEnricher
    {
        public string Name => "Users";
        public int Order => 30;

        public void Enrich(ReadContext context, IList<EventNode> nodes, CancellationToken ct)
        {
            var ids = Enrichment.RunAsUserIds(nodes);
            if (ids.Count == 0) return;

            var users = new List<UserRecord>();
            foreach (var chunk in Chunk(ids, 400))
            {
                var q = new QueryExpression("systemuser") { ColumnSet = new ColumnSet("fullname", "isdisabled", "accessmode") };
                q.Criteria.AddCondition("systemuserid", ConditionOperator.In, chunk.Cast<object>().ToArray());
                users.AddRange(context.TryRetrieveAll(Name, q, ct).Select(u => new UserRecord { Id = u.Id, FullName = u.Text("fullname"), IsDisabled = u.Bool("isdisabled") }));
            }

            // Owners of workflows can also be teams.
            var teamIds = new HashSet<Guid>();
            var found = new HashSet<Guid>(users.Select(u => u.Id));
            var missing = ids.Where(i => !found.Contains(i)).ToList();
            foreach (var chunk in Chunk(missing, 400))
            {
                var q = new QueryExpression("team") { ColumnSet = new ColumnSet("name") };
                q.Criteria.AddCondition("teamid", ConditionOperator.In, chunk.Cast<object>().ToArray());
                foreach (var t in context.TryRetrieveAll(Name, q, ct)) teamIds.Add(t.Id);
            }

            Enrichment.ApplyUsers(nodes, users, teamIds);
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
            foreach (var (componentId, componentName, group) in Enrichment.LayerCandidates(nodes, MaxComponents))
            {
                ct.ThrowIfCancellationRequested();
                var q = new QueryExpression("msdyn_componentlayer") { ColumnSet = new ColumnSet("msdyn_solutionname", "msdyn_order") };
                q.Criteria.AddCondition("msdyn_componentid", ConditionOperator.Equal, componentId.ToString());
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
                Enrichment.ApplyLayers(group, layers.Select(l => l.Text("msdyn_solutionname")));
            }
        }
    }
}

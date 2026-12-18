using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Readers;
using EventPipelineInspector.Core.Settings;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>Progress of an environment load.</summary>
    public class LoadProgress
    {
        public int Percent { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Runs every reader in parallel, merges and deduplicates the nodes, then builds the ordered graph of a table and a message.
    /// </summary>
    public class EventGraphBuilder
    {
        public static readonly Guid SystemAdministratorRoleTemplate = new Guid("627090FF-40A3-4053-8790-584EDC5BE201");

        public static string ToolVersion => typeof(EventGraphBuilder).Assembly.GetName().Version.ToString();

        /// <summary>Readers discovered by reflection in the loaded assemblies (Core and extensions).</summary>
        public static List<IEventSourceReader> DiscoverReaders(params Assembly[] extraAssemblies)
            => Discover<IEventSourceReader>(extraAssemblies).OrderBy(r => r.Order).ToList();

        public static List<INodeEnricher> DiscoverEnrichers(params Assembly[] extraAssemblies)
            => Discover<INodeEnricher>(extraAssemblies).OrderBy(r => r.Order).ToList();

        internal static IEnumerable<T> Discover<T>(Assembly[] extraAssemblies)
        {
            var assemblies = new[] { typeof(EventGraphBuilder).Assembly }.Concat(extraAssemblies ?? Array.Empty<Assembly>()).Distinct();
            return assemblies
                .SelectMany(a => { try { return a.GetTypes(); } catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null); } })
                .Where(t => typeof(T).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface && t.GetConstructor(Type.EmptyTypes) != null)
                .Select(t => (T)Activator.CreateInstance(t));
        }

        /// <summary>
        /// Reads the whole environment once. Disabled and Microsoft elements are always loaded: the display filters do not need a reload.
        /// </summary>
        public EnvironmentSnapshot LoadEnvironment(ReadContext context, RuleSettings settings, PluginAnnotations annotations,
            IProgress<LoadProgress> progress, CancellationToken ct)
        {
            settings = settings ?? new RuleSettings();
            var snapshot = new EnvironmentSnapshot { ToolVersion = ToolVersion };
            var query = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true };

            progress?.Report(new LoadProgress { Percent = 2, Message = "Organization" });
            var whoAmI = (WhoAmIResponse)context.Execute("Organization", new WhoAmIRequest(), ct);
            snapshot.OrganizationId = whoAmI.OrganizationId;
            try
            {
                var version = (RetrieveVersionResponse)context.Execute("Organization", new RetrieveVersionRequest(), ct);
                snapshot.OrganizationVersion = version.Version;
                // On-premises 9.0 / 9.1 have neither cloud flows nor callbackregistration.
                context.IsOnline = !Version.TryParse(version.Version, out var v) || v.Major > 9 || (v.Major == 9 && v.Minor >= 2);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                snapshot.Warnings.Add(ex.Message);
            }
            try
            {
                var org = (RetrieveCurrentOrganizationResponse)context.Execute("Organization", new RetrieveCurrentOrganizationRequest(), ct);
                snapshot.EnvironmentId = org.Detail?.EnvironmentId;
                snapshot.EnvironmentName = org.Detail?.FriendlyName;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                // not available on-premises
            }
            snapshot.IsSystemAdministrator = IsSystemAdministrator(context, whoAmI.UserId, ct);
            if (!snapshot.IsSystemAdministrator)
                snapshot.Warnings.Add(Localization.L.T("Warning.NotAdmin"));

            progress?.Report(new LoadProgress { Percent = 5, Message = "Metadata" });
            var metadata = new EntityMetadataCache(context);
            metadata.LoadEntities(ct);
            snapshot.Metadata = metadata;
            snapshot.Entities = metadata.Entities;
            snapshot.Solutions = LoadSolutions(context, ct);

            var readers = DiscoverReaders();
            var done = 0;
            var results = new List<EventNode>[readers.Count];
            Parallel.For(0, readers.Count, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = 4 }, i =>
            {
                try
                {
                    results[i] = readers[i].Read(context, query, ct).ToList();
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    results[i] = new List<EventNode>();
                    context.Warnings.Add($"{readers[i].SourceName}: {ex.Message}");
                }
                var n = Interlocked.Increment(ref done);
                progress?.Report(new LoadProgress { Percent = 10 + 60 * n / readers.Count, Message = readers[i].SourceName });
            });

            var nodes = Merge(results.SelectMany(r => r));

            var enrichers = DiscoverEnrichers().Where(e => settings.CheckComponentLayers || !(e is ComponentLayerReader)).ToList();
            Parallel.ForEach(enrichers, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = 4 }, enricher =>
            {
                try
                {
                    enricher.Enrich(context, nodes, ct);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    context.Warnings.Add($"{enricher.Name}: {ex.Message}");
                }
                progress?.Report(new LoadProgress { Percent = 75, Message = enricher.Name });
            });

            PluginWritesResolver.ApplyAnnotations(nodes, annotations);
            if (settings.ScanAssemblies)
            {
                progress?.Report(new LoadProgress { Percent = 85, Message = "Assembly scan" });
                PluginWritesResolver.ScanAssemblies(context, nodes, metadata, ct);
            }

            ApplyMicrosoftFlag(nodes, settings);
            snapshot.Nodes = nodes.ToList();
            snapshot.Warnings.AddRange(context.Warnings.Distinct());
            snapshot.Log = context.Log.ToList();
            progress?.Report(new LoadProgress { Percent = 100, Message = "Done" });
            return snapshot;
        }

        /// <summary>
        /// Deduplicates: a real-time workflow is registered both as a workflow and as an internal step; a node key appears once.
        /// </summary>
        public static List<EventNode> Merge(IEnumerable<EventNode> nodes)
        {
            return nodes
                .Where(n => !(n.Kind == EventKind.PluginStep && string.Equals(n.TypeName, PluginStepReader.SyncWorkflowPluginType, StringComparison.OrdinalIgnoreCase)))
                .GroupBy(n => n.Key)
                .Select(g => g.First())
                .ToList();
        }

        public static void ApplyMicrosoftFlag(IEnumerable<EventNode> nodes, RuleSettings settings)
        {
            foreach (var n in nodes)
                if (!n.IsMicrosoft && (settings.HasIgnoredPrefix(n.Name) || settings.HasIgnoredPrefix(n.TypeName) || settings.HasIgnoredPrefix(n.AssemblyName)))
                    n.IsMicrosoft = true;
        }

        /// <summary>Ordered graph of one table and one message, computed in memory from the snapshot.</summary>
        public EventGraph BuildGraph(EnvironmentSnapshot snapshot, string entity, string message, PipelineQuery filters)
        {
            filters = filters ?? new PipelineQuery();
            var graph = new EventGraph
            {
                EnvironmentName = snapshot.EnvironmentName,
                EnvironmentUrl = snapshot.EnvironmentUrl,
                OrganizationId = snapshot.OrganizationId,
                Entity = entity,
                EntityDisplayName = snapshot.Entity(entity)?.DisplayName,
                Message = message,
                ToolVersion = snapshot.ToolVersion,
                Columns = snapshot.CachedColumnsOf(entity)
            };

            var selected = new List<EventNode>();
            foreach (var node in snapshot.NodesOf(entity))
            {
                if (!IsVisible(node, filters)) continue;
                if (string.Equals(node.Message, message, StringComparison.OrdinalIgnoreCase))
                {
                    selected.Add(node);
                    continue;
                }
                var implicitNode = ImplicitFor(node, message);
                if (implicitNode != null) selected.Add(implicitNode);
            }

            if (filters.IncludeInformational && entity != "*")
                selected.AddRange(EntityMetadataCache.CalculatedColumnNodes(entity, graph.Columns, message));

            graph.Nodes = PipelineOrderer.Order(selected);

            if (string.Equals(message, "Assign", StringComparison.OrdinalIgnoreCase) || message.StartsWith("SetState", StringComparison.OrdinalIgnoreCase))
                graph.Warnings.Add(Localization.L.T("Warning.ImplicitUpdate"));
            return graph;
        }

        public static bool IsVisible(EventNode node, PipelineQuery filters)
        {
            if (!filters.IncludeDisabled && node.State == NodeState.Disabled) return false;
            if (!filters.IncludeMicrosoft && node.IsMicrosoft) return false;
            if (!filters.IncludeInformational && node.Mode == ExecutionMode.Informational) return false;
            if (!filters.IncludeClientScripts && node.Mode == ExecutionMode.Client) return false;
            if (filters.RestrictToSolution && filters.SolutionId.HasValue && !node.SolutionIds.Contains(filters.SolutionId.Value)) return false;
            return true;
        }

        /// <summary>
        /// Special Update behaviours: an Update containing ownerid / statecode also runs the Assign / SetState steps,
        /// and an Assign / SetState request also runs the Update steps.
        /// </summary>
        internal static EventNode ImplicitFor(EventNode node, string message)
        {
            List<string> columns = null;
            if (string.Equals(message, "Update", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(node.Message, "Assign", StringComparison.OrdinalIgnoreCase)) columns = new List<string> { "ownerid" };
                else if (node.Message != null && node.Message.StartsWith("SetState", StringComparison.OrdinalIgnoreCase)) columns = new List<string> { "statecode", "statuscode" };
            }
            else if (string.Equals(node.Message, "Update", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(message, "Assign", StringComparison.OrdinalIgnoreCase)) columns = new List<string> { "ownerid" };
                else if (message.StartsWith("SetState", StringComparison.OrdinalIgnoreCase)) columns = new List<string> { "statecode", "statuscode" };
            }
            if (columns == null) return null;

            // Only nodes that would really run for these columns.
            if (string.Equals(node.Message, "Update", StringComparison.OrdinalIgnoreCase) && node.HasFilter
                && !node.FilteringAttributes.Intersect(columns, StringComparer.OrdinalIgnoreCase).Any())
                return null;

            var clone = node.CloneFor(message);
            clone.ViaMessage = node.Message;
            clone.ImplicitTriggerColumns = columns;
            return clone;
        }

        private static bool IsSystemAdministrator(ReadContext context, Guid userId, CancellationToken ct)
        {
            try
            {
                var direct = new QueryExpression("role") { ColumnSet = new ColumnSet("roleid"), TopCount = 1 };
                direct.Criteria.AddCondition("roletemplateid", ConditionOperator.Equal, SystemAdministratorRoleTemplate);
                var link = direct.AddLink("systemuserroles", "roleid", "roleid");
                link.LinkCriteria.AddCondition("systemuserid", ConditionOperator.Equal, userId);
                if (context.ThreadService.RetrieveMultiple(direct).Entities.Count > 0) return true;

                var viaTeam = new QueryExpression("role") { ColumnSet = new ColumnSet("roleid"), TopCount = 1 };
                viaTeam.Criteria.AddCondition("roletemplateid", ConditionOperator.Equal, SystemAdministratorRoleTemplate);
                var teamRoles = viaTeam.AddLink("teamroles", "roleid", "roleid");
                var membership = teamRoles.AddLink("teammembership", "teamid", "teamid");
                membership.LinkCriteria.AddCondition("systemuserid", ConditionOperator.Equal, userId);
                return context.ThreadService.RetrieveMultiple(viaTeam).Entities.Count > 0;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                context.Warnings.Add("Role check: " + ex.Message);
                return false;
            }
        }

        private static List<SolutionInfo> LoadSolutions(ReadContext context, CancellationToken ct)
        {
            var q = new QueryExpression("solution") { ColumnSet = new ColumnSet("uniquename", "friendlyname", "ismanaged", "version") };
            q.Criteria.AddCondition("isvisible", ConditionOperator.Equal, true);
            q.AddOrder("friendlyname", OrderType.Ascending);
            return context.TryRetrieveAll("Solutions", q, ct)
                .Select(s => new SolutionInfo
                {
                    Id = s.Id,
                    UniqueName = s.Text("uniquename"),
                    FriendlyName = s.Text("friendlyname"),
                    IsManaged = s.Bool("ismanaged"),
                    Version = s.Text("version")
                })
                .Where(s => !SolutionMembershipReader.IsSystemSolution(s.UniqueName))
                .ToList();
        }
    }
}

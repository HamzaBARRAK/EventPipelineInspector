using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Settings;
using EventPipelineInspector.Core.Sources;

namespace EventPipelineInspector.Dataverse
{
    /// <summary>Progress of an environment load.</summary>
    public class LoadProgress
    {
        public int Percent { get; set; }
        public string Message { get; set; }
    }

    /// <summary>Runs every reader in parallel, merges and deduplicates the nodes, then completes them (enrichers, annotations, assembly scan).</summary>
    public class EnvironmentLoader
    {
        public static readonly Guid SystemAdministratorRoleTemplate = new Guid("627090FF-40A3-4053-8790-584EDC5BE201");

        /// <summary>Readers discovered by reflection in this assembly and the extensions.</summary>
        public static List<IEventSourceReader> DiscoverReaders(params Assembly[] extraAssemblies)
            => Discover<IEventSourceReader>(extraAssemblies).OrderBy(r => r.Order).ToList();

        public static List<INodeEnricher> DiscoverEnrichers(params Assembly[] extraAssemblies)
            => Discover<INodeEnricher>(extraAssemblies).OrderBy(r => r.Order).ToList();

        private static IEnumerable<T> Discover<T>(Assembly[] extraAssemblies)
        {
            var assemblies = new[] { typeof(EnvironmentLoader).Assembly }.Concat(extraAssemblies ?? Array.Empty<Assembly>()).Distinct();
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
            var snapshot = new EnvironmentSnapshot { ToolVersion = EventGraphBuilder.ToolVersion };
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
                snapshot.Warnings.Add(Core.Localization.L.T("Warning.NotAdmin"));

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

            var nodes = EventGraphBuilder.Merge(results.SelectMany(r => r));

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
                AssemblyWritesScanner.ScanAssemblies(context, nodes, metadata, ct);
            }

            EventGraphBuilder.ApplyMicrosoftFlag(nodes, settings);
            snapshot.Nodes = nodes.ToList();
            snapshot.Warnings.AddRange(context.Warnings.Distinct());
            snapshot.Log = context.Log.ToList();
            progress?.Report(new LoadProgress { Percent = 100, Message = "Done" });
            return snapshot;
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
                .Where(s => !Enrichment.IsSystemSolution(s.UniqueName))
                .ToList();
        }
    }

    /// <summary>
    /// "Observed mode": reads the Plugin Trace Log, groups executions by correlation id and nests child pipelines by depth.
    /// It shows cascades that static analysis cannot see (a plugin calling service.Update on another table).
    /// </summary>
    public class TraceLogReader
    {
        public const string Source = "Plugin Trace Log";

        public List<ObservedOperation> Read(ReadContext context, string entity, string message, DateTime since, int maxRows, CancellationToken ct)
        {
            // 1. Correlation ids of operations that touched the table / message.
            var rootQuery = new QueryExpression("plugintracelog")
            {
                ColumnSet = new ColumnSet("correlationid"),
                TopCount = Math.Min(maxRows, 5000)
            };
            rootQuery.Criteria.AddCondition("createdon", ConditionOperator.GreaterEqual, since);
            if (!string.IsNullOrEmpty(entity)) rootQuery.Criteria.AddCondition("primaryentity", ConditionOperator.Equal, entity);
            if (!string.IsNullOrEmpty(message)) rootQuery.Criteria.AddCondition("messagename", ConditionOperator.Equal, message);
            rootQuery.AddOrder("createdon", OrderType.Descending);

            var correlationIds = Retrieve(context, rootQuery, ct)
                .Select(r => r.Get<Guid?>("correlationid"))
                .Where(g => g.HasValue)
                .Select(g => g.Value)
                .Distinct()
                .Take(200)
                .ToList();
            if (correlationIds.Count == 0) return new List<ObservedOperation>();

            // 2. Every execution of those operations, whatever the table (cascades).
            var rows = new List<Microsoft.Xrm.Sdk.Entity>();
            foreach (var chunk in Chunk(correlationIds, 100))
            {
                var q = new QueryExpression("plugintracelog")
                {
                    ColumnSet = new ColumnSet("correlationid", "requestid", "pluginstepid", "typename", "messagename", "primaryentity",
                        "depth", "mode", "operationtype", "performanceexecutionstarttime", "performanceexecutionduration",
                        "exceptiondetails", "messageblock", "createdon")
                };
                q.Criteria.AddCondition("correlationid", ConditionOperator.In, chunk.Cast<object>().ToArray());
                rows.AddRange(context.RetrieveAll(Source, q, ct));
            }

            return Enrichment.ObservedOperations(rows.Select(ToExecution));
        }

        private static ObservedExecution ToExecution(Microsoft.Xrm.Sdk.Entity r) => new ObservedExecution
        {
            Id = r.Id,
            CorrelationId = r.Get<Guid?>("correlationid") ?? Guid.Empty,
            RequestId = r.Get<Guid?>("requestid"),
            StepId = r.Get<Guid?>("pluginstepid"),
            TypeName = r.Text("typename"),
            MessageName = r.Text("messagename"),
            PrimaryEntity = r.Text("primaryentity"),
            Depth = r.Get<int?>("depth") ?? 1,
            Mode = r.OptionValue("mode", 0),
            OperationType = r.OptionValue("operationtype", 1),
            StartTime = r.Get<DateTime?>("performanceexecutionstarttime") ?? r.Get<DateTime?>("createdon"),
            DurationMs = r.Get<int?>("performanceexecutionduration") ?? 0,
            ExceptionDetails = r.Text("exceptiondetails"),
            MessageBlock = r.Text("messageblock")
        };

        private static List<Microsoft.Xrm.Sdk.Entity> Retrieve(ReadContext context, QueryExpression q, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var list = context.ThreadService.RetrieveMultiple(q).Entities.ToList();
            context.AddLog(new QueryLogEntry { Source = Source, Description = "plugintracelog (top)", Rows = list.Count, DurationMs = sw.ElapsedMilliseconds });
            return list;
        }

        private static IEnumerable<List<T>> Chunk<T>(List<T> source, int size)
        {
            for (var i = 0; i < source.Count; i += size) yield return source.Skip(i).Take(size).ToList();
        }
    }
}

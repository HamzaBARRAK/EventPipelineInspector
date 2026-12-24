using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Sources;
using EventPipelineInspector.Core.Settings;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>
    /// Builds the ordered graph of a table and a message from an environment snapshot (in memory, no network call).
    /// The environment is loaded by EventPipelineInspector.Dataverse (EnvironmentLoader).
    /// </summary>
    public partial class EventGraphBuilder
    {
        /// <summary>Version of the assembly that contains the core: the host's version once the core is merged into it.</summary>
        public static string ToolVersion => typeof(EventGraphBuilder).Assembly.GetName().Version.ToString();

        /// <summary>Version of the core package ("1.2026.12.25"), fixed at build time: it does not depend on the host assembly.</summary>
        public static string CoreVersion => PackageVersion;

        internal static IEnumerable<T> Discover<T>(Assembly[] extraAssemblies)
        {
            var assemblies = new[] { typeof(EventGraphBuilder).Assembly }.Concat(extraAssemblies ?? Array.Empty<Assembly>()).Distinct();
            return assemblies
                .SelectMany(a => { try { return a.GetTypes(); } catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null); } })
                .Where(t => typeof(T).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface && t.GetConstructor(Type.EmptyTypes) != null)
                .Select(t => (T)Activator.CreateInstance(t));
        }

        /// <summary>
        /// Deduplicates: a real-time workflow is registered both as a workflow and as an internal step; a node key appears once.
        /// </summary>
        public static List<EventNode> Merge(IEnumerable<EventNode> nodes)
        {
            return nodes
                .Where(n => !(n.Kind == EventKind.PluginStep && string.Equals(n.TypeName, PluginStepNodes.SyncWorkflowPluginType, StringComparison.OrdinalIgnoreCase)))
                .GroupBy(n => n.Key)
                .Select(g => g.First())
                .ToList();
        }

        /// <summary>Flags as Microsoft the nodes whose name, type or assembly has an ignored prefix; nodes marked by the caller (<see cref="EventNode.Origin"/>) are left as they are.</summary>
        public static void ApplyMicrosoftFlag(IEnumerable<EventNode> nodes, RuleSettings settings)
        {
            foreach (var n in nodes)
                if (!n.IsMicrosoft && n.Origin == null && (settings.HasIgnoredPrefix(n.Name) || settings.HasIgnoredPrefix(n.TypeName) || settings.HasIgnoredPrefix(n.AssemblyName)))
                    n.IsMicrosoft = true;
        }

        /// <summary>
        /// Marks the nodes with the origin given by the caller (its own publisher rules, for example). A marked node gets
        /// <see cref="EventNode.IsMicrosoft"/> = true for <see cref="NodeOrigin.Microsoft"/> and false otherwise, so the filters,
        /// rules and exports follow the caller's decision. Nodes for which <paramref name="origin"/> returns null keep their flags.
        /// Call it on the snapshot nodes before building the graphs.
        /// </summary>
        public static void ApplyOrigins(IEnumerable<EventNode> nodes, Func<EventNode, NodeOrigin?> origin)
        {
            if (origin == null) throw new ArgumentNullException(nameof(origin));
            foreach (var n in nodes)
            {
                var value = origin(n);
                if (value == null) continue;
                n.Origin = value;
                n.IsMicrosoft = value == NodeOrigin.Microsoft;
            }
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
                selected.AddRange(InformationalNodes.CalculatedColumns(entity, graph.Columns, message));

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

    }
}

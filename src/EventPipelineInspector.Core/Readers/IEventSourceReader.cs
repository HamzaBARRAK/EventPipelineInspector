using System.Collections.Generic;
using System.Threading;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Readers
{
    /// <summary>
    /// Reads one automation source from Dataverse. Implementations are discovered by reflection:
    /// adding a source is adding a class with a public parameterless constructor.
    /// </summary>
    public interface IEventSourceReader
    {
        string SourceName { get; }

        /// <summary>Lower values run first when sources depend on each other's shared items.</summary>
        int Order { get; }

        IEnumerable<EventNode> Read(ReadContext context, PipelineQuery query, CancellationToken ct);
    }

    /// <summary>Completes nodes read by every source (solutions, statistics, users, layers...).</summary>
    public interface INodeEnricher
    {
        string Name { get; }
        int Order { get; }
        void Enrich(ReadContext context, IList<EventNode> nodes, CancellationToken ct);
    }

    /// <summary>Well-known names shared between readers through <see cref="ReadContext.Items"/>.</summary>
    public static class SharedItems
    {
        public const string Users = "users";
        public const string Workflows = "workflows";
        public const string SolutionMembership = "solutionmembership";
    }
}

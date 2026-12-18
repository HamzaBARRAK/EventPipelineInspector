using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>
    /// Timeline order: stage (PreValidation, PreOperation, MainOperation, PostOperation), then rank inside the stage,
    /// then the async lane (no guaranteed order, sorted by rank for readability), then the informational lanes.
    /// </summary>
    public static class PipelineOrderer
    {
        public static readonly Lane[] LaneOrder =
        {
            Lane.Declarative, Lane.PreValidation, Lane.PreOperation, Lane.MainOperation, Lane.PostOperation,
            Lane.Async, Lane.Informational, Lane.Client
        };

        public static List<EventNode> Order(IEnumerable<EventNode> nodes)
            => nodes.OrderBy(n => System.Array.IndexOf(LaneOrder, n.Lane))
                    .ThenBy(n => n.Rank)
                    .ThenBy(n => KindOrder(n.Kind))
                    .ThenBy(n => n.Name)
                    .ToList();

        /// <summary>Same rank in the same synchronous stage: the platform does not guarantee the order (A03).</summary>
        public static IEnumerable<List<EventNode>> SameRankGroups(IEnumerable<EventNode> nodes)
            => nodes.Where(n => n.Mode == ExecutionMode.Sync && n.State == NodeState.Active && n.Kind != EventKind.BusinessRule
                                && n.Kind != EventKind.CustomApiMain && string.IsNullOrEmpty(n.ViaMessage))
                    .GroupBy(n => (n.Entity, n.Message, n.Stage, n.Rank))
                    .Where(g => g.Count() > 1)
                    .Select(g => g.ToList());

        /// <summary>Keys of nodes sharing their rank with another node (badge "non deterministic order").</summary>
        public static HashSet<string> NonDeterministicKeys(IEnumerable<EventNode> nodes)
            => new HashSet<string>(SameRankGroups(nodes).SelectMany(g => g).Select(n => n.Key));

        private static int KindOrder(EventKind kind)
        {
            switch (kind)
            {
                case EventKind.BusinessRule: return 0;
                case EventKind.CustomApiMain: return 1;
                case EventKind.PluginStep: return 2;
                case EventKind.RealtimeWorkflow: return 3;
                case EventKind.Webhook:
                case EventKind.ServiceEndpoint: return 4;
                case EventKind.BackgroundWorkflow: return 5;
                case EventKind.CloudFlow: return 6;
                default: return 10;
            }
        }
    }
}

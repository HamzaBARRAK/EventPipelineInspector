using System;
using System.Collections.Generic;
using System.Linq;
using PipelineInspector.Core.Model;
using PipelineInspector.Core.Parsing;
using L = PipelineInspector.Core.Localization.L;

namespace PipelineInspector.Core.Engine
{
    /// <summary>
    /// "If I modify column X": classifies each element as triggered, conditional or not triggered, then follows the
    /// columns written by triggered elements (domino effect) wave after wave, on the same table and on other tables.
    /// </summary>
    public class SimulationEngine
    {
        private readonly Func<string, string, EventGraph> graphProvider;

        /// <param name="graphProvider">Returns the graph of a table and a message (used for cascades on other tables).</param>
        public SimulationEngine(Func<string, string, EventGraph> graphProvider)
        {
            this.graphProvider = graphProvider ?? throw new ArgumentNullException(nameof(graphProvider));
        }

        public SimulationResult Simulate(SimulationRequest request)
        {
            var result = new SimulationResult { Request = request };
            var maxWaves = Math.Max(1, request.MaxWaves);
            var seen = new HashSet<string>();

            var first = new PendingWave
            {
                Entity = request.Entity,
                Message = request.Message,
                Columns = new HashSet<string>(request.ChangedColumns.Select(c => c.ToLowerInvariant()), StringComparer.OrdinalIgnoreCase),
                AllColumns = request.CallerSendsAllColumns
            };
            AddImplicitColumns(first);
            var current = new List<PendingWave> { first };

            for (var depth = 1; current.Count > 0; depth++)
            {
                if (depth > maxWaves)
                {
                    result.DepthLimitReached = true;
                    result.Notes.Add(string.Format(L.T("Sim.DepthLimit"), maxWaves));
                    foreach (var pending in current) result.LoopNodeKeys.AddRange(pending.CausedBy.Where(k => !result.LoopNodeKeys.Contains(k)));
                    break;
                }

                var next = new Dictionary<string, PendingWave>(StringComparer.OrdinalIgnoreCase);
                foreach (var pending in current)
                {
                    var signature = $"{pending.Entity}|{pending.Message}|{string.Join(",", pending.Columns.OrderBy(c => c))}";
                    if (!seen.Add(signature))
                    {
                        // Same table, message and columns again: the chain loops.
                        result.LoopNodeKeys.AddRange(pending.CausedBy.Where(k => !result.LoopNodeKeys.Contains(k)));
                        result.Notes.Add(string.Format(L.T("Sim.LoopDetected"), pending.Entity, pending.Message, string.Join(", ", pending.Columns)));
                        continue;
                    }

                    var graph = graphProvider(pending.Entity, pending.Message);
                    if (graph == null) continue;

                    var wave = new SimulationWave
                    {
                        Number = depth,
                        Entity = pending.Entity,
                        Message = pending.Message,
                        Columns = pending.Columns.OrderBy(c => c).ToList(),
                        CausedBy = pending.CausedBy.ToList()
                    };

                    foreach (var node in graph.Nodes.Where(n => n.Mode != ExecutionMode.Client))
                    {
                        var item = Evaluate(node, pending, request.SampleValues);
                        wave.Items.Add(item);
                        if (item.Outcome == SimulationOutcome.NotTriggered || node.Mode == ExecutionMode.Informational) continue;

                        if (node.Writes.Count > 0 && node.WritesInSameOperation)
                        {
                            // Target changed before the operation: later elements of this wave see these columns.
                            var added = node.Writes.Where(c => pending.Columns.Add(c)).ToList();
                            if (added.Count > 0)
                                item.Reason += " · " + string.Format(L.T("Sim.TargetChanged"), string.Join(", ", added));
                        }
                        else if (node.Writes.Count > 0)
                        {
                            // Domino: writes of the element start the next wave.
                            Enqueue(next, node.Entity == "*" ? pending.Entity : node.Entity, "Update", node.Writes, node.Key);
                            if (node.Writes.Any(c => Triggers(node, c)))
                            {
                                if (!result.LoopNodeKeys.Contains(node.Key)) result.LoopNodeKeys.Add(node.Key);
                            }
                        }
                        if (!request.FollowOtherTables) continue;
                        foreach (var kv in node.WritesOtherTables.Where(kv => kv.Value.Count > 0))
                            Enqueue(next, kv.Key, "Update", kv.Value, node.Key);
                        foreach (var table in node.CreatesRecords)
                            Enqueue(next, table, "Create", Array.Empty<string>(), node.Key);
                        foreach (var table in node.DeletesRecords)
                            Enqueue(next, table, "Delete", Array.Empty<string>(), node.Key);
                    }

                    result.Waves.Add(wave);
                }
                current = next.Values.ToList();
            }

            if (result.Waves.SelectMany(w => w.Triggered).Any(i => i.Kind == EventKind.PluginStep && i.WritesSource == WritesSource.Unknown))
                result.Notes.Add(L.T("Sim.UnknownPluginWrites"));
            return result;
        }

        private static void Enqueue(Dictionary<string, PendingWave> next, string entity, string message, IEnumerable<string> columns, string causedBy)
        {
            var key = entity + "|" + message;
            if (!next.TryGetValue(key, out var wave))
                next[key] = wave = new PendingWave { Entity = entity, Message = message, Columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase) };
            wave.Columns.UnionWith(columns.Select(c => c.ToLowerInvariant()));
            if (!wave.CausedBy.Contains(causedBy)) wave.CausedBy.Add(causedBy);
            AddImplicitColumns(wave);
        }

        private static void AddImplicitColumns(PendingWave wave)
        {
            if (string.Equals(wave.Message, "Assign", StringComparison.OrdinalIgnoreCase)) wave.Columns.Add("ownerid");
            if (wave.Message.StartsWith("SetState", StringComparison.OrdinalIgnoreCase)) { wave.Columns.Add("statecode"); wave.Columns.Add("statuscode"); }
        }

        /// <summary>True when changing <paramref name="column"/> would trigger the node on Update.</summary>
        private static bool Triggers(EventNode node, string column)
        {
            var trigger = TriggerColumns(node);
            return trigger == null || trigger.Contains(column, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Columns that trigger the node on Update; null = every column.</summary>
        private static List<string> TriggerColumns(EventNode node)
        {
            switch (node.Kind)
            {
                case EventKind.RealtimeWorkflow:
                case EventKind.BackgroundWorkflow:
                    return node.TriggerAttributes.Count == 0 ? null : node.TriggerAttributes;
                case EventKind.BusinessRule:
                case EventKind.CalculatedColumn:
                case EventKind.RollupColumn:
                case EventKind.DuplicateDetectionRule:
                    return node.Reads.Count == 0 ? null : node.Reads;
                default:
                    return node.HasFilter ? node.FilteringAttributes : null;
            }
        }

        internal static SimulationItem Evaluate(EventNode node, PendingWave wave, IDictionary<string, object> samples)
        {
            var item = new SimulationItem
            {
                NodeKey = node.Key,
                NodeName = node.Name,
                Kind = node.Kind,
                Mode = node.Mode,
                Stage = node.Stage,
                Rank = node.Rank,
                Entity = wave.Entity,
                Message = wave.Message,
                WrittenColumns = node.Writes.ToList(),
                WritesSource = node.WritesSource,
                AverageDurationMs = node.Statistics?.AverageExecuteTimeMs
            };

            if (node.State == NodeState.Disabled)
                return Set(item, SimulationOutcome.NotTriggered, L.T("Sim.Disabled"));

            // Assign / SetState steps reached through an Update (or the reverse).
            if (node.ImplicitTriggerColumns.Count > 0)
            {
                var implicitMatch = node.ImplicitTriggerColumns.Where(c => wave.AllColumns || wave.Columns.Contains(c)).ToList();
                if (implicitMatch.Count == 0)
                    return Set(item, SimulationOutcome.NotTriggered, string.Format(L.T("Sim.ImplicitNotMatched"), node.ViaMessage, string.Join(", ", node.ImplicitTriggerColumns)));
                item.MatchedColumns = implicitMatch;
            }

            // Filtering applies to the message the element is registered on (an Assign step reached through an Update has no filter).
            var isUpdate = string.Equals(node.ViaMessage ?? wave.Message, "Update", StringComparison.OrdinalIgnoreCase);

            switch (node.Kind)
            {
                case EventKind.PluginStep:
                case EventKind.Webhook:
                case EventKind.ServiceEndpoint:
                case EventKind.CustomApiMain:
                    if (!isUpdate)
                        return Set(item, SimulationOutcome.Triggered, item.MatchedColumns.Count > 0
                            ? string.Format(L.T("Sim.Matched"), string.Join(", ", item.MatchedColumns))
                            : L.T("Sim.NoFilterForMessage"));
                    return ByColumns(item, node.FilteringAttributes, wave, L.T("Sim.NoFilteredColumn"));

                case EventKind.RealtimeWorkflow:
                case EventKind.BackgroundWorkflow:
                    if (!isUpdate) return Set(item, SimulationOutcome.Triggered, L.T("Sim.WorkflowMessage"));
                    return ByColumns(item, node.TriggerAttributes, wave, L.T("Sim.NotInTriggerList"));

                case EventKind.CloudFlow:
                {
                    if (isUpdate)
                    {
                        ByColumns(item, node.FilteringAttributes, wave, L.T("Sim.FlowNotConcerned"));
                        if (item.Outcome == SimulationOutcome.NotTriggered) return item;
                    }
                    else
                    {
                        Set(item, SimulationOutcome.Triggered, L.T("Sim.FlowMessage"));
                    }
                    if (!string.IsNullOrWhiteSpace(node.FilterExpression))
                    {
                        var evaluation = ODataFilterEvaluator.Evaluate(node.FilterExpression, samples);
                        if (evaluation == true) item.Reason += " · " + string.Format(L.T("Sim.FilterTrue"), node.FilterExpression);
                        else if (evaluation == false) return Set(item, SimulationOutcome.NotTriggered, string.Format(L.T("Sim.FilterFalse"), node.FilterExpression));
                        else Set(item, SimulationOutcome.Conditional, string.Format(L.T("Sim.FilterConditional"), node.FilterExpression));
                    }
                    // Detail of a flow read from its definition holds its trigger conditions, evaluated by Power Automate.
                    if (node.WorkflowId.HasValue && !string.IsNullOrEmpty(node.Detail) && item.Outcome == SimulationOutcome.Triggered)
                        Set(item, SimulationOutcome.Conditional, L.T("Sim.TriggerConditions"));
                    if (node.SubscriptionConfirmed == false)
                        item.Reason += " · " + L.T("Sim.NoSubscription");
                    return item;
                }

                case EventKind.BusinessRule:
                    if (!isUpdate || node.Reads.Count == 0) return Set(item, SimulationOutcome.Triggered, L.T("Sim.BusinessRuleAlways"));
                    return ByColumns(item, node.Reads, wave, L.T("Sim.BusinessRuleOther"), emptyMeansAll: true);

                case EventKind.CalculatedColumn:
                case EventKind.RollupColumn:
                    if (node.Reads.Count == 0) return Set(item, SimulationOutcome.Conditional, node.Detail);
                    ByColumns(item, node.Reads, wave, L.T("Sim.CalculatedOther"));
                    if (item.Outcome == SimulationOutcome.Triggered) item.Reason = node.Detail;
                    return item;

                case EventKind.DuplicateDetectionRule:
                    if (!isUpdate) return Set(item, SimulationOutcome.Conditional, L.T("Sim.DuplicateDetection"));
                    ByColumns(item, node.Reads, wave, L.T("Sim.DuplicateOther"));
                    if (item.Outcome == SimulationOutcome.Triggered) Set(item, SimulationOutcome.Conditional, L.T("Sim.DuplicateDetection"));
                    return item;

                default:
                    return Set(item, SimulationOutcome.Conditional, L.T("Sim.Informational"));
            }
        }

        private static SimulationItem ByColumns(SimulationItem item, List<string> trigger, PendingWave wave, string notTriggeredReason, bool emptyMeansAll = true)
        {
            if (trigger == null || trigger.Count == 0)
                return emptyMeansAll ? Set(item, SimulationOutcome.Triggered, L.T("Sim.AllColumns")) : Set(item, SimulationOutcome.NotTriggered, notTriggeredReason);

            var matched = trigger.Where(c => wave.Columns.Contains(c)).ToList();
            if (matched.Count > 0)
            {
                item.MatchedColumns = matched;
                return Set(item, SimulationOutcome.Triggered, string.Format(L.T("Sim.Matched"), string.Join(", ", matched)));
            }
            if (wave.AllColumns)
                return Set(item, SimulationOutcome.Triggered, L.T("Sim.CallerSendsAll"));
            return Set(item, SimulationOutcome.NotTriggered, notTriggeredReason);
        }

        private static SimulationItem Set(SimulationItem item, SimulationOutcome outcome, string reason)
        {
            item.Outcome = outcome;
            item.Reason = reason;
            return item;
        }

        internal class PendingWave
        {
            public string Entity;
            public string Message;
            public HashSet<string> Columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public bool AllColumns;
            public List<string> CausedBy = new List<string>();
        }
    }
}

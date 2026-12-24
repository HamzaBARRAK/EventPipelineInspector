using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Parsing;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>
    /// "If I modify column X": classifies each element as triggered, conditional or not triggered, then follows what the
    /// triggered elements write (domino effect) wave after wave: same table, other tables, child workflows and relationship cascades.
    /// A column written under a condition that the sample values cannot decide is "conditional", and so is what it triggers.
    /// </summary>
    public class SimulationEngine
    {
        private const string CascadePrefix = "cascade|";

        private readonly Func<string, string, EventGraph> graphProvider;
        private readonly Func<string, IEnumerable<RelationshipCascade>> relationshipProvider;

        /// <param name="graphProvider">Returns the graph of a table and a message (used for cascades on other tables).</param>
        /// <param name="relationshipProvider">Returns the cascading 1:N relationships where the table is the parent.</param>
        public SimulationEngine(Func<string, string, EventGraph> graphProvider, Func<string, IEnumerable<RelationshipCascade>> relationshipProvider = null)
        {
            this.graphProvider = graphProvider ?? throw new ArgumentNullException(nameof(graphProvider));
            this.relationshipProvider = relationshipProvider ?? (_ => Enumerable.Empty<RelationshipCascade>());
        }

        public SimulationResult Simulate(SimulationRequest request) => Simulate(request, null);

        /// <param name="timeUp">Checked before each table of a wave: when it returns true, the simulation stops and
        /// <see cref="SimulationResult.TimeLimitReached"/> is set (sweep limited in duration).</param>
        internal SimulationResult Simulate(SimulationRequest request, Func<bool> timeUp)
        {
            var result = new SimulationResult { Request = request };
            var maxWaves = Math.Max(1, request.MaxWaves);
            var seen = new HashSet<string>();
            var samples = request.SampleValues ?? new Dictionary<string, object>();

            var first = new PendingWave
            {
                Entity = request.Entity,
                Message = request.Message,
                AllColumns = request.CallerSendsAllColumns,
                Certain = true
            };
            first.CertainColumns.UnionWith(request.ChangedColumns.Select(c => c.ToLowerInvariant()));
            AddImplicitColumns(first);
            var current = new List<PendingWave> { first };

            for (var depth = 1; current.Count > 0; depth++)
            {
                if (depth > maxWaves)
                {
                    result.DepthLimitReached = true;
                    result.Notes.Add(string.Format(L.T("Sim.DepthLimit"), maxWaves));
                    foreach (var pending in current) AddLoop(result, pending.CausedBy, !pending.Certain, depth, pending);
                    break;
                }

                var next = new Dictionary<string, PendingWave>(StringComparer.OrdinalIgnoreCase);
                foreach (var pending in current)
                {
                    if (timeUp != null && timeUp())
                    {
                        result.TimeLimitReached = true;
                        break;
                    }
                    if (!seen.Add(pending.Signature))
                    {
                        // Same table, message and columns again: the chain loops.
                        AddLoop(result, pending.CausedBy, !pending.Certain || pending.CertainColumns.Count == 0, depth, pending);
                        result.Notes.Add(string.Format(L.T("Sim.LoopDetected"), pending.Entity, pending.Message,
                            string.Join(", ", pending.CertainColumns.Concat(pending.ConditionalColumns.Keys).Distinct())));
                        continue;
                    }

                    var graph = graphProvider(pending.Entity, pending.Message);
                    if (graph == null) continue;

                    var wave = new SimulationWave
                    {
                        Number = depth,
                        Entity = pending.Entity,
                        Message = pending.Message,
                        Columns = pending.CertainColumns.OrderBy(c => c).ToList(),
                        ConditionalColumns = pending.ConditionalColumns.Keys.Where(c => !pending.CertainColumns.Contains(c)).OrderBy(c => c).ToList(),
                        UnknownWritesBy = pending.UnknownBy.ToList(),
                        IsConditional = !pending.Certain,
                        Cascade = pending.Cascade,
                        CausedBy = pending.CausedBy.ToList()
                    };

                    foreach (var node in graph.Nodes.Where(n => n.Mode != ExecutionMode.Client))
                    {
                        var item = Evaluate(node, pending, samples, request.AssumeUnknownWrites);
                        wave.Items.Add(item);
                        if (item.Outcome == SimulationOutcome.NotTriggered || node.Mode == ExecutionMode.Informational) continue;
                        ProcessWrites(node, item, pending, next, request, result, samples, depth);
                    }

                    if (request.FollowOtherTables) Cascades(pending, next, result);
                    result.Waves.Add(wave);
                }
                if (result.TimeLimitReached) break;
                current = next.Values.ToList();
            }

            var unknown = result.Waves.SelectMany(w => w.Triggered)
                .Where(i => i.WritesSource == WritesSource.Unknown && (i.Kind == EventKind.PluginStep || i.Kind == EventKind.CustomApiMain))
                .Select(i => i.NodeName).Distinct().ToList();
            if (unknown.Count > 0)
                result.Notes.Add(L.T(request.AssumeUnknownWrites ? "Sim.UnknownWritesAssumed" : "Sim.UnknownPluginWrites") + " " + string.Join(", ", unknown.Take(5)));
            var external = result.Waves.SelectMany(w => w.Triggered)
                .Where(i => (i.Kind == EventKind.Webhook || i.Kind == EventKind.ServiceEndpoint) && i.WritesSource == WritesSource.Unknown)
                .Select(i => i.NodeName).Distinct().ToList();
            if (external.Count > 0)
                result.Notes.Add(L.T("Sim.ExternalWrites") + " " + string.Join(", ", external.Take(5)));
            if (result.GuardedLoopNodeKeys.Count > 0)
                result.Notes.Add(L.T("Sim.LoopGuarded"));
            return result;
        }

        /// <summary>What an element writes: same operation (Target), next wave, other tables, unknown columns.</summary>
        private void ProcessWrites(EventNode node, SimulationItem item, PendingWave pending, Dictionary<string, PendingWave> next,
            SimulationRequest request, SimulationResult result, IDictionary<string, object> samples, int depth)
        {
            var itemCertain = item.Outcome == SimulationOutcome.Triggered && pending.Certain;
            var written = new List<string>();
            foreach (var group in node.EffectiveWriteGroups())
            {
                var evaluation = group.Condition?.Evaluate(samples);
                if (evaluation == false) continue; // branch not taken with the sample values
                var certain = itemCertain && (group.Condition == null || evaluation == true);
                var why = group.Condition != null && evaluation != true
                    ? string.Format(L.T("Sim.WrittenIf"), node.Name, group.Condition)
                    : string.Format(L.T("Sim.WrittenBy"), node.Name);
                if (group.Via != null) why += $" (via {group.Via})";
                var entity = string.IsNullOrEmpty(group.Entity) || group.Entity == "*" ? pending.Entity : group.Entity;
                var sameTable = string.Equals(entity, pending.Entity, StringComparison.OrdinalIgnoreCase);
                if (!sameTable && !request.FollowOtherTables) continue;

                if (group.UnknownColumns)
                {
                    // Hypothesis only for elements that certainly run: no chain of hypotheses.
                    if (!request.AssumeUnknownWrites || pending.OnlyUnknown || !itemCertain) continue;
                    var label = group.Via ?? node.Name;
                    if (sameTable && node.WritesInSameOperation) pending.UnknownBy.Add(label);
                    else Enqueue(next, entity, "Update", Array.Empty<string>(), node.Key, certain: false, reason: why, unknownBy: label);
                    continue;
                }

                switch (group.Operation)
                {
                    case "Create":
                    case "Delete":
                        Enqueue(next, entity, group.Operation, Array.Empty<string>(), node.Key, certain, why);
                        break;
                    case "Assign":
                    case "SetState":
                    case "Update":
                    default:
                    {
                        var columns = group.Operation == "Assign" ? new List<string> { "ownerid" }
                            : group.Operation == "SetState" ? new List<string> { "statecode", "statuscode" }
                            : group.Columns;
                        if (columns.Count == 0) break;
                        written.AddRange(columns);
                        if (sameTable && node.WritesInSameOperation)
                        {
                            // Target changed before the operation: later elements of this wave see these columns.
                            var added = certain
                                ? columns.Where(c => pending.CertainColumns.Add(c)).ToList()
                                : columns.Where(c => !pending.CertainColumns.Contains(c) && !pending.ConditionalColumns.ContainsKey(c)).ToList();
                            if (!certain) foreach (var c in added) pending.ConditionalColumns[c] = why;
                            if (added.Count > 0)
                                item.Reason += " · " + string.Format(L.T(certain ? "Sim.TargetChanged" : "Sim.TargetChangedIf"), string.Join(", ", added));
                        }
                        else
                        {
                            Enqueue(next, entity, "Update", columns, node.Key, certain, why);
                            var reactsToUpdate = string.Equals(node.ViaMessage ?? node.Message, "Update", StringComparison.OrdinalIgnoreCase);
                            if (sameTable && reactsToUpdate && columns.Any(c => Triggers(node, c)))
                            {
                                AddLoop(result, new[] { node.Key }, !certain, depth, null, columns.Where(c => Triggers(node, c)));
                                if (node.HasDepthGuard || node.ComparesPreImage) AddGuard(result, node.Key);
                            }
                        }
                        break;
                    }
                }
            }
            item.WrittenColumns = written.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Assign and Delete cascades of the 1:N relationships where the table is the parent.</summary>
        private void Cascades(PendingWave pending, Dictionary<string, PendingWave> next, SimulationResult result)
        {
            var isAssign = string.Equals(pending.Message, "Assign", StringComparison.OrdinalIgnoreCase)
                           || pending.CertainColumns.Contains("ownerid") || pending.ConditionalColumns.ContainsKey("ownerid");
            var isDelete = string.Equals(pending.Message, "Delete", StringComparison.OrdinalIgnoreCase);
            if (!isAssign && !isDelete) return;
            var certain = pending.Certain && (isDelete || string.Equals(pending.Message, "Assign", StringComparison.OrdinalIgnoreCase) || pending.CertainColumns.Contains("ownerid"));

            List<RelationshipCascade> relationships;
            try { relationships = relationshipProvider(pending.Entity)?.ToList() ?? new List<RelationshipCascade>(); }
            catch (Exception) { relationships = new List<RelationshipCascade>(); }

            foreach (var r in relationships)
            {
                string message = null;
                var columns = Array.Empty<string>();
                if (isAssign && r.CascadesAssign) message = "Assign";
                else if (isDelete && r.CascadesDelete) message = "Delete";
                else if (isDelete && r.RemovesLinkOnDelete) { message = "Update"; columns = new[] { r.ReferencingAttribute }; }
                else if (isDelete && r.RestrictsDelete)
                {
                    result.Notes.Add(string.Format(L.T("Sim.CascadeRestrict"), pending.Entity, r.ReferencingEntity, r.SchemaName));
                    continue;
                }
                if (message == null) continue;

                // Only follow cascades that reach automation: a table without any element adds nothing.
                var graph = graphProvider(r.ReferencingEntity, message);
                if (graph == null || !graph.ServerNodes.Any(n => n.State == NodeState.Active)) continue;
                var wave = Enqueue(next, r.ReferencingEntity, message, columns, CascadePrefix + r.SchemaName, certain,
                    string.Format(L.T("Sim.CascadeReason"), r.SchemaName, pending.Entity, r.Assign ?? r.Delete));
                wave.Cascade = r.SchemaName;
            }
        }

        private static PendingWave Enqueue(Dictionary<string, PendingWave> next, string entity, string message, IEnumerable<string> columns,
            string causedBy, bool certain, string reason, string unknownBy = null)
        {
            var key = entity + "|" + message;
            if (!next.TryGetValue(key, out var wave))
                next[key] = wave = new PendingWave { Entity = entity, Message = message };
            foreach (var c in columns.Select(c => c.ToLowerInvariant()))
            {
                if (certain) wave.CertainColumns.Add(c);
                else if (!wave.ConditionalColumns.ContainsKey(c)) wave.ConditionalColumns[c] = reason;
            }
            if (unknownBy != null) wave.UnknownBy.Add(unknownBy);
            wave.Certain |= certain;
            wave.Reasons.Add(reason);
            if (!wave.CausedBy.Contains(causedBy)) wave.CausedBy.Add(causedBy);
            AddImplicitColumns(wave);
            return wave;
        }

        private static void AddImplicitColumns(PendingWave wave)
        {
            var target = wave.Certain ? (ISet<string>)wave.CertainColumns : null;
            void Add(string c)
            {
                if (target != null) target.Add(c);
                else if (!wave.ConditionalColumns.ContainsKey(c)) wave.ConditionalColumns[c] = wave.Message;
            }
            if (string.Equals(wave.Message, "Assign", StringComparison.OrdinalIgnoreCase)) Add("ownerid");
            if (wave.Message.StartsWith("SetState", StringComparison.OrdinalIgnoreCase)) { Add("statecode"); Add("statuscode"); }
        }

        private static void AddLoop(SimulationResult result, IEnumerable<string> keys, bool conditional, int depth, PendingWave pending, IEnumerable<string> columns = null)
        {
            var nodeKeys = keys.Where(k => !k.StartsWith(CascadePrefix, StringComparison.Ordinal)).ToList();
            if (nodeKeys.Count == 0) return;
            var wasEmpty = result.LoopNodeKeys.Count == 0;
            if (wasEmpty)
            {
                result.LoopDetectedAtWave = depth;
                result.LoopColumns = (columns ?? pending.CertainColumns.Concat(pending.ConditionalColumns.Keys)).Distinct().ToList();
            }
            foreach (var k in nodeKeys.Where(k => !result.LoopNodeKeys.Contains(k))) result.LoopNodeKeys.Add(k);
            // The loop is conditional only if every loop found so far is conditional.
            result.LoopIsConditional = (wasEmpty || result.LoopIsConditional) && conditional;
        }

        private static void AddGuard(SimulationResult result, string key)
        {
            if (!result.GuardedLoopNodeKeys.Contains(key)) result.GuardedLoopNodeKeys.Add(key);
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

        internal static SimulationItem Evaluate(EventNode node, PendingWave wave, IDictionary<string, object> samples, bool assumeUnknownWrites = true)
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
                var match = Match(node.ImplicitTriggerColumns, wave);
                if (match.Outcome == SimulationOutcome.NotTriggered && !(wave.AllColumns))
                    return Set(item, SimulationOutcome.NotTriggered, string.Format(L.T("Sim.ImplicitNotMatched"), node.ViaMessage, string.Join(", ", node.ImplicitTriggerColumns)));
                item.MatchedColumns = match.Columns;
                if (match.Outcome == SimulationOutcome.Conditional) item.Outcome = SimulationOutcome.Conditional;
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
                        Set(item, item.Outcome == SimulationOutcome.Conditional ? SimulationOutcome.Conditional : SimulationOutcome.Triggered,
                            item.MatchedColumns.Count > 0 ? string.Format(L.T("Sim.Matched"), string.Join(", ", item.MatchedColumns)) : L.T("Sim.NoFilterForMessage"));
                    else
                        ByColumns(item, node.FilteringAttributes, wave, L.T("Sim.NoFilteredColumn"), assumeUnknownWrites);
                    break;

                case EventKind.RealtimeWorkflow:
                case EventKind.BackgroundWorkflow:
                    if (!isUpdate) Set(item, SimulationOutcome.Triggered, L.T("Sim.WorkflowMessage"));
                    else ByColumns(item, node.TriggerAttributes, wave, L.T("Sim.NotInTriggerList"), assumeUnknownWrites);
                    break;

                case EventKind.CloudFlow:
                {
                    if (isUpdate) ByColumns(item, node.FilteringAttributes, wave, L.T("Sim.FlowNotConcerned"), assumeUnknownWrites);
                    else Set(item, SimulationOutcome.Triggered, L.T("Sim.FlowMessage"));
                    if (item.Outcome == SimulationOutcome.NotTriggered) break;

                    if (!string.IsNullOrWhiteSpace(node.FilterExpression))
                    {
                        var evaluation = ODataFilterEvaluator.Evaluate(node.FilterExpression, samples);
                        if (evaluation == true) item.Reason += " · " + string.Format(L.T("Sim.FilterTrue"), node.FilterExpression);
                        else if (evaluation == false) { Set(item, SimulationOutcome.NotTriggered, string.Format(L.T("Sim.FilterFalse"), node.FilterExpression)); break; }
                        else Set(item, SimulationOutcome.Conditional, string.Format(L.T("Sim.FilterConditional"), node.FilterExpression));
                    }
                    var trigger = node.TriggerCondition ?? (node.TriggerConditions.Count > 0
                        ? ConditionNode.And(node.TriggerConditions.Select(FlowExpressionParser.FromString)) : null);
                    if (trigger != null)
                    {
                        var evaluation = trigger.Evaluate(samples);
                        if (evaluation == true) item.Reason += " · " + string.Format(L.T("Sim.TriggerConditionTrue"), trigger);
                        else if (evaluation == false) { Set(item, SimulationOutcome.NotTriggered, string.Format(L.T("Sim.TriggerConditionFalse"), trigger)); break; }
                        else Set(item, SimulationOutcome.Conditional, string.Format(L.T("Sim.TriggerConditions"), trigger));
                    }
                    if (node.SubscriptionConfirmed == false)
                        item.Reason += " · " + L.T("Sim.NoSubscription");
                    break;
                }

                case EventKind.BusinessRule:
                    if (!isUpdate || node.Reads.Count == 0) Set(item, SimulationOutcome.Triggered, L.T("Sim.BusinessRuleAlways"));
                    else ByColumns(item, node.Reads, wave, L.T("Sim.BusinessRuleOther"), assumeUnknownWrites);
                    break;

                case EventKind.CalculatedColumn:
                case EventKind.RollupColumn:
                    if (node.Reads.Count == 0) return Set(item, SimulationOutcome.Conditional, node.Detail);
                    ByColumns(item, node.Reads, wave, L.T("Sim.CalculatedOther"), assumeUnknownWrites);
                    if (item.Outcome != SimulationOutcome.NotTriggered) item.Reason = node.Detail + " · " + item.Reason;
                    return item;

                case EventKind.DuplicateDetectionRule:
                    if (!isUpdate) return Set(item, SimulationOutcome.Conditional, L.T("Sim.DuplicateDetection"));
                    ByColumns(item, node.Reads, wave, L.T("Sim.DuplicateOther"), assumeUnknownWrites);
                    if (item.Outcome == SimulationOutcome.Triggered) Set(item, SimulationOutcome.Conditional, L.T("Sim.DuplicateDetection"));
                    return item;

                default:
                    return Set(item, SimulationOutcome.Conditional, L.T("Sim.Informational"));
            }

            // A wave that only happens under a condition makes everything it triggers conditional.
            if (item.Outcome == SimulationOutcome.Triggered && !wave.Certain)
            {
                item.Outcome = SimulationOutcome.Conditional;
                item.Reason += " · " + L.T("Sim.WaveConditional");
            }
            return item;
        }

        private static (SimulationOutcome Outcome, List<string> Columns, string Reason) Match(List<string> trigger, PendingWave wave)
        {
            var certain = trigger.Where(c => wave.CertainColumns.Contains(c)).ToList();
            if (certain.Count > 0) return (SimulationOutcome.Triggered, certain, null);
            var conditional = trigger.Where(c => wave.ConditionalColumns.ContainsKey(c)).ToList();
            if (conditional.Count > 0) return (SimulationOutcome.Conditional, conditional, wave.ConditionalColumns[conditional[0]]);
            return (SimulationOutcome.NotTriggered, new List<string>(), null);
        }

        private static SimulationItem ByColumns(SimulationItem item, List<string> trigger, PendingWave wave, string notTriggeredReason, bool assumeUnknownWrites)
        {
            if (trigger == null || trigger.Count == 0)
            {
                // No filtering: runs as soon as the Update happens.
                if (wave.CertainColumns.Count > 0 || wave.AllColumns || !wave.HasColumns)
                    return Set(item, SimulationOutcome.Triggered, L.T("Sim.AllColumns"));
                return Set(item, SimulationOutcome.Conditional, L.T("Sim.AllColumns") + " · " + L.T("Sim.UpdateConditional"));
            }

            var match = Match(trigger, wave);
            item.MatchedColumns = match.Columns;
            if (match.Outcome == SimulationOutcome.Triggered)
                return Set(item, SimulationOutcome.Triggered, string.Format(L.T("Sim.Matched"), string.Join(", ", match.Columns)));
            if (wave.AllColumns)
                return Set(item, SimulationOutcome.Triggered, L.T("Sim.CallerSendsAll"));
            if (match.Outcome == SimulationOutcome.Conditional)
                return Set(item, SimulationOutcome.Conditional, string.Format(L.T("Sim.MatchedConditional"), string.Join(", ", match.Columns), match.Reason));
            if (assumeUnknownWrites && wave.UnknownBy.Count > 0)
                return Set(item, SimulationOutcome.Conditional, string.Format(L.T("Sim.UnknownWritesMayTrigger"), string.Join(", ", wave.UnknownBy)));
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
            public readonly HashSet<string> CertainColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            /// <summary>Column → why it is only conditionally written.</summary>
            public readonly Dictionary<string, string> ConditionalColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            /// <summary>Elements whose unknown writes may reach this wave.</summary>
            public readonly HashSet<string> UnknownBy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public bool AllColumns;

            /// <summary>At least one cause of the wave is certain.</summary>
            public bool Certain;

            public string Cascade;
            public readonly List<string> CausedBy = new List<string>();
            public readonly List<string> Reasons = new List<string>();

            public bool HasColumns => CertainColumns.Count > 0 || ConditionalColumns.Count > 0 || UnknownBy.Count > 0;

            /// <summary>Wave started only by unknown writes: its own unknown writes are not followed (no chain of hypotheses).</summary>
            public bool OnlyUnknown => UnknownBy.Count > 0 && CertainColumns.Count == 0 && ConditionalColumns.Count == 0;

            public string Signature
                => $"{Entity}|{Message}|{string.Join(",", CertainColumns.OrderBy(c => c))}|{string.Join(",", ConditionalColumns.Keys.OrderBy(c => c))}|{string.Join(",", UnknownBy.OrderBy(c => c))}";
        }
    }
}

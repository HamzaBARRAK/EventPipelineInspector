using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>Limits of an <see cref="AllColumnsSweep"/>.</summary>
    public class SweepOptions
    {
        /// <summary>Filters of the graphs (the default ones of the tool when null).</summary>
        public PipelineQuery Filters { get; set; }

        /// <summary>Messages simulated; empty = every message of every table.</summary>
        public List<string> Messages { get; set; } = new List<string>();

        /// <summary>Maximum number of waves of each simulation.</summary>
        public int MaxWaves { get; set; } = 8;

        /// <summary>Maximum duration of each simulation; null = no limit. A simulation stopped by it is <see cref="SweepEntry.TimeLimitReached"/>.</summary>
        public TimeSpan? MaxDurationPerSimulation { get; set; } = TimeSpan.FromSeconds(5);

        /// <summary>Maximum duration of the whole sweep; null = no limit. The tables and messages not reached are counted in <see cref="SweepResult.Skipped"/>.</summary>
        public TimeSpan? MaxDuration { get; set; }

        /// <summary>As <see cref="SimulationRequest.AssumeUnknownWrites"/>.</summary>
        public bool AssumeUnknownWrites { get; set; } = true;

        /// <summary>As <see cref="SimulationRequest.FollowOtherTables"/>.</summary>
        public bool FollowOtherTables { get; set; } = true;

        /// <summary>Keep the full <see cref="SimulationResult"/> of each entry (memory: off by default).</summary>
        public bool KeepResults { get; set; }
    }

    /// <summary>Result of the simulation of one table and one message.</summary>
    public class SweepEntry
    {
        public string Entity { get; set; }
        public string Message { get; set; }

        /// <summary>Number of waves simulated.</summary>
        public int Waves { get; set; }

        /// <summary>Server elements triggered or conditional, over every wave (<see cref="SimulationResult.TriggeredCount"/>).</summary>
        public int Triggered { get; set; }

        /// <summary>As <see cref="SimulationResult.DepthLimitReached"/>.</summary>
        public bool DepthLimitReached { get; set; }

        /// <summary>The simulation was stopped by <see cref="SweepOptions.MaxDurationPerSimulation"/>: its result is partial.</summary>
        public bool TimeLimitReached { get; set; }

        /// <summary>As <see cref="SimulationResult.LoopNodeKeys"/>.</summary>
        public List<string> LoopNodeKeys { get; set; } = new List<string>();

        /// <summary>A01 alerts of the simulation (<see cref="RuleEngine.EvaluateSimulation"/>).</summary>
        public List<Alert> Alerts { get; set; } = new List<Alert>();

        /// <summary>Full result, only with <see cref="SweepOptions.KeepResults"/>.</summary>
        public SimulationResult Result { get; set; }
    }

    public class SweepResult
    {
        /// <summary>One entry per table and message simulated, in the order of the navigation tree.</summary>
        public List<SweepEntry> Entries { get; set; } = new List<SweepEntry>();

        /// <summary>Tables and messages not simulated because <see cref="SweepOptions.MaxDuration"/> was reached.</summary>
        public int Skipped { get; set; }

        /// <summary>True when every table and message was simulated.</summary>
        public bool Completed => Skipped == 0;

        public TimeSpan Elapsed { get; set; }
    }

    /// <summary>
    /// "The caller sends every column": simulates each table and message of the snapshot as an update or a request that
    /// contains all the columns, so every filtered step fires, then follows the domino effect wave after wave. Gives the
    /// loops (A01) of the whole environment, limited in waves and in duration. In memory: no network call.
    /// </summary>
    public static class AllColumnsSweep
    {
        public static SweepResult Run(EnvironmentSnapshot snapshot, RuleEngine rules, RuleSettings settings, SweepOptions options, CancellationToken cancel = default)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            rules = rules ?? new RuleEngine();
            options = options ?? new SweepOptions();
            var filters = options.Filters ?? new PipelineQuery();
            var watch = Stopwatch.StartNew();
            var builder = new EventGraphBuilder();

            // The simulations ask for the same graphs again and again (cascades, other tables): each one is built once.
            var graphs = new Dictionary<string, EventGraph>(StringComparer.OrdinalIgnoreCase);
            EventGraph Graph(string entity, string message)
            {
                var key = entity + "|" + message;
                if (!graphs.TryGetValue(key, out var graph)) graphs[key] = graph = builder.BuildGraph(snapshot, entity, message, filters);
                return graph;
            }
            var engine = new SimulationEngine(Graph, e => snapshot.RelationshipsOf(e, allowNetwork: false));

            var messages = new HashSet<string>(options.Messages ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var pairs = snapshot.TablesWithMessages(n => EventGraphBuilder.IsVisible(n, filters))
                .Where(t => t.Entity != "*" && t.Entity != "none" && !string.IsNullOrEmpty(t.Entity))
                .SelectMany(t => t.Messages.Where(m => messages.Count == 0 || messages.Contains(m)).Select(m => (t.Entity, Message: m)))
                .ToList();

            var result = new SweepResult();
            for (var i = 0; i < pairs.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                if (options.MaxDuration.HasValue && watch.Elapsed >= options.MaxDuration.Value)
                {
                    result.Skipped = pairs.Count - i;
                    break;
                }
                var (entity, message) = pairs[i];
                var graph = Graph(entity, message);
                if (!graph.ServerNodes.Any()) continue;

                var started = watch.Elapsed;
                Func<bool> timeUp = null;
                if (options.MaxDurationPerSimulation.HasValue || options.MaxDuration.HasValue)
                    timeUp = () => cancel.IsCancellationRequested
                                   || (options.MaxDurationPerSimulation.HasValue && watch.Elapsed - started >= options.MaxDurationPerSimulation.Value)
                                   || (options.MaxDuration.HasValue && watch.Elapsed >= options.MaxDuration.Value);
                var simulation = engine.Simulate(new SimulationRequest
                {
                    Entity = entity,
                    Message = message,
                    CallerSendsAllColumns = true,
                    MaxWaves = options.MaxWaves,
                    AssumeUnknownWrites = options.AssumeUnknownWrites,
                    FollowOtherTables = options.FollowOtherTables
                }, timeUp);
                cancel.ThrowIfCancellationRequested();

                result.Entries.Add(new SweepEntry
                {
                    Entity = entity,
                    Message = message,
                    Waves = simulation.Waves.Count,
                    Triggered = simulation.TriggeredCount,
                    DepthLimitReached = simulation.DepthLimitReached,
                    TimeLimitReached = simulation.TimeLimitReached,
                    LoopNodeKeys = simulation.LoopNodeKeys.ToList(),
                    Alerts = rules.EvaluateSimulation(simulation, graph, settings),
                    Result = options.KeepResults ? simulation : null
                });
            }
            result.Elapsed = watch.Elapsed;
            return result;
        }
    }
}

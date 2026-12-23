using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace EventPipelineInspector.Core.Model
{
    public class SimulationRequest
    {
        public string Entity { get; set; }
        public string Message { get; set; }
        public List<string> ChangedColumns { get; set; } = new List<string>();

        /// <summary>The caller sends the full record: every filtered step fires (the column is in the Target even if its value does not change).</summary>
        public bool CallerSendsAllColumns { get; set; }

        /// <summary>Sample values used to evaluate flow filter expressions and business rule conditions.</summary>
        public Dictionary<string, object> SampleValues { get; set; } = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Follow writes made on other tables and the cascades of relationships.</summary>
        public bool FollowOtherTables { get; set; } = true;

        /// <summary>
        /// Pessimistic hypothesis: an element whose writes are unknown (plugin without annotation, external system, custom activity)
        /// may write any column of its table; filtered elements become "conditional" instead of being ignored.
        /// </summary>
        public bool AssumeUnknownWrites { get; set; } = true;

        public int MaxWaves { get; set; } = 8;
    }

    public enum SimulationOutcome
    {
        Triggered,
        Conditional,
        NotTriggered
    }

    public class SimulationItem
    {
        public string NodeKey { get; set; }
        public string NodeName { get; set; }
        public EventKind Kind { get; set; }
        public ExecutionMode Mode { get; set; }
        public int Stage { get; set; }
        public int Rank { get; set; }
        public string Entity { get; set; }
        public string Message { get; set; }
        public SimulationOutcome Outcome { get; set; }
        public string Reason { get; set; }

        /// <summary>Columns of the trigger that matched the changed columns.</summary>
        public List<string> MatchedColumns { get; set; } = new List<string>();

        /// <summary>Columns this element writes on the same table (feeds the next wave).</summary>
        public List<string> WrittenColumns { get; set; } = new List<string>();

        public WritesSource WritesSource { get; set; }
        public double? AverageDurationMs { get; set; }
    }

    public class SimulationWave
    {
        public int Number { get; set; }
        public string Entity { get; set; }
        public string Message { get; set; }

        /// <summary>Columns that start this wave.</summary>
        public List<string> Columns { get; set; } = new List<string>();

        /// <summary>Columns written only under a condition (branch not evaluable with the sample values).</summary>
        public List<string> ConditionalColumns { get; set; } = new List<string>();

        /// <summary>The wave may write any column: started by an element whose writes are unknown.</summary>
        public List<string> UnknownWritesBy { get; set; } = new List<string>();

        /// <summary>The wave itself only happens under a condition.</summary>
        public bool IsConditional { get; set; }

        /// <summary>Relationship cascade that started the wave (schema name), if any.</summary>
        public string Cascade { get; set; }

        /// <summary>Key of the element whose writes started this wave (null for wave 1).</summary>
        public List<string> CausedBy { get; set; } = new List<string>();

        public List<SimulationItem> Items { get; set; } = new List<SimulationItem>();

        [JsonIgnore]
        public IEnumerable<SimulationItem> Triggered => Items.Where(i => i.Outcome != SimulationOutcome.NotTriggered);
    }

    public class SimulationResult
    {
        public SimulationRequest Request { get; set; }
        public List<SimulationWave> Waves { get; set; } = new List<SimulationWave>();

        /// <summary>True when the chain reached <see cref="SimulationRequest.MaxWaves"/> (A01).</summary>
        public bool DepthLimitReached { get; set; }

        /// <summary>Elements that re-trigger themselves through their own writes.</summary>
        public List<string> LoopNodeKeys { get; set; } = new List<string>();

        /// <summary>Elements of the loop protected by a context.Depth test or a PreImage comparison.</summary>
        public List<string> GuardedLoopNodeKeys { get; set; } = new List<string>();

        /// <summary>Loops found only through conditional writes.</summary>
        public bool LoopIsConditional { get; set; }

        /// <summary>Wave where the first loop was found (repeated table, message and columns, or depth limit). Not part of the document format.</summary>
        [JsonIgnore]
        public int? LoopDetectedAtWave { get; set; }

        /// <summary>Columns of the wave that loops (certain then conditional). Not part of the document format.</summary>
        [JsonIgnore]
        public List<string> LoopColumns { get; set; } = new List<string>();

        public List<string> Notes { get; set; } = new List<string>();

        /// <summary>The simulation was stopped by the time limit of a sweep (<see cref="Engine.SweepEntry.TimeLimitReached"/>).</summary>
        [JsonIgnore]
        internal bool TimeLimitReached { get; set; }

        [JsonIgnore]
        public IEnumerable<SimulationItem> AllTriggered
            => Waves.SelectMany(w => w.Triggered).Where(i => i.Mode == ExecutionMode.Sync || i.Mode == ExecutionMode.Async);

        [JsonIgnore]
        public int TriggeredCount => AllTriggered.Count();

        [JsonIgnore]
        public int SyncTriggeredCount => AllTriggered.Count(i => i.Mode == ExecutionMode.Sync);

        /// <summary>Estimated cumulated synchronous time from plugintypestatistic.</summary>
        [JsonIgnore]
        public double EstimatedSyncDurationMs
            => AllTriggered.Where(i => i.Mode == ExecutionMode.Sync && i.AverageDurationMs.HasValue).Sum(i => i.AverageDurationMs.Value);

        [JsonIgnore]
        public int UnknownDurationCount
            => AllTriggered.Count(i => i.Mode == ExecutionMode.Sync && i.Kind == EventKind.PluginStep && !i.AverageDurationMs.HasValue);

        public SimulationOutcome? OutcomeOf(string nodeKey)
            => Waves.Count == 0 ? (SimulationOutcome?)null
               : Waves[0].Items.FirstOrDefault(i => i.NodeKey == nodeKey)?.Outcome;
    }
}

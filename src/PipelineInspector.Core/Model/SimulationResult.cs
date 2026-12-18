using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace PipelineInspector.Core.Model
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

        /// <summary>Follow writes made on other tables (cascade).</summary>
        public bool FollowOtherTables { get; set; } = true;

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

        public List<string> Notes { get; set; } = new List<string>();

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

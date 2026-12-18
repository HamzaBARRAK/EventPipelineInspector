using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace EventPipelineInspector.Core.Model
{
    /// <summary>Filters of the main screen.</summary>
    public class PipelineQuery
    {
        /// <summary>Logical name of the table; null = every table (environment load).</summary>
        public string Entity { get; set; }

        /// <summary>Message name; null = every message.</summary>
        public string Message { get; set; }

        /// <summary>Optional solution: elements are flagged, never hidden (an element runs whatever its solution).</summary>
        public Guid? SolutionId { get; set; }

        /// <summary>When true, only elements of <see cref="SolutionId"/> are displayed.</summary>
        public bool RestrictToSolution { get; set; }

        public bool IncludeDisabled { get; set; }
        public bool IncludeMicrosoft { get; set; }

        /// <summary>Include calculated/rollup columns, SLA, duplicate detection and routing rules.</summary>
        public bool IncludeInformational { get; set; } = true;

        /// <summary>Include form JavaScript handlers (separate tab).</summary>
        public bool IncludeClientScripts { get; set; } = true;
    }

    /// <summary>Ordered pipeline of a table and a message: the input of the rules, simulation and exports.</summary>
    public class EventGraph
    {
        public string EnvironmentName { get; set; }
        public string EnvironmentUrl { get; set; }
        public Guid OrganizationId { get; set; }
        public string Entity { get; set; }
        public string EntityDisplayName { get; set; }
        public string Message { get; set; }
        public DateTime GeneratedOn { get; set; } = DateTime.Now;
        public string ToolVersion { get; set; }

        /// <summary>Nodes ordered by <see cref="Engine.PipelineOrderer"/>.</summary>
        public List<EventNode> Nodes { get; set; } = new List<EventNode>();

        /// <summary>Columns of the table (for the simulation).</summary>
        public List<ColumnInfo> Columns { get; set; } = new List<ColumnInfo>();

        public List<string> Warnings { get; set; } = new List<string>();

        [JsonIgnore]
        public IEnumerable<EventNode> ServerNodes
            => Nodes.Where(n => n.Mode == ExecutionMode.Sync || n.Mode == ExecutionMode.Async);

        [JsonIgnore]
        public IEnumerable<EventNode> SyncNodes => Nodes.Where(n => n.Mode == ExecutionMode.Sync);

        [JsonIgnore]
        public IEnumerable<EventNode> AsyncNodes => Nodes.Where(n => n.Mode == ExecutionMode.Async);

        public IEnumerable<EventNode> InLane(Lane lane) => Nodes.Where(n => n.Lane == lane);

        public EventNode Find(string key) => Nodes.FirstOrDefault(n => n.Key == key);

        /// <summary>Same graph with a subset of its nodes (exports follow the display filters).</summary>
        public EventGraph WithNodes(IEnumerable<EventNode> nodes)
        {
            var copy = (EventGraph)MemberwiseClone();
            copy.Nodes = nodes.ToList();
            return copy;
        }

        public ColumnInfo Column(string logicalName)
            => Columns.FirstOrDefault(c => string.Equals(c.LogicalName, logicalName, StringComparison.OrdinalIgnoreCase));
    }

    public class ColumnInfo
    {
        public string LogicalName { get; set; }
        public string DisplayName { get; set; }
        public string AttributeType { get; set; }

        /// <summary>0 simple, 1 calculated, 2 rollup, 3 formula.</summary>
        public int SourceType { get; set; }

        public bool IsValidForUpdate { get; set; }
        public bool IsValidForCreate { get; set; }
        public bool IsCustom { get; set; }
        public string FormulaDefinition { get; set; }

        public override string ToString()
            => string.IsNullOrEmpty(DisplayName) ? LogicalName : $"{DisplayName} ({LogicalName})";
    }

    public class EntityInfo
    {
        public string LogicalName { get; set; }
        public string DisplayName { get; set; }
        public int ObjectTypeCode { get; set; }
        public bool IsCustom { get; set; }
        public string EntitySetName { get; set; }

        public override string ToString()
            => string.IsNullOrEmpty(DisplayName) ? LogicalName : $"{DisplayName} ({LogicalName})";
    }

    public class SolutionInfo
    {
        public Guid Id { get; set; }
        public string UniqueName { get; set; }
        public string FriendlyName { get; set; }
        public bool IsManaged { get; set; }
        public string Version { get; set; }

        public override string ToString() => $"{FriendlyName} ({UniqueName})";
    }
}

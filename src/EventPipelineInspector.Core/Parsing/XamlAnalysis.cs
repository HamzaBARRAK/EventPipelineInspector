using System;
using System.Collections.Generic;
using System.Linq;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Parsing
{
    /// <summary>Columns read and written by a classic workflow, a business rule or a calculated column definition.</summary>
    internal class XamlAnalysis
    {
        /// <summary>Columns read on the primary table (conditions, GetEntityProperty).</summary>
        public HashSet<string> Reads { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Every write with the condition of its branch (null = always).</summary>
        public List<WriteGroup> WriteGroups { get; } = new List<WriteGroup>();

        /// <summary>Columns written per table by "Update record" steps (whatever the branch).</summary>
        public Dictionary<string, HashSet<string>> Updates { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Tables where a record is created, with the columns set.</summary>
        public Dictionary<string, HashSet<string>> Creates { get; } = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Child workflows started, with the condition of their branch.</summary>
        public List<(Guid Id, string Entity, ConditionNode Condition)> ChildWorkflowCalls { get; } = new List<(Guid, string, ConditionNode)>();

        public HashSet<Guid> ChildWorkflows => new HashSet<Guid>(ChildWorkflowCalls.Select(c => c.Id));

        /// <summary>Custom workflow activities used (type names), with the condition of their branch.</summary>
        public List<(string TypeName, ConditionNode Condition)> CustomActivityCalls { get; } = new List<(string, ConditionNode)>();

        public HashSet<string> CustomActivities => new HashSet<string>(CustomActivityCalls.Select(c => c.TypeName), StringComparer.OrdinalIgnoreCase);

        /// <summary>Business rules: SetAttributeValue / SetDefaultValue targets (written on the primary table).</summary>
        public HashSet<string> BusinessRuleSets { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool ParseFailed { get; set; }
    }
}

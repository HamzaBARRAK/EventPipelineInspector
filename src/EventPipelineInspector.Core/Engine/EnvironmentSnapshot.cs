using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Readers;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>
    /// Everything read from one environment, kept in memory for the connection: the timeline of any table and message,
    /// the simulation and the exports are computed from it without any new network call.
    /// </summary>
    public class EnvironmentSnapshot
    {
        /// <summary>Messages that, when no table filter is registered, apply to every table.</summary>
        public static readonly HashSet<string> TableMessages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Create", "Update", "Delete", "Retrieve", "RetrieveMultiple", "Assign", "SetState", "SetStateDynamicEntity",
            "Associate", "Disassociate", "GrantAccess", "ModifyAccess", "RevokeAccess", "Merge", "Upsert", "CreateMultiple", "UpdateMultiple"
        };

        public string EnvironmentName { get; set; }
        public string EnvironmentUrl { get; set; }
        public Guid OrganizationId { get; set; }

        /// <summary>Power Platform environment id (maker portal links).</summary>
        public string EnvironmentId { get; set; }

        public string OrganizationVersion { get; set; }
        public DateTime LoadedOn { get; set; } = DateTime.Now;
        public string ToolVersion { get; set; }

        /// <summary>True when the current user has the System Administrator role (required).</summary>
        public bool IsSystemAdministrator { get; set; }

        public List<EventNode> Nodes { get; set; } = new List<EventNode>();
        public List<EntityInfo> Entities { get; set; } = new List<EntityInfo>();
        public List<SolutionInfo> Solutions { get; set; } = new List<SolutionInfo>();
        public List<string> Warnings { get; set; } = new List<string>();

        /// <summary>Columns of the tables already opened (kept in the JSON snapshot for offline use).</summary>
        public Dictionary<string, List<ColumnInfo>> Columns { get; set; } = new Dictionary<string, List<ColumnInfo>>(StringComparer.OrdinalIgnoreCase);

        [JsonIgnore]
        public EntityMetadataCache Metadata { get; set; }

        [JsonIgnore]
        public List<QueryLogEntry> Log { get; set; } = new List<QueryLogEntry>();

        public List<ColumnInfo> ColumnsOf(string entity)
        {
            if (string.IsNullOrEmpty(entity)) return new List<ColumnInfo>();
            lock (Columns)
                if (Columns.TryGetValue(entity, out var cached)) return cached;
            if (Metadata == null) return new List<ColumnInfo>();
            var cols = Metadata.Columns(entity);
            var rels = Metadata.Relationships(entity);
            lock (Columns)
            {
                Columns[entity] = cols;
                Relationships[entity] = rels;
            }
            return cols;
        }

        /// <summary>Cascading 1:N relationships of the tables already opened (Assign / Delete cascades for the simulation).</summary>
        public Dictionary<string, List<RelationshipCascade>> Relationships { get; set; } = new Dictionary<string, List<RelationshipCascade>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Relationships where the table is the parent; loads them (network) when connected and not cached yet.</summary>
        public List<RelationshipCascade> RelationshipsOf(string entity, bool allowNetwork)
        {
            if (string.IsNullOrEmpty(entity)) return new List<RelationshipCascade>();
            lock (Columns)
                if (Relationships.TryGetValue(entity, out var cached)) return cached;
            if (!allowNetwork || Metadata == null) return new List<RelationshipCascade>();
            ColumnsOf(entity);
            lock (Columns) return Relationships.TryGetValue(entity, out var loaded) ? loaded : new List<RelationshipCascade>();
        }

        /// <summary>Columns already loaded (no network call): used when building graphs on the UI thread.</summary>
        public List<ColumnInfo> CachedColumnsOf(string entity)
        {
            if (string.IsNullOrEmpty(entity)) return new List<ColumnInfo>();
            lock (Columns) return Columns.TryGetValue(entity, out var cached) ? cached : new List<ColumnInfo>();
        }

        public bool HasColumns(string entity)
        {
            lock (Columns) return Columns.ContainsKey(entity ?? "");
        }

        public EntityInfo Entity(string logicalName)
            => Entities.FirstOrDefault(e => string.Equals(e.LogicalName, logicalName, StringComparison.OrdinalIgnoreCase));

        /// <summary>Nodes applying to a table, including steps registered without a table on generic messages.</summary>
        public IEnumerable<EventNode> NodesOf(string entity)
        {
            var index = Index();
            var own = index.TryGetValue(entity ?? "", out var list) ? list : new List<EventNode>();
            if (entity == "*") return own;
            return index.TryGetValue("*", out var generic)
                ? own.Concat(generic.Where(n => TableMessages.Contains(n.Message ?? "")))
                : own;
        }

        [JsonIgnore] private Dictionary<string, List<EventNode>> nodesByEntity;
        [JsonIgnore] private List<EventNode> indexedList;
        [JsonIgnore] private int indexedCount = -1;

        /// <summary>Nodes grouped by table, rebuilt when the node list changes (the tree builds thousands of graphs).</summary>
        private Dictionary<string, List<EventNode>> Index()
        {
            var current = nodesByEntity;
            if (current != null && ReferenceEquals(indexedList, Nodes) && indexedCount == Nodes.Count) return current;
            lock (TableMessages)
            {
                if (nodesByEntity == null || !ReferenceEquals(indexedList, Nodes) || indexedCount != Nodes.Count)
                {
                    nodesByEntity = Nodes.GroupBy(n => n.Entity ?? "", StringComparer.OrdinalIgnoreCase)
                                         .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
                    indexedList = Nodes;
                    indexedCount = Nodes.Count;
                }
                return nodesByEntity;
            }
        }

        /// <summary>Tables having at least one element, with their messages (navigation tree).</summary>
        public IEnumerable<(string Entity, IEnumerable<string> Messages)> TablesWithMessages(Func<EventNode, bool> visible)
            => Nodes.Where(visible)
                    .Where(n => n.Mode == ExecutionMode.Sync || n.Mode == ExecutionMode.Async || n.Kind == EventKind.BusinessRule)
                    .GroupBy(n => n.Entity, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g.Key == "*" ? "~" : g.Key)
                    .Select(g => (g.Key, (IEnumerable<string>)g.Select(n => n.Message).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(MessageOrder).ToList()));

        public IEnumerable<string> MessagesOf(string entity)
            => NodesOf(entity).Select(n => n.Message).Where(m => !string.IsNullOrEmpty(m))
                              .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(MessageOrder);

        /// <summary>Messages first in the usual order: Create, Update, Delete...</summary>
        public static string MessageOrder(string message)
        {
            var known = new[] { "Create", "Update", "Delete", "Assign", "SetState", "Associate", "Disassociate", "Retrieve", "RetrieveMultiple" };
            var i = Array.FindIndex(known, k => string.Equals(k, message, StringComparison.OrdinalIgnoreCase));
            return i >= 0 ? i.ToString("00") : "99" + message;
        }
    }
}

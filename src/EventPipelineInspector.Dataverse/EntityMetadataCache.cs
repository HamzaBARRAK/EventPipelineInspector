using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Sources;

namespace EventPipelineInspector.Dataverse
{
    /// <summary>Table list and per-table columns (RetrieveEntityRequest), cached for the connection.</summary>
    public class EntityMetadataCache : IMetadataSource
    {
        private readonly ReadContext context;
        private readonly ConcurrentDictionary<string, List<ColumnInfo>> columns = new ConcurrentDictionary<string, List<ColumnInfo>>(StringComparer.OrdinalIgnoreCase);

        public EntityMetadataCache(ReadContext context)
        {
            this.context = context;
        }

        public List<EntityInfo> Entities { get; private set; } = new List<EntityInfo>();

        public void LoadEntities(CancellationToken ct)
        {
            var response = (RetrieveAllEntitiesResponse)context.Execute("Metadata", new RetrieveAllEntitiesRequest
            {
                EntityFilters = EntityFilters.Entity,
                RetrieveAsIfPublished = false
            }, ct);

            Entities = response.EntityMetadata
                .Select(e => new EntityInfo
                {
                    LogicalName = e.LogicalName,
                    DisplayName = e.DisplayName?.UserLocalizedLabel?.Label,
                    ObjectTypeCode = e.ObjectTypeCode ?? 0,
                    IsCustom = e.IsCustomEntity ?? false,
                    EntitySetName = e.EntitySetName
                })
                .OrderBy(e => e.LogicalName)
                .ToList();

            var sets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Entities)
            {
                if (!string.IsNullOrEmpty(e.EntitySetName)) sets[e.EntitySetName] = e.LogicalName;
                sets[e.LogicalName] = e.LogicalName;
            }
            context.Items["entitysets"] = sets;
            context.Items["otc"] = Entities.Where(e => e.ObjectTypeCode != 0).GroupBy(e => e.ObjectTypeCode).ToDictionary(g => g.Key, g => g.First().LogicalName);
        }

        public bool IsEntity(string logicalName) => Entities.Any(e => string.Equals(e.LogicalName, logicalName, StringComparison.OrdinalIgnoreCase));

        public EntityInfo Entity(string logicalName) => Entities.FirstOrDefault(e => string.Equals(e.LogicalName, logicalName, StringComparison.OrdinalIgnoreCase));

        public List<ColumnInfo> Columns(string entity, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(entity) || entity == "*" || entity == "none") return new List<ColumnInfo>();
            return columns.GetOrAdd(entity, e =>
            {
                try
                {
                    var response = (RetrieveEntityResponse)context.Execute("Metadata", new RetrieveEntityRequest
                    {
                        LogicalName = e,
                        EntityFilters = EntityFilters.Attributes | EntityFilters.Relationships,
                        RetrieveAsIfPublished = false
                    }, ct);
                    relationships[e] = (response.EntityMetadata.OneToManyRelationships ?? new OneToManyRelationshipMetadata[0])
                        .Where(r => r.CascadeConfiguration != null && !string.Equals(r.ReferencingEntity, e, StringComparison.OrdinalIgnoreCase))
                        .Select(r => new RelationshipCascade
                        {
                            SchemaName = r.SchemaName,
                            ReferencedEntity = r.ReferencedEntity,
                            ReferencingEntity = r.ReferencingEntity,
                            ReferencingAttribute = r.ReferencingAttribute,
                            Assign = r.CascadeConfiguration.Assign?.ToString(),
                            Delete = r.CascadeConfiguration.Delete?.ToString()
                        })
                        .Where(r => r.CascadesAssign || r.CascadesDelete || r.RemovesLinkOnDelete || r.RestrictsDelete)
                        .ToList();
                    return response.EntityMetadata.Attributes
                        .Where(a => a.AttributeOf == null)
                        .Select(a => new ColumnInfo
                        {
                            LogicalName = a.LogicalName,
                            DisplayName = a.DisplayName?.UserLocalizedLabel?.Label,
                            AttributeType = a.AttributeTypeName?.Value ?? a.AttributeType?.ToString(),
                            SourceType = a.SourceType ?? 0,
                            IsValidForUpdate = a.IsValidForUpdate ?? false,
                            IsValidForCreate = a.IsValidForCreate ?? false,
                            IsCustom = a.IsCustomAttribute ?? false,
                            FormulaDefinition = FormulaOf(a)
                        })
                        .OrderBy(c => c.LogicalName)
                        .ToList();
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    context.Warnings.Add($"Metadata {e}: {ex.Message}");
                    return new List<ColumnInfo>();
                }
            });
        }

        private readonly ConcurrentDictionary<string, List<RelationshipCascade>> relationships = new ConcurrentDictionary<string, List<RelationshipCascade>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>1:N relationships where the table is the parent, with a cascade (loaded with the columns).</summary>
        public List<RelationshipCascade> Relationships(string entity, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(entity) || entity == "*" || entity == "none") return new List<RelationshipCascade>();
            if (!relationships.ContainsKey(entity)) Columns(entity, ct);
            return relationships.TryGetValue(entity, out var list) ? list : new List<RelationshipCascade>();
        }

        /// <summary>Lets an offline snapshot pre-fill the cache.</summary>
        public void SetColumns(string entity, List<ColumnInfo> list) => columns[entity] = list;

        public IReadOnlyDictionary<string, List<ColumnInfo>> CachedColumns => columns;

        private static string FormulaOf(AttributeMetadata a)
        {
            var prop = a.GetType().GetProperty("FormulaDefinition");
            return prop?.GetValue(a) as string;
        }

    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace EventPipelineInspector.Tests.Dataverse
{
    /// <summary>
    /// In-memory, read-only organization service: answers queries from fixed rows (equality and In conditions of the main
    /// criteria are applied, link criteria are ignored) and the metadata requests from fixed metadata. Any write throws.
    /// </summary>
    internal class FakeOrganizationService : IOrganizationService
    {
        private readonly Dictionary<string, List<Entity>> tables = new Dictionary<string, List<Entity>>(StringComparer.OrdinalIgnoreCase);

        public Guid UserId { get; set; } = new Guid("10000000-0000-0000-0000-000000000001");
        public Guid OrganizationId { get; set; } = new Guid("20000000-0000-0000-0000-000000000001");
        public string Version { get; set; } = "9.2.25013.180";
        public List<EntityMetadata> Metadata { get; } = new List<EntityMetadata>();

        /// <summary>Requests received, in order (queries are described by their table).</summary>
        public List<string> Requests { get; } = new List<string>();

        public void Add(Entity row)
        {
            if (!tables.TryGetValue(row.LogicalName, out var list)) tables[row.LogicalName] = list = new List<Entity>();
            list.Add(row);
        }

        public EntityCollection RetrieveMultiple(QueryBase query)
        {
            var q = (QueryExpression)query;
            lock (Requests) Requests.Add("RetrieveMultiple " + q.EntityName);
            var rows = tables.TryGetValue(q.EntityName, out var list) ? list.Where(r => Matches(r, q.Criteria)).ToList() : new List<Entity>();
            if (q.TopCount.HasValue) rows = rows.Take(q.TopCount.Value).ToList();
            return new EntityCollection(rows) { EntityName = q.EntityName, MoreRecords = false };
        }

        private static bool Matches(Entity row, FilterExpression filter)
        {
            foreach (var c in filter.Conditions)
            {
                if (!row.Attributes.TryGetValue(c.AttributeName, out var value)) continue;
                var text = Key(value);
                switch (c.Operator)
                {
                    case ConditionOperator.Equal:
                        if (!string.Equals(text, Key(c.Values[0]), StringComparison.OrdinalIgnoreCase)) return false;
                        break;
                    case ConditionOperator.In:
                        if (!c.Values.Any(v => string.Equals(text, Key(v), StringComparison.OrdinalIgnoreCase))) return false;
                        break;
                }
            }
            return true;
        }

        private static string Key(object value)
        {
            if (value is AliasedValue a) value = a.Value;
            switch (value)
            {
                case OptionSetValue o: return o.Value.ToString();
                case EntityReference r: return r.Id.ToString();
                case bool b: return b ? "True" : "False";
                default: return value?.ToString();
            }
        }

        public OrganizationResponse Execute(OrganizationRequest request)
        {
            lock (Requests) Requests.Add("Execute " + request.RequestName + (request is RetrieveEntityRequest re ? " " + re.LogicalName : ""));
            switch (request)
            {
                case RetrieveAllEntitiesRequest _:
                    var all = new RetrieveAllEntitiesResponse();
                    all.Results["EntityMetadata"] = Metadata.ToArray();
                    return all;
                case RetrieveEntityRequest r:
                    var metadata = Metadata.FirstOrDefault(m => string.Equals(m.LogicalName, r.LogicalName, StringComparison.OrdinalIgnoreCase))
                                   ?? throw new InvalidOperationException($"Could not find an entity with name {r.LogicalName}");
                    var one = new RetrieveEntityResponse();
                    one.Results["EntityMetadata"] = metadata;
                    return one;
                case RetrieveRequest r:
                    var row = tables.TryGetValue(r.Target.LogicalName, out var list) ? list.FirstOrDefault(e => e.Id == r.Target.Id) : null;
                    var retrieved = new RetrieveResponse();
                    retrieved.Results["Entity"] = row ?? new Entity(r.Target.LogicalName, r.Target.Id);
                    return retrieved;
            }
            switch (request.RequestName)
            {
                case "WhoAmI":
                    var who = new OrganizationResponse { ResponseName = "WhoAmI" };
                    who.Results["UserId"] = UserId;
                    who.Results["BusinessUnitId"] = Guid.Empty;
                    who.Results["OrganizationId"] = OrganizationId;
                    return Convert<Microsoft.Crm.Sdk.Messages.WhoAmIResponse>(who);
                case "RetrieveVersion":
                    var version = new OrganizationResponse { ResponseName = "RetrieveVersion" };
                    version.Results["Version"] = Version;
                    return Convert<Microsoft.Crm.Sdk.Messages.RetrieveVersionResponse>(version);
                default:
                    // RetrieveCurrentOrganization and the rest: not available, as on-premises.
                    throw new InvalidOperationException($"The request {request.RequestName} is not supported by the test service.");
            }
        }

        private static T Convert<T>(OrganizationResponse source) where T : OrganizationResponse, new()
        {
            var target = new T();
            foreach (var kv in source.Results) target.Results[kv.Key] = kv.Value;
            return target;
        }

        public Guid Create(Entity entity) => throw new NotSupportedException("Read only");
        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) => throw new NotSupportedException("Not used by the readers");
        public void Update(Entity entity) => throw new NotSupportedException("Read only");
        public void Delete(string entityName, Guid id) => throw new NotSupportedException("Read only");
        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new NotSupportedException("Read only");
        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities) => throw new NotSupportedException("Read only");
    }
}

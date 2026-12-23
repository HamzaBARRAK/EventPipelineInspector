using System;
using System.Collections.Generic;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace EventPipelineInspector.Compare
{
    /// <summary>Raised when the tool sends anything else than a read: the run stops and the report gives the reason.</summary>
    public class ReadOnlyViolationException : InvalidOperationException
    {
        public ReadOnlyViolationException(string operation) : base($"Read only: '{operation}' was refused, nothing was sent to Dataverse.") { }
    }

    /// <summary>
    /// Wraps the connection: only reads reach Dataverse. Create, Update, Delete, Associate and Disassociate always throw,
    /// and Execute only accepts the read requests of the white list.
    /// </summary>
    public class ReadOnlyOrganizationService : IOrganizationService
    {
        /// <summary>Requests sent by the readers of Event Pipeline Inspector; all of them only read.</summary>
        public static readonly HashSet<string> AllowedRequests = new HashSet<string>(StringComparer.Ordinal)
        {
            "RetrieveMultiple", "Retrieve", "WhoAmI", "RetrieveVersion", "RetrieveCurrentOrganization", "RetrieveAllEntities", "RetrieveEntity"
        };

        private readonly IOrganizationService inner;

        public ReadOnlyOrganizationService(IOrganizationService inner)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        public OrganizationResponse Execute(OrganizationRequest request)
        {
            // The name and the type must both be reads: a custom request class cannot borrow the name of a read.
            if (request == null || !AllowedRequests.Contains(request.RequestName ?? "") || !IsReadType(request))
                throw new ReadOnlyViolationException("Execute " + (request?.RequestName ?? "null") + " (" + request?.GetType().FullName + ")");
            return inner.Execute(request);
        }

        private static bool IsReadType(OrganizationRequest request)
        {
            var type = request.GetType();
            if (type == typeof(OrganizationRequest)) return true;
            return type.Namespace == "Microsoft.Xrm.Sdk.Messages" || type.Namespace == "Microsoft.Crm.Sdk.Messages";
        }

        public EntityCollection RetrieveMultiple(QueryBase query) => inner.RetrieveMultiple(query);

        public Entity Retrieve(string entityName, Guid id, ColumnSet columnSet) => inner.Retrieve(entityName, id, columnSet);

        public Guid Create(Entity entity) => throw new ReadOnlyViolationException("Create " + entity?.LogicalName);

        public void Update(Entity entity) => throw new ReadOnlyViolationException("Update " + entity?.LogicalName);

        public void Delete(string entityName, Guid id) => throw new ReadOnlyViolationException("Delete " + entityName);

        public void Associate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities)
            => throw new ReadOnlyViolationException("Associate " + entityName);

        public void Disassociate(string entityName, Guid entityId, Relationship relationship, EntityReferenceCollection relatedEntities)
            => throw new ReadOnlyViolationException("Disassociate " + entityName);
    }
}

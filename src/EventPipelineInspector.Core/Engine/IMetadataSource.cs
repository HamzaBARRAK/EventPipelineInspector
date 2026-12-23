using System.Collections.Generic;
using System.Threading;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Engine
{
    /// <summary>
    /// Columns and cascading relationships of a table, loaded on demand (for example from Dataverse metadata).
    /// Used by <see cref="EnvironmentSnapshot"/> for the tables it has not cached yet.
    /// </summary>
    public interface IMetadataSource
    {
        /// <summary>Columns of the table (empty when unknown).</summary>
        List<ColumnInfo> Columns(string entity, CancellationToken ct = default);

        /// <summary>1:N relationships where the table is the parent, with a cascade.</summary>
        List<RelationshipCascade> Relationships(string entity, CancellationToken ct = default);
    }
}

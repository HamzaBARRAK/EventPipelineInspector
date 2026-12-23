using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace EventPipelineInspector.Core.Model
{
    /// <summary>
    /// One automation element that runs (or may run) when a record of a table receives a message.
    /// A source element that reacts to several messages (e.g. a workflow on Create and Update) yields one node per message.
    /// </summary>
    public class EventNode
    {
        /// <summary>Id of the source record (step, workflow, callback registration...).</summary>
        public Guid Id { get; set; }

        /// <summary>Unique key within a snapshot: kind, id and message.</summary>
        [JsonIgnore]
        public string Key => $"{Kind}:{Id:N}:{Message}";

        public EventKind Kind { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }

        /// <summary>Logical name of the table.</summary>
        public string Entity { get; set; }

        /// <summary>SDK message name (Create, Update, Delete, Assign, SetState, custom API name...).</summary>
        public string Message { get; set; }

        /// <summary>10, 20, 30, 40, or 99 for asynchronous elements.</summary>
        public int Stage { get; set; }

        /// <summary>Stage as registered (an async step is registered on 40 but displayed in the async lane, 99).</summary>
        public int RegisteredStage { get; set; }

        public ExecutionMode Mode { get; set; }
        public int Rank { get; set; }

        /// <summary>Filtering columns; empty means all columns.</summary>
        public List<string> FilteringAttributes { get; set; } = new List<string>();

        public List<ImageInfo> Images { get; set; } = new List<ImageInfo>();

        /// <summary>Display text of the identity used at run time.</summary>
        public string RunAs { get; set; }
        public Guid? ImpersonatingUserId { get; set; }

        /// <summary>False when the impersonated / run-as user is disabled or deleted.</summary>
        public bool? RunAsUserIsValid { get; set; }

        public NodeState State { get; set; }
        public bool IsManaged { get; set; }
        public bool IsHidden { get; set; }

        /// <summary>True for elements shipped by Microsoft (msdyn_, adx_, internal platform steps...).</summary>
        public bool IsMicrosoft { get; set; }

        /// <summary>
        /// Who ships the element, set by the caller with <see cref="Engine.EventGraphBuilder.ApplyOrigins"/>; null when not marked.
        /// Not part of the document format.
        /// </summary>
        [JsonIgnore]
        public NodeOrigin? Origin { get; set; }

        /// <summary>Solutions that contain the element (friendly names).</summary>
        public List<string> Solutions { get; set; } = new List<string>();

        public List<Guid> SolutionIds { get; set; } = new List<Guid>();

        /// <summary>Unique names of the managed solutions containing the element.</summary>
        public List<string> ManagedSolutions { get; set; } = new List<string>();

        /// <summary>True when an unmanaged (Active) layer sits on top of a managed component.</summary>
        public bool HasUnmanagedLayer { get; set; }

        /// <summary>Columns written on <see cref="Entity"/> by the element, when known.</summary>
        public List<string> Writes { get; set; } = new List<string>();

        /// <summary>Writes on other tables: table → columns (empty list = record created/deleted).</summary>
        public Dictionary<string, List<string>> WritesOtherTables { get; set; } = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Tables where the element creates records.</summary>
        public List<string> CreatesRecords { get; set; } = new List<string>();

        /// <summary>Tables where the element deletes records.</summary>
        public List<string> DeletesRecords { get; set; } = new List<string>();

        /// <summary>
        /// Detailed writes with their conditions (workflow branches, flow If / Switch, child workflows, custom activities).
        /// When present, the simulation uses them instead of <see cref="Writes"/> / <see cref="WritesOtherTables"/>.
        /// </summary>
        public List<WriteGroup> WriteGroups { get; set; } = new List<WriteGroup>();

        /// <summary>Flow trigger conditions (Power Automate expressions) and their parsed form.</summary>
        public List<string> TriggerConditions { get; set; } = new List<string>();
        public ConditionNode TriggerCondition { get; set; }

        /// <summary>Custom workflow activities used by a workflow (type names).</summary>
        public List<string> CustomActivities { get; set; } = new List<string>();

        /// <summary>The code tests context.Depth (found in the assembly or declared): loops are probably stopped.</summary>
        public bool HasDepthGuard { get; set; }

        /// <summary>The code reads the PreImage (compares old and new values before writing).</summary>
        public bool ComparesPreImage { get; set; }

        /// <summary>Where <see cref="Writes"/> comes from.</summary>
        public WritesSource WritesSource { get; set; }

        /// <summary>Columns read by the element's conditions (business rules, workflows, calculated columns).</summary>
        public List<string> Reads { get; set; } = new List<string>();

        // ---------- plugin specific ----------
        public string TypeName { get; set; }
        public Guid? PluginTypeId { get; set; }
        public string AssemblyName { get; set; }
        public Guid? AssemblyId { get; set; }
        public string AssemblyVersion { get; set; }
        public string IsolationMode { get; set; }
        public string AssemblySource { get; set; }
        public string PackageName { get; set; }

        /// <summary>Unsecure configuration only: the secure configuration is never read.</summary>
        public string Configuration { get; set; }

        public bool AsyncAutoDelete { get; set; }
        public string SupportedDeployment { get; set; }

        /// <summary>Webhook / Service Bus / Event Hub targeted by the step, when the event handler is a service endpoint.</summary>
        public ServiceEndpointInfo ServiceEndpoint { get; set; }

        public ExecutionStatistics Statistics { get; set; }

        // ---------- workflow / flow specific ----------
        /// <summary>Category of the workflow record (0 workflow, 2 business rule, 5 cloud flow...).</summary>
        public int? WorkflowCategory { get; set; }

        /// <summary>
        /// Set when the node is shown in the pipeline of another message: Update requests containing ownerid / statecode also run
        /// the Assign / SetState steps, and Assign / SetState requests also run the Update steps.
        /// </summary>
        public string ViaMessage { get; set; }

        /// <summary>Columns that must be in the Target for the node to run through <see cref="ViaMessage"/>.</summary>
        public List<string> ImplicitTriggerColumns { get; set; } = new List<string>();

        /// <summary>Workflow trigger columns (triggeronupdateattributelist).</summary>
        public List<string> TriggerAttributes { get; set; } = new List<string>();

        /// <summary>OData filter expression of a cloud flow trigger.</summary>
        public string FilterExpression { get; set; }

        /// <summary>Scope (user, business unit, organization...).</summary>
        public string Scope { get; set; }
        public int? ScopeCode { get; set; }

        /// <summary>For cloud flows: true when an active callbackregistration confirms the subscription.</summary>
        public bool? SubscriptionConfirmed { get; set; }

        /// <summary>Workflow id of the flow / workflow (used for maker portal links).</summary>
        public Guid? WorkflowId { get; set; }

        /// <summary>True when the element is not part of any solution other than Default / Active.</summary>
        public bool OutsideSolution { get; set; }

        // ---------- informational ----------
        /// <summary>Formula, form handler, rule detail... depending on the kind.</summary>
        public string Detail { get; set; }

        /// <summary>For form scripts: event name (onload, onsave, onchange).</summary>
        public string ClientEvent { get; set; }

        [JsonIgnore]
        public Lane Lane
        {
            get
            {
                switch (Mode)
                {
                    case ExecutionMode.Client: return Lane.Client;
                    case ExecutionMode.Informational: return Lane.Informational;
                    case ExecutionMode.Async: return Lane.Async;
                }
                if (Kind == EventKind.BusinessRule) return Lane.Declarative;
                switch (Stage)
                {
                    case Stages.PreValidation: return Lane.PreValidation;
                    case Stages.PreOperation: return Lane.PreOperation;
                    case Stages.MainOperation: return Lane.MainOperation;
                    default: return Lane.PostOperation;
                }
            }
        }

        [JsonIgnore]
        public bool IsTransactional => Stages.IsTransactional(Stage, Mode);

        /// <summary>
        /// Writes on its own table made before the database operation (PreValidation / PreOperation sync, entity business rules)
        /// change the Target of the same operation: they do not start a new Update.
        /// </summary>
        [JsonIgnore]
        public bool WritesInSameOperation
            => Mode == ExecutionMode.Sync
               && (Kind == EventKind.BusinessRule
                   || ((Kind == EventKind.PluginStep || Kind == EventKind.RealtimeWorkflow) && (Stage == Stages.PreValidation || Stage == Stages.PreOperation)));

        [JsonIgnore]
        public bool HasFilter => FilteringAttributes != null && FilteringAttributes.Count > 0;

        /// <summary>Short type label used by exports and the timeline.</summary>
        [JsonIgnore]
        public string KindLabel => Localization.L.Kind(Kind);

        /// <summary>True when what the element writes is not known (plugin or external system without annotation).</summary>
        [JsonIgnore]
        public bool HasUnknownWrites
            => WritesSource == WritesSource.Unknown
               && (Kind == EventKind.PluginStep || Kind == EventKind.CustomApiMain || Kind == EventKind.Webhook || Kind == EventKind.ServiceEndpoint);

        /// <summary>Writes used by the simulation: detailed groups, or the flat lists as unconditional writes.</summary>
        public List<WriteGroup> EffectiveWriteGroups()
        {
            var groups = new List<WriteGroup>();
            if (WriteGroups.Count > 0) groups.AddRange(WriteGroups);
            else
            {
                if (Writes.Count > 0) groups.Add(new WriteGroup { Entity = Entity, Columns = Writes.ToList() });
                groups.AddRange(WritesOtherTables.Where(kv => kv.Value.Count > 0).Select(kv => new WriteGroup { Entity = kv.Key, Columns = kv.Value.ToList() }));
                groups.AddRange(CreatesRecords.Select(t => new WriteGroup { Entity = t, Operation = "Create" }));
                groups.AddRange(DeletesRecords.Select(t => new WriteGroup { Entity = t, Operation = "Delete" }));
            }
            if (HasUnknownWrites) groups.Add(new WriteGroup { Entity = Entity, UnknownColumns = true });
            return groups;
        }

        public EventNode CloneFor(string message)
        {
            var clone = (EventNode)MemberwiseClone();
            clone.Message = message;
            clone.FilteringAttributes = FilteringAttributes.ToList();
            clone.Images = Images.ToList();
            clone.Solutions = Solutions.ToList();
            clone.SolutionIds = SolutionIds.ToList();
            clone.ManagedSolutions = ManagedSolutions.ToList();
            clone.Writes = Writes.ToList();
            clone.WritesOtherTables = new Dictionary<string, List<string>>(WritesOtherTables, StringComparer.OrdinalIgnoreCase);
            clone.Reads = Reads.ToList();
            clone.CreatesRecords = CreatesRecords.ToList();
            clone.DeletesRecords = DeletesRecords.ToList();
            clone.TriggerAttributes = TriggerAttributes.ToList();
            clone.ImplicitTriggerColumns = ImplicitTriggerColumns.ToList();
            clone.WriteGroups = WriteGroups.ToList();
            clone.TriggerConditions = TriggerConditions.ToList();
            clone.CustomActivities = CustomActivities.ToList();
            return clone;
        }

        public override string ToString() => $"{Stages.Name(Stage)} #{Rank} {Name}";
    }

    public enum WritesSource
    {
        Unknown,
        /// <summary>Read from the workflow XAML or the flow definition.</summary>
        Definition,
        /// <summary>Declared by the developer in the local annotations file.</summary>
        Annotation,
        /// <summary>Heuristic detection from string literals of the plugin assembly.</summary>
        AssemblyScan
    }

    public class ImageInfo
    {
        public ImageType Type { get; set; }
        public string Alias { get; set; }

        /// <summary>Empty = all columns.</summary>
        public List<string> Attributes { get; set; } = new List<string>();

        public string MessagePropertyName { get; set; }

        public override string ToString()
            => $"{Type}({Alias}: {(Attributes.Count == 0 ? "*" : string.Join(", ", Attributes))})";
    }

    public class ServiceEndpointInfo
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Contract { get; set; }
        public string Url { get; set; }
        public string MessageFormat { get; set; }
    }

    public class ExecutionStatistics
    {
        public double AverageExecuteTimeMs { get; set; }
        public int ExecuteCount { get; set; }
        public int FailureCount { get; set; }
        public int CrashCount { get; set; }

        [JsonIgnore]
        public double FailureRate => ExecuteCount == 0 ? 0 : (double)FailureCount / ExecuteCount;
    }
}

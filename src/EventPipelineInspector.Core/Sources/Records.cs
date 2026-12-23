using System;
using System.Collections.Generic;

namespace EventPipelineInspector.Core.Sources
{
    // Plain records read from Dataverse, input of the conversions into EventNode (no dependency on the Dataverse SDK).
    // Conventions: a null number is a column without value; texts are the values of the columns (the name of a lookup
    // when it has one, otherwise its id); "formatted" texts are the labels returned by Dataverse (choices, two options).

    /// <summary>Lookup value: table, id and name.</summary>
    public class RecordRef
    {
        public string LogicalName { get; set; }
        public Guid Id { get; set; }
        public string Name { get; set; }
    }

    /// <summary>sdkmessageprocessingstep, with the name of its message and the table of its filter.</summary>
    public class PluginStepRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public int? Stage { get; set; }
        public int? Mode { get; set; }
        public int? Rank { get; set; }
        public string FilteringAttributes { get; set; }
        public int? StateCode { get; set; }
        public bool IsManaged { get; set; }
        public bool IsHidden { get; set; }
        public bool AsyncAutoDelete { get; set; }

        /// <summary>Formatted.</summary>
        public string SupportedDeployment { get; set; }

        public string Configuration { get; set; }
        public RecordRef ImpersonatingUser { get; set; }
        public RecordRef EventHandler { get; set; }
        public RecordRef PluginType { get; set; }

        /// <summary>sdkmessage.name.</summary>
        public string MessageName { get; set; }

        /// <summary>sdkmessagefilter.primaryobjecttypecode; null or "none" for a step on every table.</summary>
        public string PrimaryEntity { get; set; }
    }

    /// <summary>sdkmessageprocessingstepimage.</summary>
    public class StepImageRecord
    {
        public Guid StepId { get; set; }
        public int? ImageType { get; set; }
        public string EntityAlias { get; set; }
        public string Attributes { get; set; }
        public string MessagePropertyName { get; set; }
    }

    /// <summary>plugintype.</summary>
    public class PluginTypeRecord
    {
        public Guid Id { get; set; }
        public string TypeName { get; set; }
        public RecordRef PluginAssembly { get; set; }
    }

    /// <summary>pluginassembly (without its content).</summary>
    public class PluginAssemblyRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }

        /// <summary>Formatted.</summary>
        public string IsolationMode { get; set; }

        /// <summary>Formatted.</summary>
        public string SourceType { get; set; }

        public RecordRef Package { get; set; }
    }

    /// <summary>pluginpackage (without its content).</summary>
    public class PluginPackageRecord
    {
        public Guid Id { get; set; }
        public string UniqueName { get; set; }
        public string Version { get; set; }
    }

    /// <summary>serviceendpoint (webhooks, Service Bus, Event Hub...).</summary>
    public class ServiceEndpointRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }

        /// <summary>Choice value (8 = webhook).</summary>
        public int? ContractCode { get; set; }

        /// <summary>Formatted.</summary>
        public string Contract { get; set; }

        public string Url { get; set; }
        public string NamespaceAddress { get; set; }
        public string Path { get; set; }

        /// <summary>Formatted.</summary>
        public string MessageFormat { get; set; }
    }

    /// <summary>workflow: classic workflow (category 0), business rule (2) or cloud flow (5).</summary>
    public class WorkflowRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string UniqueName { get; set; }
        public string Description { get; set; }
        public int? Category { get; set; }
        public int? Mode { get; set; }
        public string PrimaryEntity { get; set; }
        public bool TriggerOnCreate { get; set; }
        public bool TriggerOnDelete { get; set; }

        /// <summary>Null when the workflow does not run on Update.</summary>
        public string TriggerOnUpdateAttributeList { get; set; }

        public int? CreateStage { get; set; }
        public int? UpdateStage { get; set; }
        public int? DeleteStage { get; set; }
        public int? RunAs { get; set; }
        public int? Scope { get; set; }

        /// <summary>Formatted scope.</summary>
        public string ScopeLabel { get; set; }

        public int? StateCode { get; set; }
        public bool IsManaged { get; set; }
        public int? Rank { get; set; }
        public RecordRef Owner { get; set; }
        public string Xaml { get; set; }
        public string ClientData { get; set; }
        public Guid? WorkflowIdUnique { get; set; }
        public Guid? ResourceId { get; set; }
    }

    /// <summary>processtrigger of a business rule.</summary>
    public class ProcessTriggerRecord
    {
        public Guid ProcessId { get; set; }
        public int? Scope { get; set; }
        public RecordRef Form { get; set; }
    }

    /// <summary>callbackregistration: subscription of a cloud flow to a Dataverse event.</summary>
    public class CallbackRegistrationRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string EntityName { get; set; }
        public int? Message { get; set; }
        public string FilteringAttributes { get; set; }
        public string FilterExpression { get; set; }
        public int? Scope { get; set; }
        public int? RunAs { get; set; }
        public string CreatedByName { get; set; }

        /// <summary>Every column value as text (the id of a lookup): the flow ids are searched in them.</summary>
        public List<string> AttributeValues { get; set; } = new List<string>();
    }

    /// <summary>customapi.</summary>
    public class CustomApiRecord
    {
        public Guid Id { get; set; }
        public string UniqueName { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public RecordRef PluginType { get; set; }

        /// <summary>Formatted.</summary>
        public string BindingType { get; set; }

        public string BoundEntityLogicalName { get; set; }
        public bool IsFunction { get; set; }

        /// <summary>Formatted.</summary>
        public string AllowedCustomProcessingStepType { get; set; }

        public bool IsManaged { get; set; }
        public string ExecutePrivilegeName { get; set; }
    }

    /// <summary>duplicaterule.</summary>
    public class DuplicateRuleRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string BaseEntityName { get; set; }
        public string MatchingEntityName { get; set; }
        public int? StateCode { get; set; }
        public bool IsManaged { get; set; }
    }

    /// <summary>duplicaterulecondition.</summary>
    public class DuplicateRuleConditionRecord
    {
        public Guid RuleId { get; set; }
        public string BaseAttributeName { get; set; }
    }

    /// <summary>sla.</summary>
    public class SlaRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public int? PrimaryEntityOtc { get; set; }
        public int? StateCode { get; set; }
        public bool IsDefault { get; set; }

        /// <summary>Formatted.</summary>
        public string SlaVersion { get; set; }

        public string ApplicableFrom { get; set; }
        public bool IsManaged { get; set; }
    }

    /// <summary>routingrule (cases).</summary>
    public class RoutingRuleRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public int? StateCode { get; set; }
        public bool IsManaged { get; set; }
    }

    /// <summary>systemform (main and quick create forms).</summary>
    public class SystemFormRecord
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string ObjectTypeCode { get; set; }

        /// <summary>Formatted.</summary>
        public string Type { get; set; }

        public string FormXml { get; set; }
        public int? FormActivationState { get; set; }
        public bool IsManaged { get; set; }
    }

    /// <summary>plugintypestatistic.</summary>
    public class PluginTypeStatisticRecord
    {
        public Guid PluginTypeId { get; set; }
        public int? AverageExecuteTimeMs { get; set; }
        public int? ExecuteCount { get; set; }
        public int? FailureCount { get; set; }
        public int? CrashCount { get; set; }
    }

    /// <summary>solutioncomponent (workflow or step), with its solution.</summary>
    public class SolutionComponentRecord
    {
        public Guid ObjectId { get; set; }
        public Guid SolutionId { get; set; }
        public string SolutionUniqueName { get; set; }
        public string SolutionFriendlyName { get; set; }
        public bool SolutionIsManaged { get; set; }
    }

    /// <summary>systemuser.</summary>
    public class UserRecord
    {
        public Guid Id { get; set; }
        public string FullName { get; set; }
        public bool IsDisabled { get; set; }
    }
}

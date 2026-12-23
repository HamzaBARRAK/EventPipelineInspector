namespace EventPipelineInspector.Core.Model
{
    /// <summary>Type of automation represented by an <see cref="EventNode"/>.</summary>
    public enum EventKind
    {
        PluginStep,
        RealtimeWorkflow,
        BackgroundWorkflow,
        CloudFlow,
        BusinessRule,
        Webhook,
        ServiceEndpoint,
        CustomApiMain,
        CalculatedColumn,
        RollupColumn,
        DuplicateDetectionRule,
        Sla,
        RoutingRule,
        FormScript
    }

    public enum ExecutionMode
    {
        Sync,
        Async,
        /// <summary>Not part of the server pipeline (calculated column, SLA, ...): shown for information.</summary>
        Informational,
        /// <summary>Runs in the browser (form JavaScript).</summary>
        Client
    }

    public enum NodeState
    {
        Active,
        Disabled
    }

    public enum Severity
    {
        Info = 0,
        Medium = 1,
        High = 2,
        Critical = 3
    }

    public enum ImageType
    {
        PreImage = 0,
        PostImage = 1,
        Both = 2
    }

    /// <summary>Visual lane of the timeline.</summary>
    public enum Lane
    {
        PreValidation = 10,
        PreOperation = 20,
        MainOperation = 30,
        PostOperation = 40,
        Async = 99,
        /// <summary>Entity-scope business rules ("Server-side declarative logic" banner).</summary>
        Declarative = 100,
        /// <summary>Calculated/rollup columns, duplicate detection, SLA, routing rules.</summary>
        Informational = 110,
        /// <summary>Form JavaScript, outside the server pipeline.</summary>
        Client = 120
    }

    public static class Stages
    {
        public const int PreValidation = 10;
        public const int PreOperation = 20;
        public const int MainOperation = 30;
        public const int PostOperation = 40;
        public const int Async = 99;

        public static string Name(int stage)
        {
            switch (stage)
            {
                case PreValidation: return "PreValidation";
                case PreOperation: return "PreOperation";
                case MainOperation: return "MainOperation";
                case PostOperation: return "PostOperation";
                case Async: return "Async";
                default: return stage.ToString();
            }
        }

        /// <summary>True when an exception at this stage rolls back the whole operation.</summary>
        public static bool IsTransactional(int stage, ExecutionMode mode)
            => mode == ExecutionMode.Sync && (stage == PreOperation || stage == MainOperation || stage == PostOperation);
    }

    /// <summary>Who ships an element, as decided by the caller (<see cref="EventNode.Origin"/>).</summary>
    public enum NodeOrigin
    {
        /// <summary>Built by the customer (or its integrator).</summary>
        Customer,
        /// <summary>Shipped by Microsoft (first-party apps, platform).</summary>
        Microsoft,
        /// <summary>Shipped by a third-party vendor (ISV solution).</summary>
        ThirdParty
    }
}

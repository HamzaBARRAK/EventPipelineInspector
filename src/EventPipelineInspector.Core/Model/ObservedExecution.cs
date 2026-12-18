using System;
using System.Collections.Generic;
using System.Linq;

namespace EventPipelineInspector.Core.Model
{
    /// <summary>One plugin execution read from the Plugin Trace Log ("observed mode").</summary>
    public class ObservedExecution
    {
        public Guid Id { get; set; }
        public Guid CorrelationId { get; set; }
        public Guid? RequestId { get; set; }
        public Guid? StepId { get; set; }
        public string TypeName { get; set; }
        public string MessageName { get; set; }
        public string PrimaryEntity { get; set; }
        public int Depth { get; set; }
        public int Mode { get; set; }
        public int OperationType { get; set; }
        public DateTime? StartTime { get; set; }
        public int DurationMs { get; set; }
        public string ExceptionDetails { get; set; }
        public string MessageBlock { get; set; }

        public List<ObservedExecution> Children { get; set; } = new List<ObservedExecution>();

        public bool Failed => !string.IsNullOrWhiteSpace(ExceptionDetails);

        public override string ToString()
            => $"[{Depth}] {PrimaryEntity} / {MessageName} – {TypeName} ({DurationMs} ms)";
    }

    /// <summary>All executions sharing one correlation id: one user operation and its cascades.</summary>
    public class ObservedOperation
    {
        public Guid CorrelationId { get; set; }
        public DateTime? StartTime { get; set; }
        public List<ObservedExecution> Roots { get; set; } = new List<ObservedExecution>();
        public int ExecutionCount { get; set; }
        public int MaxDepth { get; set; }
        public int TotalDurationMs { get; set; }
        public bool HasFailure { get; set; }

        public IEnumerable<ObservedExecution> Flatten()
        {
            var stack = new Stack<ObservedExecution>(Roots.AsEnumerable().Reverse());
            while (stack.Count > 0)
            {
                var e = stack.Pop();
                yield return e;
                for (var i = e.Children.Count - 1; i >= 0; i--) stack.Push(e.Children[i]);
            }
        }
    }
}

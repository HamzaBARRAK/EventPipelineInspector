using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.Core.Readers
{
    /// <summary>
    /// "Observed mode": reads the Plugin Trace Log, groups executions by correlation id and nests child pipelines by depth.
    /// It shows cascades that static analysis cannot see (a plugin calling service.Update on another table).
    /// </summary>
    public class TraceLogReader
    {
        public const string Source = "Plugin Trace Log";

        public List<ObservedOperation> Read(ReadContext context, string entity, string message, DateTime since, int maxRows, CancellationToken ct)
        {
            // 1. Correlation ids of operations that touched the table / message.
            var rootQuery = new QueryExpression("plugintracelog")
            {
                ColumnSet = new ColumnSet("correlationid"),
                TopCount = Math.Min(maxRows, 5000)
            };
            rootQuery.Criteria.AddCondition("createdon", ConditionOperator.GreaterEqual, since);
            if (!string.IsNullOrEmpty(entity)) rootQuery.Criteria.AddCondition("primaryentity", ConditionOperator.Equal, entity);
            if (!string.IsNullOrEmpty(message)) rootQuery.Criteria.AddCondition("messagename", ConditionOperator.Equal, message);
            rootQuery.AddOrder("createdon", OrderType.Descending);

            var correlationIds = Retrieve(context, rootQuery, ct)
                .Select(r => r.Get<Guid?>("correlationid"))
                .Where(g => g.HasValue)
                .Select(g => g.Value)
                .Distinct()
                .Take(200)
                .ToList();
            if (correlationIds.Count == 0) return new List<ObservedOperation>();

            // 2. Every execution of those operations, whatever the table (cascades).
            var rows = new List<Entity>();
            foreach (var chunk in Chunk(correlationIds, 100))
            {
                var q = new QueryExpression("plugintracelog")
                {
                    ColumnSet = new ColumnSet("correlationid", "requestid", "pluginstepid", "typename", "messagename", "primaryentity",
                        "depth", "mode", "operationtype", "performanceexecutionstarttime", "performanceexecutionduration",
                        "exceptiondetails", "messageblock", "createdon")
                };
                q.Criteria.AddCondition("correlationid", ConditionOperator.In, chunk.Cast<object>().ToArray());
                rows.AddRange(context.RetrieveAll(Source, q, ct));
            }

            return Build(rows.Select(ToExecution));
        }

        /// <summary>Groups executions by correlation id and nests them by depth (public for tests).</summary>
        public static List<ObservedOperation> Build(IEnumerable<ObservedExecution> executions)
        {
            var result = new List<ObservedOperation>();
            foreach (var group in executions.GroupBy(e => e.CorrelationId))
            {
                var ordered = group.OrderBy(e => e.StartTime ?? DateTime.MinValue).ThenBy(e => e.Depth).ToList();
                var operation = new ObservedOperation
                {
                    CorrelationId = group.Key,
                    StartTime = ordered.First().StartTime,
                    ExecutionCount = ordered.Count,
                    MaxDepth = ordered.Max(e => e.Depth),
                    TotalDurationMs = ordered.Where(e => e.Depth == ordered.Min(x => x.Depth)).Sum(e => e.DurationMs),
                    HasFailure = ordered.Any(e => e.Failed)
                };

                var stack = new Stack<ObservedExecution>();
                foreach (var e in ordered)
                {
                    while (stack.Count > 0 && stack.Peek().Depth >= e.Depth) stack.Pop();
                    if (stack.Count == 0) operation.Roots.Add(e);
                    else stack.Peek().Children.Add(e);
                    stack.Push(e);
                }
                result.Add(operation);
            }
            return result.OrderByDescending(o => o.StartTime).ToList();
        }

        private static ObservedExecution ToExecution(Entity r) => new ObservedExecution
        {
            Id = r.Id,
            CorrelationId = r.Get<Guid?>("correlationid") ?? Guid.Empty,
            RequestId = r.Get<Guid?>("requestid"),
            StepId = r.Get<Guid?>("pluginstepid"),
            TypeName = r.Text("typename"),
            MessageName = r.Text("messagename"),
            PrimaryEntity = r.Text("primaryentity"),
            Depth = r.Get<int?>("depth") ?? 1,
            Mode = r.OptionValue("mode", 0),
            OperationType = r.OptionValue("operationtype", 1),
            StartTime = r.Get<DateTime?>("performanceexecutionstarttime") ?? r.Get<DateTime?>("createdon"),
            DurationMs = r.Get<int?>("performanceexecutionduration") ?? 0,
            ExceptionDetails = r.Text("exceptiondetails"),
            MessageBlock = r.Text("messageblock")
        };

        private static List<Entity> Retrieve(ReadContext context, QueryExpression q, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var list = context.ThreadService.RetrieveMultiple(q).Entities.ToList();
            context.AddLog(new QueryLogEntry { Source = Source, Description = "plugintracelog (top)", Rows = list.Count, DurationMs = sw.ElapsedMilliseconds });
            return list;
        }

        private static IEnumerable<List<T>> Chunk<T>(List<T> source, int size)
        {
            for (var i = 0; i < source.Count; i += size) yield return source.Skip(i).Take(size).ToList();
        }
    }
}

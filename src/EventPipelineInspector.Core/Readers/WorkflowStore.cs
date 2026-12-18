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
    /// Loads the workflow table once (classic workflows, business rules and cloud flows) for the readers that need it.
    /// The table is read directly, never through solutioncomponent: flows and workflows outside any solution are included.
    /// </summary>
    internal static class WorkflowStore
    {
        public const int CategoryWorkflow = 0;
        public const int CategoryBusinessRule = 2;
        public const int CategoryCloudFlow = 5;

        public static List<Entity> Get(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var lazy = context.GetOrAdd(SharedItems.Workflows, () => new Lazy<List<Entity>>(() => Load(context, query, ct), LazyThreadSafetyMode.ExecutionAndPublication));
            return lazy.Value;
        }

        private static List<Entity> Load(ReadContext context, PipelineQuery query, CancellationToken ct)
        {
            var q = new QueryExpression("workflow")
            {
                ColumnSet = new ColumnSet("name", "uniquename", "description", "category", "mode", "type", "primaryentity",
                    "triggeroncreate", "triggerondelete", "triggeronupdateattributelist", "createstage", "updatestage",
                    "deletestage", "runas", "scope", "statecode", "statuscode", "ismanaged", "rank", "ownerid",
                    "xaml", "clientdata", "workflowidunique", "resourceid", "ondemand", "subprocess", "createdby", "solutionid")
            };
            q.Criteria.AddCondition("type", ConditionOperator.Equal, 1);
            q.Criteria.AddCondition("category", ConditionOperator.In, CategoryWorkflow, CategoryBusinessRule, CategoryCloudFlow);
            if (!query.IncludeDisabled)
                q.Criteria.AddCondition("statecode", ConditionOperator.Equal, 1);
            return context.RetrieveAll("Workflows", q, ct);
        }

        public static Dictionary<string, string> EntitySetNames(ReadContext context)
            => context.Items.TryGetValue("entitysets", out var v)
                ? (Dictionary<string, string>)v
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Maps an entity set name (accounts) to its logical name (account).</summary>
        public static string ToLogicalName(ReadContext context, string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            var map = EntitySetNames(context);
            return map.TryGetValue(name, out var logical) ? logical : name.ToLowerInvariant();
        }

        public static string RunAsLabel(int runas)
            => runas == 1 ? Localization.L.T("RunAs.Caller") : Localization.L.T("RunAs.Owner");
    }
}

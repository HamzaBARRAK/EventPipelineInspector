using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Sources;
using EventPipelineInspector.Dataverse;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Newtonsoft.Json;

namespace EventPipelineInspector.Compare
{
    /// <summary>
    /// For every classic workflow and business rule of the environment, the differences between the former XAML reader of the
    /// tool and Xrm.Workflow.Core, classified into the accepted corrections (CHANGELOG, "reading corrections"), "lost" or
    /// "other" (defects). Used by the report to explain the differences.
    /// </summary>
    internal static class XamlCheck
    {
        public const string FileName = "xaml-check.jsonl";

        /// <param name="snapshot">Loaded environment: the definitions of the calculated columns of its tables are checked too (optional).</param>
        public static void Write(IOrganizationService service, string folder, Action<string> log, EnvironmentSnapshot snapshot = null)
        {
            var q = new QueryExpression("workflow") { ColumnSet = new ColumnSet("name", "primaryentity", "xaml") };
            q.Criteria.AddCondition("type", ConditionOperator.Equal, 1);
            q.Criteria.AddCondition("category", ConditionOperator.In, 0, 2);
            var rows = new ReadContext(service).RetrieveAll("XAML check", q, CancellationToken.None);
            var definitions = rows
                .Where(r => !string.IsNullOrEmpty(r.GetAttributeValue<string>("primaryentity")) && r.GetAttributeValue<string>("primaryentity") != "none")
                .Select(r => (Id: r.Id, Name: r.GetAttributeValue<string>("name"), Entity: r.GetAttributeValue<string>("primaryentity"), Xaml: r.GetAttributeValue<string>("xaml")))
                .ToList();
            // Calculated columns: keyed by the id of their node.
            var formulas = (snapshot?.Columns ?? new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<ColumnInfo>>())
                .SelectMany(t => t.Value.Where(c => c.SourceType == 1 && !string.IsNullOrEmpty(c.FormulaDefinition))
                    .Select(c => (Id: Columns.DeterministicId($"{t.Key.ToLowerInvariant()}|{c.LogicalName}"), Name: $"{t.Key}.{c.LogicalName}", Entity: t.Key.ToLowerInvariant(), Xaml: c.FormulaDefinition)))
                .ToList();
            var other = 0;
            using (var file = new StreamWriter(Path.Combine(folder, FileName), false, new UTF8Encoding(false)) { NewLine = "\n" })
                foreach (var d in definitions.Concat(formulas).OrderBy(r => r.Id))
                {
                    var differences = XamlReading.Read(d.Xaml, d.Entity).Differences();
                    other += differences.Count(x => !XamlCorrections.Accepted.Contains(x.Category));
                    file.WriteLine(d.Id + "\t" + JsonConvert.SerializeObject(new
                    {
                        d.Name,
                        d.Entity,
                        Differences = differences.Select(x => new { x.Category, x.Detail })
                    }));
                }
            log($"XAML check: {definitions.Count} classic workflows and business rules, {formulas.Count} calculated columns, {other} difference(s) outside the accepted corrections");
        }
    }
}

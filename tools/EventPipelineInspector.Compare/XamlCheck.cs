using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using EventPipelineInspector.Core.Parsing;
using EventPipelineInspector.Dataverse;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Newtonsoft.Json;

namespace EventPipelineInspector.Compare
{
    /// <summary>
    /// For every classic workflow of the environment, the differences between the former XAML reader and Xrm.Workflow.Core,
    /// classified into the accepted corrections (CHANGELOG, "Workflow reading corrections") or "other" (a defect).
    /// Written by the version that reads workflows with Xrm.Workflow.Core; used by the report to explain the differences.
    /// </summary>
    internal static class XamlCheck
    {
        public const string FileName = "xaml-check.jsonl";

        public static void Write(IOrganizationService service, string folder, Action<string> log)
        {
            var q = new QueryExpression("workflow") { ColumnSet = new ColumnSet("name", "primaryentity", "xaml") };
            q.Criteria.AddCondition("type", ConditionOperator.Equal, 1);
            q.Criteria.AddCondition("category", ConditionOperator.Equal, 0);
            var rows = new ReadContext(service).RetrieveAll("XAML check", q, CancellationToken.None);
            var other = 0;
            using (var file = new StreamWriter(Path.Combine(folder, FileName), false, new UTF8Encoding(false)) { NewLine = "\n" })
                foreach (var wf in rows.OrderBy(r => r.Id))
                {
                    var entity = wf.GetAttributeValue<string>("primaryentity");
                    if (string.IsNullOrEmpty(entity) || entity == "none") continue;
                    var differences = WorkflowXamlAnalyzer.Read(wf.GetAttributeValue<string>("xaml"), entity).Differences();
                    other += differences.Count(d => d.Category == XamlCorrections.Other);
                    file.WriteLine(wf.Id + "\t" + JsonConvert.SerializeObject(new
                    {
                        Name = wf.GetAttributeValue<string>("name"),
                        Entity = entity,
                        Differences = differences.Select(d => new { d.Category, d.Detail })
                    }));
                }
            log($"XAML check: {rows.Count} classic workflows, {other} difference(s) outside the accepted corrections");
        }
    }
}

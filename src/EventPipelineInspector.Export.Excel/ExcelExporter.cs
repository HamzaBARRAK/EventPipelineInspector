using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using static EventPipelineInspector.Core.Export.ExportHelper;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.Export.Excel
{
    /// <summary>Excel workbook: Timeline, Alerts, Simulation, Steps and images, Flows.</summary>
    public class ExcelExporter : IExporter
    {
        public string Format => "xlsx";
        public string DisplayName => "Excel (.xlsx)";
        public string FileExtension => ".xlsx";

        public void Export(EventGraph graph, IReadOnlyList<Alert> alerts, SimulationResult simulation, Stream output)
        {
            using (var wb = new XLWorkbook())
            {
                var timeline = wb.Worksheets.Add(L.T("Sheet.Timeline"));
                Table(timeline, Header(graph),
                    new[] { L.T("Col.Lane"), L.T("Col.Stage"), L.T("Col.Rank"), L.T("Col.Type"), L.T("Col.Name"), L.T("Col.Mode"), L.T("Col.Filter"),
                            L.T("Col.RunAs"), L.T("Col.Writes"), L.T("Col.State"), L.T("Col.Managed"), L.T("Col.Solutions"), L.T("Col.Duration") },
                    graph.Nodes.Select(n => new object[]
                    {
                        LaneTitle(n.Lane), Stages.Name(n.RegisteredStage), n.Rank, n.KindLabel, n.Name, n.Mode.ToString(), Filter(n),
                        n.RunAs, Writes(n), L.State(n.State), n.IsManaged, string.Join(", ", n.Solutions), Duration(n)
                    }));

                var alertSheet = wb.Worksheets.Add(L.T("Sheet.Alerts"));
                Table(alertSheet, null,
                    new[] { L.T("Col.Code"), L.T("Col.Severity"), L.T("Col.Title"), L.T("Col.Reason"), L.T("Col.Recommendation"), L.T("Col.Ignored") },
                    (alerts ?? new List<Alert>()).Select(a => new object[] { a.Code, Severity(a.Severity), a.Title, a.Reason, a.Recommendation, a.IsIgnored }));
                ColorSeverity(alertSheet, alerts);

                var simSheet = wb.Worksheets.Add(L.T("Sheet.Simulation"));
                if (simulation != null)
                {
                    simSheet.Cell(1, 1).Value = $"{L.T("Export.ChangedColumns")}: {string.Join(", ", simulation.Request.ChangedColumns)}";
                    simSheet.Cell(2, 1).Value = SimulationSummary(simulation);
                    Table(simSheet, null,
                        new[] { L.T("Export.Wave"), L.T("Col.Table"), L.T("Col.Message"), L.T("Col.Outcome"), L.T("Col.Type"), L.T("Col.Name"), L.T("Col.Reason"), L.T("Col.Writes") },
                        simulation.Waves.SelectMany(w => w.Items.Select(i => new object[]
                        {
                            w.Number, w.Entity, w.Message, Outcome(i.Outcome), L.Kind(i.Kind), i.NodeName, i.Reason, string.Join(", ", i.WrittenColumns)
                        })), startRow: 4);
                }

                var steps = wb.Worksheets.Add(L.T("Sheet.Steps"));
                Table(steps, null,
                    new[] { L.T("Col.Name"), L.T("Col.Stage"), L.T("Col.Mode"), L.T("Col.Rank"), "Type", "Assembly", "Version", "Isolation", L.T("Col.Filter"),
                            L.T("Col.Images"), "Async auto delete", "Configuration", L.T("Col.Duration"), L.T("Col.Executions"), L.T("Col.Failures") },
                    graph.Nodes.Where(n => n.Kind == EventKind.PluginStep || n.Kind == EventKind.Webhook || n.Kind == EventKind.ServiceEndpoint || n.Kind == EventKind.CustomApiMain)
                        .Select(n => new object[]
                        {
                            n.Name, Stages.Name(n.RegisteredStage), n.Mode.ToString(), n.Rank, n.TypeName, n.AssemblyName, n.AssemblyVersion, n.IsolationMode,
                            Filter(n), Images(n), n.AsyncAutoDelete, n.Configuration, Duration(n), n.Statistics?.ExecuteCount, n.Statistics?.FailureCount
                        }));

                var flows = wb.Worksheets.Add(L.T("Sheet.Flows"));
                Table(flows, null,
                    new[] { L.T("Col.Name"), L.T("Col.Message"), L.T("Col.Filter"), "Filter expression", "Scope", L.T("Col.RunAs"), L.T("Col.Subscription"), L.T("Col.Writes"), L.T("Col.OutsideSolution") },
                    graph.Nodes.Where(n => n.Kind == EventKind.CloudFlow).Select(n => new object[]
                    {
                        n.Name, n.Message, Filter(n), n.FilterExpression, n.Scope, n.RunAs, n.SubscriptionConfirmed, Writes(n), n.OutsideSolution
                    }));

                wb.SaveAs(output);
            }
        }

        private static void Table(IXLWorksheet sheet, string title, string[] headers, IEnumerable<object[]> rows, int startRow = 1)
        {
            var row = startRow;
            if (title != null)
            {
                sheet.Cell(row, 1).Value = title;
                sheet.Cell(row, 1).Style.Font.Bold = true;
                row += 2;
            }
            for (var c = 0; c < headers.Length; c++) sheet.Cell(row, c + 1).Value = headers[c];
            var headerRow = row;
            foreach (var values in rows)
            {
                row++;
                for (var c = 0; c < values.Length; c++) sheet.Cell(row, c + 1).Value = XLCellValue.FromObject(values[c]);
            }
            var range = sheet.Range(headerRow, 1, Math.Max(row, headerRow + 1), headers.Length);
            var table = range.CreateTable();
            table.Theme = XLTableTheme.TableStyleLight9;
            sheet.Columns(1, headers.Length).AdjustToContents(1, Math.Min(row, 500), 8, 70);
            sheet.SheetView.FreezeRows(headerRow);
        }

        private static void ColorSeverity(IXLWorksheet sheet, IReadOnlyList<Alert> alerts)
        {
            if (alerts == null) return;
            for (var i = 0; i < alerts.Count; i++)
            {
                var color = alerts[i].Severity == Core.Model.Severity.Critical ? XLColor.FromHtml("#F8D7DA")
                    : alerts[i].Severity == Core.Model.Severity.High ? XLColor.FromHtml("#FDE2C8")
                    : alerts[i].Severity == Core.Model.Severity.Medium ? XLColor.FromHtml("#FFF3CD") : XLColor.FromHtml("#E2E8F0");
                sheet.Cell(i + 2, 2).Style.Fill.BackgroundColor = color;
            }
        }
    }

}

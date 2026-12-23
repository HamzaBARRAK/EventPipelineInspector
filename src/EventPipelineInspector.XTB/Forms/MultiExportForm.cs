using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.XTB.Forms
{
    /// <summary>Multi-table export options: tables or a whole solution, format and folder.</summary>
    public class MultiExportForm : Form
    {
        private readonly RadioButton byTables = new RadioButton { AutoSize = true, Checked = true };
        private readonly RadioButton bySolution = new RadioButton { AutoSize = true };
        private readonly CheckedListBox tables = new CheckedListBox { Width = 380, Height = 260, CheckOnClick = true };
        private readonly ComboBox solution = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380 };
        private readonly ComboBox format = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        private readonly TextBox folder = new TextBox { Width = 330 };
        private readonly EnvironmentSnapshot snapshot;

        public MultiExportForm(EnvironmentSnapshot snapshot, IEnumerable<string> entities, string currentEntity)
        {
            this.snapshot = snapshot;
            Text = "Event Pipeline Inspector – " + L.T("Ui.MultiExport");
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            Padding = new Padding(12);

            byTables.Text = L.T("Ui.SelectedTables");
            bySolution.Text = L.T("Ui.WholeSolution");
            foreach (var e in entities) tables.Items.Add(e, string.Equals(e, currentEntity, StringComparison.OrdinalIgnoreCase));
            solution.Items.AddRange(snapshot.Solutions.Cast<object>().ToArray());
            if (solution.Items.Count > 0) solution.SelectedIndex = 0;
            bySolution.Enabled = solution.Items.Count > 0;
            foreach (var exporter in ExportHelper.All(typeof(EventPipelineInspector.Export.Excel.ExcelExporter).Assembly).Where(x => x.Format != "txt")) format.Items.Add(new ExporterItem(exporter));
            format.SelectedIndex = 0;
            folder.Text = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "EventPipelineInspector", snapshot.EnvironmentName ?? "export");

            var all = new LinkLabel { Text = L.T("Ui.SelectAll"), AutoSize = true };
            all.LinkClicked += (s, e) => { for (var i = 0; i < tables.Items.Count; i++) tables.SetItemChecked(i, true); };
            var browse = new Button { Text = "…", Width = 30 };
            browse.Click += (s, e) =>
            {
                using (var dlg = new FolderBrowserDialog { SelectedPath = folder.Text })
                    if (dlg.ShowDialog(this) == DialogResult.OK) folder.Text = dlg.SelectedPath;
            };

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
            layout.Controls.Add(byTables);
            var tablePanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = Padding.Empty };
            tablePanel.Controls.AddRange(new Control[] { tables, all });
            layout.Controls.Add(tablePanel);
            layout.Controls.Add(bySolution);
            layout.Controls.Add(solution);
            layout.Controls.Add(new Label { Text = L.T("Ui.Format"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            layout.Controls.Add(format);
            layout.Controls.Add(new Label { Text = L.T("Ui.Folder"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            var folderRow = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            folderRow.Controls.AddRange(new Control[] { folder, browse });
            layout.Controls.Add(folderRow);

            var ok = new Button { Text = L.T("Ui.Export"), DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = L.T("Ui.Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(layout);
            Controls.Add(buttons);
        }

        public IExporter Exporter => ((ExporterItem)format.SelectedItem).Exporter;
        public string Folder => folder.Text.Trim();

        public List<string> Entities
            => bySolution.Checked && solution.SelectedItem is SolutionInfo s
                ? MultiTableExporter.EntitiesOfSolution(snapshot, s.Id).ToList()
                : tables.CheckedItems.Cast<string>().ToList();

        private class ExporterItem
        {
            public ExporterItem(IExporter e) { Exporter = e; }
            public IExporter Exporter { get; }
            public override string ToString() => Exporter.DisplayName;
        }
    }
}

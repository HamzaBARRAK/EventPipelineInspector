using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using EventPipelineInspector.Core.Comparison;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.XTB.Controls;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.XTB.Forms
{
    /// <summary>Environment comparison: two JSON exports (or the current environment and a file).</summary>
    public class CompareForm : Form
    {
        private readonly Func<PipelineDocument> current;
        private readonly TextBox source = new TextBox { Width = 420 };
        private readonly TextBox target = new TextBox { Width = 420 };
        private readonly CheckBox useCurrent = new CheckBox { AutoSize = true };
        private readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells
        };
        private readonly Label summary = new Label { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        private ComparisonResult result;

        public CompareForm(Func<PipelineDocument> currentEnvironment)
        {
            current = currentEnvironment;
            Text = "Event Pipeline Inspector – " + L.T("Compare.Title");
            StartPosition = FormStartPosition.CenterParent;
            Width = 1100;
            Height = 700;
            useCurrent.Text = L.T("Ui.UseCurrent");
            useCurrent.Enabled = currentEnvironment != null;
            useCurrent.Checked = currentEnvironment != null;
            source.Enabled = !useCurrent.Checked;
            useCurrent.CheckedChanged += (s, e) => source.Enabled = !useCurrent.Checked;

            var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(8) };
            top.Controls.Add(new Label { Text = L.T("Ui.Source"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            var sourceRow = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            sourceRow.Controls.AddRange(new Control[] { source, Browse(source), useCurrent });
            top.Controls.Add(sourceRow);
            top.SetColumnSpan(sourceRow, 2);
            top.Controls.Add(new Label { Text = L.T("Ui.Target"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            var targetRow = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            targetRow.Controls.AddRange(new Control[] { target, Browse(target) });
            top.Controls.Add(targetRow);
            top.SetColumnSpan(targetRow, 2);

            var compare = new Button { Text = "▶ " + L.T("Ui.Compare"), AutoSize = true };
            var exportMd = new Button { Text = "Markdown…", AutoSize = true };
            var exportHtml = new Button { Text = "HTML…", AutoSize = true };
            compare.Click += (s, e) => Run();
            exportMd.Click += (s, e) => Save("md", EnvironmentComparer.ToMarkdown);
            exportHtml.Click += (s, e) => Save("html", EnvironmentComparer.ToHtml);
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 8, 4) };
            bar.Controls.AddRange(new Control[] { compare, exportMd, exportHtml, summary });

            Controls.Add(grid);
            Controls.Add(bar);
            Controls.Add(top);
            Theme.For(this).Apply(grid);
        }

        private Button Browse(TextBox box)
        {
            var b = new Button { Text = "…", Width = 30 };
            b.Click += (s, e) =>
            {
                using (var dlg = new OpenFileDialog { Filter = "Event Pipeline Inspector JSON (*.json)|*.json" })
                    if (dlg.ShowDialog(this) == DialogResult.OK) box.Text = dlg.FileName;
            };
            return b;
        }

        private void Run()
        {
            try
            {
                var a = useCurrent.Checked ? current() : JsonExporter.Read(File.ReadAllText(source.Text));
                var b = JsonExporter.Read(File.ReadAllText(target.Text));
                result = EnvironmentComparer.Compare(a, b);
                grid.DataSource = result.Differences.Select(d => new
                {
                    Table = d.Entity,
                    d.Message,
                    Difference = L.T("Diff." + d.Kind),
                    Type = L.Kind(d.ElementKind),
                    d.Name,
                    Source = d.SourceValue,
                    Target = d.TargetValue
                }).ToList();
                summary.Text = string.Format(L.T("Compare.Summary"), result.Compared, result.Differences.Count);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Save(string extension, Func<ComparisonResult, string> render)
        {
            if (result == null) return;
            using (var dlg = new SaveFileDialog { Filter = $"*.{extension}|*.{extension}", FileName = $"comparison.{extension}" })
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    File.WriteAllText(dlg.FileName, render(result), new UTF8Encoding(false));
        }
    }
}

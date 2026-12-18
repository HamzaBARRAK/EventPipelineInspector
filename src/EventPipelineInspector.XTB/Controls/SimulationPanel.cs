using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.XTB.Controls
{
    /// <summary>Simulation tab: columns to tick, options, sample values, "Simulate" button and the tree of waves.</summary>
    public class SimulationPanel : UserControl
    {
        private readonly TextBox filter = new TextBox { Dock = DockStyle.Top };
        private readonly CheckedListBox columns = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
        private readonly CheckBox allColumns = new CheckBox { AutoSize = true };
        private readonly CheckBox followTables = new CheckBox { AutoSize = true, Checked = true };
        private readonly CheckBox assumeUnknown = new CheckBox { AutoSize = true, Checked = true };
        private readonly Button simulate = new Button { AutoSize = true };
        private readonly Button clear = new Button { AutoSize = true };
        private readonly DataGridView samples = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = true, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly TreeView waves = new TreeView { Dock = DockStyle.Fill, HideSelection = false, ShowNodeToolTips = true };
        private readonly Label summary = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 40, Padding = new Padding(4), AutoEllipsis = true };
        private readonly HashSet<string> checkedColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private List<ColumnInfo> allColumnInfos = new List<ColumnInfo>();
        private bool binding;
        private Theme theme;

        public SimulationPanel()
        {
            filter.SetCueBanner(L.T("Ui.SearchColumn"));
            allColumns.Text = L.T("Sim.AllColumnsCheckbox");
            followTables.Text = L.T("Ui.FollowTables");
            assumeUnknown.Text = L.T("Ui.AssumeUnknown");
            new ToolTip().SetToolTip(assumeUnknown, L.T("Ui.AssumeUnknownTip"));
            simulate.Text = "▶ " + L.T("Ui.Simulate");
            clear.Text = L.T("Ui.Clear");
            samples.Columns.Add("column", L.T("Ui.SampleColumn"));
            samples.Columns.Add("value", L.T("Ui.SampleValue"));

            var left = new Panel { Dock = DockStyle.Fill };
            left.Controls.Add(columns);
            left.Controls.Add(filter);

            var options = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            options.Controls.AddRange(new Control[] { allColumns, followTables, assumeUnknown });
            var buttons = new FlowLayoutPanel { AutoSize = true };
            buttons.Controls.AddRange(new Control[] { simulate, clear });
            options.Controls.Add(buttons);
            left.Controls.Add(options);

            var sampleGroup = new GroupBox { Dock = DockStyle.Fill, Text = L.T("Ui.SampleValues") };
            sampleGroup.Controls.Add(samples);

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(waves);
            right.Controls.Add(summary);

            var split1 = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 260, FixedPanel = FixedPanel.Panel1 };
            var split2 = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            split1.Panel1.Controls.Add(left);
            split1.Panel2.Controls.Add(split2);
            split2.Panel1.Controls.Add(sampleGroup);
            split2.Panel2.Controls.Add(right);
            Controls.Add(split1);
            Load += (s, e) =>
            {
                split1.SplitterDistance = Math.Min(280, Math.Max(150, Width / 4));
                split2.SplitterDistance = Math.Min(280, Math.Max(150, split2.Width / 3));
            };

            filter.TextChanged += (s, e) => BindColumns();
            columns.ItemCheck += (s, e) =>
            {
                if (binding) return;
                var c = (ColumnItem)columns.Items[e.Index];
                if (e.NewValue == CheckState.Checked) checkedColumns.Add(c.Column.LogicalName);
                else checkedColumns.Remove(c.Column.LogicalName);
            };
            simulate.Click += (s, e) => SimulateRequested?.Invoke(this, BuildRequest());
            clear.Click += (s, e) =>
            {
                checkedColumns.Clear();
                BindColumns();
                waves.Nodes.Clear();
                summary.Text = "";
                Cleared?.Invoke(this, EventArgs.Empty);
            };
            waves.NodeMouseDoubleClick += (s, e) =>
            {
                if (e.Node.Tag is SimulationItem item) ItemActivated?.Invoke(this, item);
            };
        }

        public event EventHandler<SimulationRequest> SimulateRequested;
        public event EventHandler Cleared;
        public event EventHandler<SimulationItem> ItemActivated;

        public bool AssumeUnknownWrites
        {
            get => assumeUnknown.Checked;
            set => assumeUnknown.Checked = value;
        }

        public event EventHandler AssumeUnknownWritesChanged
        {
            add => assumeUnknown.CheckedChanged += value;
            remove => assumeUnknown.CheckedChanged -= value;
        }

        public void ApplyTheme(Theme t)
        {
            theme = t;
            waves.BackColor = columns.BackColor = t.Surface;
            waves.ForeColor = columns.ForeColor = summary.ForeColor = t.Text;
            t.Apply(samples);
        }

        public void SetColumns(IEnumerable<ColumnInfo> value)
        {
            allColumnInfos = value?.Where(c => c.IsValidForUpdate || c.SourceType != 0 || c.LogicalName == "statecode").ToList() ?? new List<ColumnInfo>();
            checkedColumns.IntersectWith(allColumnInfos.Select(c => c.LogicalName));
            BindColumns();
            waves.Nodes.Clear();
            summary.Text = allColumnInfos.Count == 0 ? L.T("Ui.NoColumns") : "";
        }

        private void BindColumns()
        {
            binding = true;
            columns.BeginUpdate();
            columns.Items.Clear();
            var text = filter.Text.Trim();
            foreach (var c in allColumnInfos.Where(c => text.Length == 0
                                                         || c.LogicalName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
                                                         || (c.DisplayName?.IndexOf(text, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0)
                                            .OrderByDescending(c => checkedColumns.Contains(c.LogicalName)).ThenBy(c => c.DisplayName ?? c.LogicalName))
                columns.Items.Add(new ColumnItem(c), checkedColumns.Contains(c.LogicalName));
            columns.EndUpdate();
            binding = false;
        }

        private SimulationRequest BuildRequest()
        {
            var request = new SimulationRequest
            {
                ChangedColumns = checkedColumns.ToList(),
                CallerSendsAllColumns = allColumns.Checked,
                FollowOtherTables = followTables.Checked,
                AssumeUnknownWrites = assumeUnknown.Checked
            };
            foreach (DataGridViewRow row in samples.Rows)
            {
                var column = row.Cells[0].Value?.ToString()?.Trim();
                if (string.IsNullOrEmpty(column)) continue;
                request.SampleValues[column.ToLowerInvariant()] = row.Cells[1].Value?.ToString();
            }
            return request;
        }

        public void ShowResult(SimulationResult result)
        {
            waves.BeginUpdate();
            waves.Nodes.Clear();
            foreach (var wave in result.Waves)
            {
                var waveNode = waves.Nodes.Add("■ " + ExportHelper.WaveTitle(wave));
                if (theme != null && wave.IsConditional) waveNode.ForeColor = theme.OutcomeColor(SimulationOutcome.Conditional);
                foreach (var group in wave.Items.GroupBy(i => i.Outcome).OrderBy(g => g.Key))
                {
                    var groupNode = waveNode.Nodes.Add($"{ExportHelper.Outcome(group.Key)} ({group.Count()})");
                    if (theme != null) groupNode.ForeColor = theme.OutcomeColor(group.Key);
                    foreach (var item in group)
                    {
                        var n = groupNode.Nodes.Add($"{L.Kind(item.Kind)} – {item.NodeName}  ·  {item.Reason}");
                        n.Tag = item;
                        n.ToolTipText = item.WrittenColumns.Count == 0 ? item.Reason : $"{item.Reason}\n{L.T("Col.Writes")}: {string.Join(", ", item.WrittenColumns)}";
                    }
                    if (group.Key != SimulationOutcome.NotTriggered) groupNode.Expand();
                }
                waveNode.Expand();
            }
            foreach (var note in result.Notes)
            {
                var n = waves.Nodes.Add("ⓘ " + note);
                if (theme != null) n.ForeColor = theme.Muted;
            }
            waves.EndUpdate();
            summary.Text = ExportHelper.SimulationSummary(result) + (result.LoopNodeKeys.Count > 0 || result.DepthLimitReached ? "  ·  ⚠ A01 " + L.T("A01.Title") : "");
            if (theme != null) summary.ForeColor = result.LoopNodeKeys.Count > 0 || result.DepthLimitReached ? theme.SeverityColor(Severity.Critical) : theme.Text;
        }

        private class ColumnItem
        {
            public ColumnItem(ColumnInfo c) { Column = c; }
            public ColumnInfo Column { get; }
            public override string ToString() => Column.ToString() + (Column.SourceType == 1 ? " Σ" : Column.SourceType == 2 ? " ∑" : "");
        }
    }

    internal static class TextBoxExtensions
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        /// <summary>Placeholder text of a TextBox (EM_SETCUEBANNER).</summary>
        public static void SetCueBanner(this TextBox box, string text)
        {
            if (box.IsHandleCreated) SendMessage(box.Handle, 0x1501, (IntPtr)1, text);
            else box.HandleCreated += (s, e) => SendMessage(box.Handle, 0x1501, (IntPtr)1, text);
        }

        public static void SetCueBanner(this ToolStripTextBox box, string text) => box.TextBox.SetCueBanner(text);
    }
}

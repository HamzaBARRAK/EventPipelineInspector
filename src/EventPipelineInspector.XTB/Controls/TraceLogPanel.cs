using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EventPipelineInspector.Core.Model;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.XTB.Controls
{
    /// <summary>"Observed mode" tab: Plugin Trace Log grouped by correlation id, child pipelines nested by depth.</summary>
    public class TraceLogPanel : UserControl
    {
        private readonly NumericUpDown hours = new NumericUpDown { Minimum = 1, Maximum = 24 * 30, Value = 24, Width = 60 };
        private readonly CheckBox currentOnly = new CheckBox { AutoSize = true, Checked = true };
        private readonly Button load = new Button { AutoSize = true };
        private readonly Label info = new Label { AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        private readonly TreeView tree = new TreeView { Dock = DockStyle.Fill, HideSelection = false, ShowNodeToolTips = true };
        private readonly TextBox detail = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 9f) };
        private Theme theme;

        public TraceLogPanel()
        {
            currentOnly.Text = L.T("Ui.CurrentTableOnly");
            load.Text = L.T("Ui.LoadTraceLog");
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
            bar.Controls.AddRange(new Control[] { new Label { Text = L.T("Ui.LastHours"), AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, hours, currentOnly, load, info });

            var split = new SplitContainer { Dock = DockStyle.Fill };
            split.Panel1.Controls.Add(tree);
            split.Panel2.Controls.Add(detail);
            Controls.Add(split);
            Controls.Add(bar);
            Load += (s, e) => split.SplitterDistance = Math.Max(200, Width * 3 / 5);

            load.Click += (s, e) => LoadRequested?.Invoke(this, EventArgs.Empty);
            tree.AfterSelect += (s, e) => detail.Text = e.Node.Tag is ObservedExecution x
                ? $"{x.TypeName}\r\n{x.PrimaryEntity} / {x.MessageName} · depth {x.Depth} · {(x.Mode == 1 ? "async" : "sync")} · {x.DurationMs} ms · {x.StartTime:yyyy-MM-dd HH:mm:ss.fff}\r\n"
                  + $"Correlation {x.CorrelationId}\r\n\r\n{x.ExceptionDetails}\r\n{x.MessageBlock}"
                : "";
        }

        public event EventHandler LoadRequested;

        public int Hours => (int)hours.Value;
        public bool CurrentOnly => currentOnly.Checked;

        public void ApplyTheme(Theme t)
        {
            theme = t;
            tree.BackColor = detail.BackColor = t.Surface;
            tree.ForeColor = detail.ForeColor = t.Text;
        }

        public void ShowOperations(List<ObservedOperation> operations)
        {
            tree.BeginUpdate();
            tree.Nodes.Clear();
            foreach (var op in operations)
            {
                var root = tree.Nodes.Add($"{op.StartTime:yyyy-MM-dd HH:mm:ss} · {op.ExecutionCount} {L.T("Ui.Executions")} · {L.T("Ui.MaxDepth")} {op.MaxDepth} · {op.TotalDurationMs} ms"
                                          + (op.HasFailure ? " · ⚠ " + L.T("Ui.Failure") : ""));
                root.ToolTipText = "Correlation " + op.CorrelationId;
                if (op.HasFailure && theme != null) root.ForeColor = theme.SeverityColor(Severity.Critical);
                foreach (var e in op.Roots) Add(root.Nodes, e);
                if (op.MaxDepth > 1) root.Expand();
            }
            tree.EndUpdate();
            info.Text = string.Format(L.T("Ui.TraceLogCount"), operations.Count);
            if (operations.Count == 0) info.Text += " " + L.T("Ui.TraceLogHint");
        }

        private void Add(TreeNodeCollection nodes, ObservedExecution e)
        {
            var n = nodes.Add($"[{e.Depth}] {e.PrimaryEntity} / {e.MessageName} – {e.TypeName} ({e.DurationMs} ms{(e.Mode == 1 ? ", async" : "")})");
            n.Tag = e;
            if (e.Failed && theme != null) n.ForeColor = theme.SeverityColor(Severity.Critical);
            foreach (var c in e.Children) Add(n.Nodes, c);
            n.Expand();
        }
    }
}

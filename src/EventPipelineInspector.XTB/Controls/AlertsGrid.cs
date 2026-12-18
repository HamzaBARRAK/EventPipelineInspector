using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using EventPipelineInspector.Core.Model;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.XTB.Controls
{
    /// <summary>Alerts tab: sortable list, double-click selects the element in the timeline, "Ignore" button.</summary>
    public class AlertsGrid : UserControl
    {
        private readonly DataGridView grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoGenerateColumns = false,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
        };
        private readonly ToolStrip bar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
        private readonly ToolStripButton ignore = new ToolStripButton { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton showIgnored = new ToolStripButton { CheckOnClick = true, DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripLabel count = new ToolStripLabel { Alignment = ToolStripItemAlignment.Right };
        private List<Alert> alerts = new List<Alert>();
        private Theme theme;

        public AlertsGrid()
        {
            ignore.Text = L.T("Ui.Ignore");
            showIgnored.Text = L.T("Ui.ShowIgnored");
            bar.Items.AddRange(new ToolStripItem[] { ignore, showIgnored, count });
            ignore.Click += (s, e) =>
            {
                var a = Selected;
                if (a != null) IgnoreToggled?.Invoke(this, a);
            };
            showIgnored.CheckedChanged += (s, e) => Bind();

            grid.Columns.Add(Col(nameof(Row.Code), L.T("Col.Code"), 50));
            grid.Columns.Add(Col(nameof(Row.Severity), L.T("Col.Severity"), 80));
            grid.Columns.Add(Col(nameof(Row.Title), L.T("Col.Title"), 170));
            grid.Columns.Add(Col(nameof(Row.Reason), L.T("Col.Reason"), 380, true));
            grid.Columns.Add(Col(nameof(Row.Recommendation), L.T("Col.Recommendation"), 320, true));
            grid.Columns.Add(Col(nameof(Row.Ignored), L.T("Col.Ignored"), 60));
            grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && Selected != null) AlertActivated?.Invoke(this, Selected);
            };
            grid.SelectionChanged += (s, e) => ignore.Text = Selected?.IsIgnored == true ? L.T("Ui.Unignore") : L.T("Ui.Ignore");
            grid.CellFormatting += (s, e) =>
            {
                if (theme == null || e.RowIndex < 0 || e.ColumnIndex != 1) return;
                var row = (Row)grid.Rows[e.RowIndex].DataBoundItem;
                e.CellStyle.ForeColor = theme.SeverityColor(row.Alert.Severity);
                e.CellStyle.Font = new System.Drawing.Font(grid.Font, System.Drawing.FontStyle.Bold);
            };

            Controls.Add(grid);
            Controls.Add(bar);
        }

        public event EventHandler<Alert> AlertActivated;
        public event EventHandler<Alert> IgnoreToggled;

        public Alert Selected => grid.CurrentRow?.DataBoundItem is Row r ? r.Alert : null;

        public void ApplyTheme(Theme t)
        {
            theme = t;
            t.Apply(grid);
        }

        public void SetAlerts(IEnumerable<Alert> value)
        {
            alerts = value?.ToList() ?? new List<Alert>();
            Bind();
        }

        private void Bind()
        {
            var rows = alerts.Where(a => showIgnored.Checked || !a.IsIgnored).Select(a => new Row(a)).ToList();
            grid.DataSource = new SortableBindingList<Row>(rows);
            var active = alerts.Count(a => !a.IsIgnored);
            count.Text = string.Format(L.T("Ui.AlertCount"), active, alerts.Count - active);
        }

        private static DataGridViewTextBoxColumn Col(string property, string header, int width, bool wrap = false) => new DataGridViewTextBoxColumn
        {
            DataPropertyName = property,
            HeaderText = header,
            Width = width,
            SortMode = DataGridViewColumnSortMode.Automatic,
            DefaultCellStyle = { WrapMode = wrap ? DataGridViewTriState.True : DataGridViewTriState.False }
        };

        private class Row
        {
            public Row(Alert a) { Alert = a; }
            public Alert Alert { get; }
            public string Code => Alert.Code;
            public string Severity => L.Severity(Alert.Severity);
            public int SeverityOrder => (int)Alert.Severity;
            public string Title => Alert.Title;
            public string Reason => Alert.Reason;
            public string Recommendation => Alert.Recommendation;
            public string Ignored => Alert.IsIgnored ? "✓" : "";
        }
    }

    /// <summary>BindingList sortable by clicking the column headers.</summary>
    public class SortableBindingList<T> : BindingList<T>
    {
        private bool sorted;
        private ListSortDirection direction;
        private PropertyDescriptor property;

        public SortableBindingList(IList<T> list) : base(list) { }

        protected override bool SupportsSortingCore => true;
        protected override bool IsSortedCore => sorted;
        protected override ListSortDirection SortDirectionCore => direction;
        protected override PropertyDescriptor SortPropertyCore => property;

        protected override void ApplySortCore(PropertyDescriptor prop, ListSortDirection dir)
        {
            var items = (List<T>)Items;
            Comparison<T> cmp = (a, b) => Comparer<object>.Default.Compare(prop.GetValue(a), prop.GetValue(b));
            items.Sort(dir == ListSortDirection.Ascending ? cmp : (a, b) => cmp(b, a));
            sorted = true;
            direction = dir;
            property = prop;
            OnListChanged(new ListChangedEventArgs(ListChangedType.Reset, -1));
        }

        protected override void RemoveSortCore()
        {
            sorted = false;
        }
    }
}

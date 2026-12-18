using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using PipelineInspector.Core.Model;
using PipelineInspector.Core.Settings;
using L = PipelineInspector.Core.Localization.L;

namespace PipelineInspector.XTB.Forms
{
    /// <summary>Declares the columns written by a plugin type (local annotations file).</summary>
    public class AnnotationForm : Form
    {
        private readonly CheckedListBox columns = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
        private readonly TextBox others = new TextBox { Dock = DockStyle.Top };
        private readonly TextBox creates = new TextBox { Dock = DockStyle.Top };
        private readonly TextBox notes = new TextBox { Dock = DockStyle.Top };
        private readonly string entity;

        public AnnotationForm(EventNode node, IEnumerable<ColumnInfo> tableColumns, PluginAnnotation existing)
        {
            entity = node.Entity;
            Text = $"{L.T("Ui.DeclareWrites")} – {node.TypeName}";
            StartPosition = FormStartPosition.CenterParent;
            Width = 520;
            Height = 620;

            var current = existing?.Writes.TryGetValue(entity, out var w) == true ? w : node.Writes;
            foreach (var c in tableColumns.Where(c => c.IsValidForUpdate).OrderBy(c => c.LogicalName))
                columns.Items.Add(new Item(c), current.Contains(c.LogicalName, StringComparer.OrdinalIgnoreCase));
            others.Text = string.Join("; ", (existing?.Writes ?? new Dictionary<string, List<string>>())
                .Where(kv => !string.Equals(kv.Key, entity, StringComparison.OrdinalIgnoreCase))
                .Select(kv => $"{kv.Key}: {string.Join(", ", kv.Value)}"));
            creates.Text = string.Join(", ", existing?.Creates ?? node.CreatesRecords);
            notes.Text = existing?.Notes;

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = L.T("Ui.Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.AddRange(new Control[] { cancel, ok });
            AcceptButton = ok;
            CancelButton = cancel;

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 150, Padding = new Padding(4) };
            bottom.Controls.Add(notes);
            bottom.Controls.Add(new Label { Text = L.T("Ui.Notes"), Dock = DockStyle.Top, AutoSize = true });
            bottom.Controls.Add(creates);
            bottom.Controls.Add(new Label { Text = L.T("Ui.CreatesTables"), Dock = DockStyle.Top, AutoSize = true });
            bottom.Controls.Add(others);
            bottom.Controls.Add(new Label { Text = L.T("Ui.OtherTables"), Dock = DockStyle.Top, AutoSize = true });

            Controls.Add(columns);
            Controls.Add(new Label { Text = string.Format(L.T("Ui.ColumnsWrittenOn"), entity), Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) });
            Controls.Add(bottom);
            Controls.Add(buttons);
        }

        public PluginAnnotation Result()
        {
            var a = new PluginAnnotation { Notes = string.IsNullOrWhiteSpace(notes.Text) ? null : notes.Text.Trim() };
            a.Writes[entity] = columns.CheckedItems.Cast<Item>().Select(i => i.Column.LogicalName).ToList();
            foreach (var part in others.Text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':');
                if (kv.Length != 2) continue;
                a.Writes[kv[0].Trim().ToLowerInvariant()] = kv[1].Split(',').Select(c => c.Trim().ToLowerInvariant()).Where(c => c.Length > 0).ToList();
            }
            a.Creates = creates.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim().ToLowerInvariant()).ToList();
            return a;
        }

        private class Item
        {
            public Item(ColumnInfo c) { Column = c; }
            public ColumnInfo Column { get; }
            public override string ToString() => Column.ToString();
        }
    }
}

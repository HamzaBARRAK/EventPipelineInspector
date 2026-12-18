using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.XTB.Controls
{
    /// <summary>Right column: every property of the selected element and the actions on it.</summary>
    public class DetailsPanel : UserControl
    {
        private readonly ListView list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HeaderStyle = ColumnHeaderStyle.None,
            ShowItemToolTips = true,
            BorderStyle = BorderStyle.None
        };
        private readonly FlowLayoutPanel actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(6), WrapContents = false };
        private readonly Label title = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 44, Padding = new Padding(6, 6, 6, 0), AutoEllipsis = true };
        private readonly ContextMenuStrip menu = new ContextMenuStrip();

        public DetailsPanel()
        {
            list.Columns.Add("", 130);
            list.Columns.Add("", 260);
            list.Resize += (s, e) => list.Columns[1].Width = Math.Max(120, list.ClientSize.Width - list.Columns[0].Width - 4);
            menu.Items.Add(L.T("Ui.CopyValue"), null, (s, e) => CopySelected());
            list.ContextMenuStrip = menu;
            list.KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.C) CopySelected(); };

            Controls.Add(list);
            Controls.Add(actions);
            Controls.Add(title);
            title.Font = new Font(Font, FontStyle.Bold);
            ShowNode(null, null, null);
        }

        public event EventHandler OpenInMakerRequested;
        public event EventHandler OpenInPluginRegistrationRequested;
        public event EventHandler DeclareWritesRequested;
        public event EventHandler SearchAssemblyRequested;
        public event EventHandler CopySummaryRequested;

        /// <summary>Declare the writes of a custom workflow activity (type name).</summary>
        public event EventHandler<string> DeclareActivityWritesRequested;

        public EventNode Node { get; private set; }

        public void ApplyTheme(Theme theme)
        {
            BackColor = theme.Surface;
            list.BackColor = theme.Surface;
            list.ForeColor = theme.Text;
            title.ForeColor = theme.Text;
            actions.BackColor = theme.Surface;
        }

        public void ShowNode(EventNode node, EventGraph graph, IEnumerable<Alert> alerts)
        {
            Node = node;
            list.BeginUpdate();
            list.Items.Clear();
            list.Groups.Clear();
            actions.Controls.Clear();

            if (node == null)
            {
                title.Text = L.T("Ui.NoSelection");
                list.EndUpdate();
                return;
            }
            title.Text = node.Name;

            var general = Group(L.T("Ui.General"));
            Add(general, L.T("Col.Type"), node.KindLabel);
            Add(general, L.T("Col.Table"), node.Entity);
            Add(general, L.T("Col.Message"), node.Message + (node.ViaMessage != null ? $" (via {node.ViaMessage}: {string.Join(", ", node.ImplicitTriggerColumns)})" : ""));
            Add(general, L.T("Col.Stage"), $"{Stages.Name(node.RegisteredStage)} ({node.RegisteredStage})");
            Add(general, L.T("Col.Mode"), node.Mode.ToString());
            Add(general, L.T("Col.Rank"), node.Rank.ToString());
            Add(general, L.T("Col.State"), L.State(node.State));
            Add(general, L.T("Ui.Transaction"), node.IsTransactional ? L.T("Ui.Yes") : L.T("Ui.No"));
            Add(general, L.T("Col.Filter"), ExportHelper.Filter(node));
            Add(general, "Filter expression", node.FilterExpression);
            Add(general, L.T("Col.RunAs"), node.RunAs + (node.RunAsUserIsValid == false ? " ⚠ " + L.T("Ui.InvalidUser") : ""));
            Add(general, "Scope", node.Scope);
            Add(general, L.T("Ui.Description"), node.Description);
            Add(general, "Id", node.Id.ToString());

            if (node.TypeName != null || node.AssemblyName != null)
            {
                var asm = Group("Assembly");
                Add(asm, L.T("Ui.Class"), node.TypeName);
                Add(asm, "Assembly", node.AssemblyName);
                Add(asm, "Version", node.AssemblyVersion);
                Add(asm, "Isolation", node.IsolationMode);
                Add(asm, L.T("Ui.Source"), node.AssemblySource);
                Add(asm, "Package", node.PackageName);
                Add(asm, L.T("Ui.Deployment"), node.SupportedDeployment);
                Add(asm, "Configuration", node.Configuration);
                if (node.Mode == ExecutionMode.Async && (node.Kind == EventKind.PluginStep || node.Kind == EventKind.Webhook || node.Kind == EventKind.ServiceEndpoint))
                    Add(asm, "Async auto delete", node.AsyncAutoDelete ? L.T("Ui.Yes") : L.T("Ui.No"));
            }

            if (node.ServiceEndpoint != null)
            {
                var ep = Group("Service endpoint");
                Add(ep, L.T("Col.Name"), node.ServiceEndpoint.Name);
                Add(ep, "Contract", node.ServiceEndpoint.Contract);
                Add(ep, "URL", node.ServiceEndpoint.Url);
                Add(ep, "Format", node.ServiceEndpoint.MessageFormat);
            }

            if (node.Images.Count > 0)
            {
                var img = Group(L.T("Col.Images"));
                foreach (var i in node.Images)
                    Add(img, $"{i.Type} « {i.Alias} »", i.Attributes.Count == 0 ? L.T("Filter.All") : string.Join(", ", i.Attributes));
            }

            var data = Group(L.T("Ui.Data"));
            Add(data, L.T("Col.Writes"), ExportHelper.Writes(node));
            Add(data, L.T("Ui.WritesSource"), L.T("WritesSource." + node.WritesSource));
            foreach (var g in node.WriteGroups.Where(g => g.Condition != null || g.Via != null || g.UnknownColumns))
                Add(data, g.Condition != null ? L.T("Ui.ConditionalWrite") : L.T("Col.Writes"),
                    g.UnknownColumns ? $"{L.T("Writes.Unknown")} ({g.Via})" + (g.Condition != null ? $" if {g.Condition}" : "") : g.ToString());
            if (node.TriggerCondition != null) Add(data, L.T("Detail.TriggerConditions"), node.TriggerCondition.ToString());
            if (node.HasDepthGuard || node.ComparesPreImage)
                Add(data, L.T("Ui.Guards"), string.Join(", ", new[] { node.HasDepthGuard ? "context.Depth" : null, node.ComparesPreImage ? "PreImage" : null }.Where(s => s != null)));
            if (node.Reads.Count > 0) Add(data, L.T("Ui.Reads"), string.Join(", ", node.Reads));
            if (node.Kind == EventKind.RealtimeWorkflow || node.Kind == EventKind.BackgroundWorkflow)
                Add(data, L.T("Ui.TriggerColumns"), node.TriggerAttributes.Count == 0 ? "–" : string.Join(", ", node.TriggerAttributes));
            if (node.SubscriptionConfirmed.HasValue)
                Add(data, L.T("Col.Subscription"), node.SubscriptionConfirmed.Value ? L.T("Ui.Yes") : L.T("Ui.No"));
            Add(data, L.T("Ui.Event"), node.ClientEvent);

            if (node.Statistics != null)
            {
                var st = Group(L.T("Ui.Statistics"));
                Add(st, L.T("Col.Duration"), $"{Math.Round(node.Statistics.AverageExecuteTimeMs)} ms");
                Add(st, L.T("Col.Executions"), node.Statistics.ExecuteCount.ToString("N0"));
                Add(st, L.T("Col.Failures"), $"{node.Statistics.FailureCount:N0} ({node.Statistics.FailureRate:P1})");
                Add(st, "Crashes", node.Statistics.CrashCount.ToString("N0"));
            }

            var sol = Group(L.T("Col.Solutions"));
            Add(sol, L.T("Col.Managed"), node.IsManaged ? L.T("Ui.Yes") : L.T("Ui.No"));
            Add(sol, L.T("Col.Solutions"), node.Solutions.Count == 0 ? L.T("Col.OutsideSolution") : string.Join(", ", node.Solutions));
            if (node.HasUnmanagedLayer) Add(sol, L.T("Ui.Layers"), L.T("A13.Title"));

            if (!string.IsNullOrEmpty(node.Detail))
            {
                var det = Group(L.T("Ui.Details"));
                foreach (var line in node.Detail.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) Add(det, "", line);
            }

            var nodeAlerts = (alerts ?? Enumerable.Empty<Alert>()).Where(a => a.NodeKeys.Contains(node.Key)).ToList();
            if (nodeAlerts.Count > 0)
            {
                var al = Group(L.T("Export.Alerts"));
                foreach (var a in nodeAlerts) Add(al, $"{a.Code} {L.Severity(a.Severity)}", a.Reason + " → " + a.Recommendation);
            }
            list.EndUpdate();

            if (node.WorkflowId.HasValue || node.Kind == EventKind.CloudFlow)
                AddAction(L.T("Ui.OpenMaker"), OpenInMakerRequested);
            if (node.Kind == EventKind.PluginStep || node.Kind == EventKind.Webhook || node.Kind == EventKind.ServiceEndpoint || node.Kind == EventKind.CustomApiMain)
            {
                AddAction(L.T("Ui.OpenPrt"), OpenInPluginRegistrationRequested);
                if (!string.IsNullOrEmpty(node.TypeName)) AddAction(L.T("Ui.DeclareWrites"), DeclareWritesRequested);
                if (node.AssemblyId.HasValue) AddAction(L.T("Ui.SearchAssembly"), SearchAssemblyRequested);
            }
            foreach (var activity in node.CustomActivities)
            {
                var name = activity;
                AddAction(string.Format(L.T("Ui.DeclareActivityWrites"), name.Substring(name.LastIndexOf('.') + 1)), (s, e) => DeclareActivityWritesRequested?.Invoke(this, name));
            }
            AddAction(L.T("Ui.CopySummary"), CopySummaryRequested);
        }

        private ListViewGroup Group(string name)
        {
            var g = new ListViewGroup(name);
            list.Groups.Add(g);
            return g;
        }

        private void Add(ListViewGroup group, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var item = new ListViewItem(new[] { key, value.Replace("\r", " ").Replace("\n", " ") }, group) { ToolTipText = value };
            list.Items.Add(item);
        }

        private void AddAction(string text, EventHandler handler)
        {
            var link = new LinkLabel { Text = text, AutoSize = true, Margin = new Padding(2) };
            link.LinkClicked += (s, e) => handler?.Invoke(this, EventArgs.Empty);
            actions.Controls.Add(link);
        }

        private void CopySelected()
        {
            var text = string.Join(Environment.NewLine, list.SelectedItems.Cast<ListViewItem>().Select(i => $"{i.Text}\t{i.SubItems[1].Text}"));
            if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text);
        }
    }
}

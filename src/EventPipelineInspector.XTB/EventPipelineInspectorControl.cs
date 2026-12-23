using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using McTools.Xrm.Connection;
using Microsoft.Xrm.Sdk;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Dataverse;
using EventPipelineInspector.Core.Rules;
using EventPipelineInspector.Core.Settings;
using EventPipelineInspector.XTB.Controls;
using EventPipelineInspector.XTB.Forms;
using XrmToolBox.Extensibility;
using XrmToolBox.Extensibility.Interfaces;
using L = EventPipelineInspector.Core.Localization.L;
using Label = System.Windows.Forms.Label;
using SolutionInfo = EventPipelineInspector.Core.Model.SolutionInfo;

namespace EventPipelineInspector.XTB
{
    /// <summary>Main screen: toolbar, navigation tree, timeline, details and the bottom tabs.</summary>
    public class EventPipelineInspectorControl : PluginControlBase, IGitHubPlugin, IHelpPlugin, IMessageBusHost
    {
        public const string GitHubUser = "HamzaBARRAK";
        public const string GitHubRepository = "EventPipelineInspector";

        /// <summary>Snapshots kept per connection while XrmToolBox is open ("Refresh" invalidates).</summary>
        private static readonly Dictionary<Guid, EnvironmentSnapshot> Cache = new Dictionary<Guid, EnvironmentSnapshot>();

        private readonly EventGraphBuilder builder = new EventGraphBuilder();
        private readonly RuleEngine ruleEngine = new RuleEngine();
        private RuleSettings settings;
        private PluginAnnotations annotations;
        private EnvironmentSnapshot snapshot;
        private ReadContext context;
        private EventGraph graph;
        private List<Alert> alerts = new List<Alert>();
        private List<Alert> simulationAlerts = new List<Alert>();
        private SimulationResult simulation;
        private Theme theme;
        private bool viewChosenByUser;
        private bool updatingSelectors;
        private Dictionary<string, Severity?> treeSeverity = new Dictionary<string, Severity?>();
        private readonly Dictionary<string, List<NavigationTable>> treeCache = new Dictionary<string, List<NavigationTable>>();
        private EnvironmentSnapshot treeSnapshot;
        private CancellationTokenSource treeCancel;

        // Toolbar
        private readonly ToolStrip toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, ImageScalingSize = new Size(16, 16) };
        private readonly ToolStripButton loadButton = new ToolStripButton();
        private readonly ToolStripButton refreshButton = new ToolStripButton();
        private readonly ToolStripComboBox tableBox = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDown, AutoSize = false, Width = 210, FlatStyle = FlatStyle.System };
        private readonly ToolStripComboBox messageBox = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = 140 };
        private readonly ToolStripComboBox solutionBox = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = 170 };
        private readonly ToolStripButton disabledButton = new ToolStripButton { CheckOnClick = true };
        private readonly ToolStripButton microsoftButton = new ToolStripButton { CheckOnClick = true };
        private readonly ToolStripButton restrictButton = new ToolStripButton { CheckOnClick = true };
        private readonly ToolStripTextBox searchBox = new ToolStripTextBox { AutoSize = false, Width = 150 };
        private readonly ToolStripButton viewButton = new ToolStripButton();
        private readonly ToolStripDropDownButton exportButton = new ToolStripDropDownButton();
        private readonly ToolStripDropDownButton moreButton = new ToolStripDropDownButton();
        private readonly ToolStripButton helpButton = new ToolStripButton();

        // Layout
        private readonly Label warningBar = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 0, Padding = new Padding(8, 4, 8, 4), Visible = false };
        private readonly TreeView navigation = new TreeView { Dock = DockStyle.Fill, HideSelection = false, ShowNodeToolTips = true, BorderStyle = BorderStyle.None };
        private readonly ImageList severityImages = new ImageList { ImageSize = new Size(16, 16), ColorDepth = ColorDepth.Depth32Bit };
        private readonly TimelineControl timeline = new TimelineControl { Dock = DockStyle.Fill };
        private readonly DataGridView tableView = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, Visible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoGenerateColumns = true, MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells
        };
        private readonly DetailsPanel details = new DetailsPanel { Dock = DockStyle.Fill };
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly AlertsGrid alertsGrid = new AlertsGrid { Dock = DockStyle.Fill };
        private readonly SimulationPanel simulationPanel = new SimulationPanel { Dock = DockStyle.Fill };
        private readonly TraceLogPanel traceLogPanel = new TraceLogPanel { Dock = DockStyle.Fill };
        private readonly DataGridView scriptsGrid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        private readonly ListBox journal = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, BorderStyle = BorderStyle.None };
        private readonly SplitContainer mainSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
        private readonly SplitContainer leftSplit = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
        private readonly SplitContainer rightSplit = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
        private TabPage alertsTab;

        /// <summary>The language must be set before the field initializers build the panels.</summary>
        static EventPipelineInspectorControl()
        {
            try
            {
                MigrateSettingsFolder();
                L.Language = RuleSettings.Load(SettingsPath).Language;
            }
            catch (Exception) { /* XrmToolBox paths not available */ }
        }

        /// <summary>Settings and annotations of the versions published as "PipelineInspector" are kept.</summary>
        private static void MigrateSettingsFolder()
        {
            var old = Path.Combine(Paths.SettingsPath, "PipelineInspector");
            if (Directory.Exists(SettingsFolder) || !Directory.Exists(old)) return;
            Directory.CreateDirectory(SettingsFolder);
            foreach (var file in Directory.GetFiles(old))
                File.Copy(file, Path.Combine(SettingsFolder, Path.GetFileName(file)));
        }

        public EventPipelineInspectorControl()
        {
            settings = RuleSettings.Load(SettingsPath);
            annotations = PluginAnnotations.Load(AnnotationsPath);
            BuildUi();
            Load += OnLoad;
        }

        public string RepositoryName => GitHubRepository;
        public string UserName => GitHubUser;
        public string HelpUrl => $"https://github.com/{GitHubUser}/{GitHubRepository}#readme";

        public event EventHandler<MessageBusEventArgs> OnOutgoingMessage;

        private static string SettingsFolder => Path.Combine(Paths.SettingsPath, "EventPipelineInspector");
        private static string SettingsPath => Path.Combine(SettingsFolder, "settings.json");
        private string AnnotationsPath => string.IsNullOrEmpty(settings?.AnnotationsPath) ? Path.Combine(SettingsFolder, "annotations.json") : settings.AnnotationsPath;

        // ------------------------------------------------------------------ UI construction

        private void BuildUi()
        {
            SuspendLayout();
            loadButton.Text = "⟳ " + L.T("Ui.Load");
            loadButton.ToolTipText = L.T("Ui.LoadTip");
            refreshButton.Text = L.T("Ui.Refresh");
            refreshButton.ToolTipText = L.T("Ui.RefreshTip") + " (F5)";
            disabledButton.Text = L.T("Ui.IncludeDisabled");
            microsoftButton.Text = L.T("Ui.IncludeMicrosoft");
            restrictButton.Text = L.T("Ui.RestrictSolution");
            restrictButton.ToolTipText = L.T("Ui.RestrictSolutionTip");
            searchBox.SetCueBanner(L.T("Ui.Search") + " (Ctrl+F)");
            viewButton.Text = L.T("Ui.TableView");
            exportButton.Text = L.T("Ui.Export");
            exportButton.ToolTipText = L.T("Ui.Export") + " (Ctrl+E)";
            moreButton.Text = "⋯";
            helpButton.Text = "?";
            helpButton.Alignment = ToolStripItemAlignment.Right;
            tableBox.ToolTipText = L.T("Col.Table");
            messageBox.ToolTipText = L.T("Col.Message");
            solutionBox.ToolTipText = L.T("Ui.Solution");
            tableBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            tableBox.AutoCompleteSource = AutoCompleteSource.ListItems;

            toolbar.Items.AddRange(new ToolStripItem[]
            {
                loadButton, refreshButton, new ToolStripSeparator(),
                new ToolStripLabel(L.T("Col.Table")), tableBox, new ToolStripLabel(L.T("Col.Message")), messageBox,
                new ToolStripLabel(L.T("Ui.Solution")), solutionBox, restrictButton, new ToolStripSeparator(),
                disabledButton, microsoftButton, new ToolStripSeparator(),
                searchBox, viewButton, exportButton, moreButton, helpButton
            });

            foreach (var exporter in ExportHelper.All(typeof(EventPipelineInspector.Export.Excel.ExcelExporter).Assembly))
            {
                var e = exporter;
                exportButton.DropDownItems.Add(e.DisplayName, null, (s, a) => ExportCurrent(e));
            }
            exportButton.DropDownItems.Add(new ToolStripSeparator());
            exportButton.DropDownItems.Add(L.T("Ui.MultiExport") + "…", null, (s, a) => ExportMultiple());
            exportButton.DropDownItems.Add(L.T("Ui.SaveSnapshot") + "…", null, (s, a) => SaveSnapshot());
            exportButton.DropDownItems.Add(L.T("Compare.Title") + "…", null, (s, a) => Compare());

            moreButton.DropDownItems.Add(L.T("Ui.OpenSnapshot") + "…", null, (s, a) => OpenSnapshot());
            moreButton.DropDownItems.Add(L.T("Ui.Demo"), null, (s, a) => ApplySnapshot(DemoEnvironment.Create(), offline: true));
            moreButton.DropDownItems.Add(new ToolStripSeparator());
            moreButton.DropDownItems.Add(L.T("Ui.Settings") + "…", null, (s, a) => EditSettings());
            moreButton.DropDownItems.Add(L.T("Ui.OpenAnnotations"), null, (s, a) => OpenAnnotations());

            loadButton.Click += (s, e) => ExecuteMethod(LoadEnvironment);
            refreshButton.Click += (s, e) => RefreshEnvironment();
            tableBox.SelectedIndexChanged += (s, e) => { if (!updatingSelectors) OnTableChanged(); };
            tableBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { SelectTable(tableBox.Text); e.SuppressKeyPress = true; } };
            messageBox.SelectedIndexChanged += (s, e) => { if (!updatingSelectors) ShowGraph(); };
            solutionBox.SelectedIndexChanged += (s, e) => { if (!updatingSelectors) { RefreshTree(); ShowGraph(); } };
            foreach (var toggle in new[] { restrictButton, disabledButton, microsoftButton })
            {
                var t = toggle;
                var label = t.Text;
                t.Text = "☐ " + label;
                t.CheckedChanged += (s, e) =>
                {
                    t.Text = (t.Checked ? "☑ " : "☐ ") + label;
                    RefreshTree();
                    ShowGraph();
                };
            }
            searchBox.TextChanged += (s, e) => ApplySearch();
            viewButton.Click += (s, e) => { viewChosenByUser = true; SetTableView(!tableView.Visible); };
            helpButton.Click += (s, e) => OpenUrl(HelpUrl);

            severityImages.Images.Add("none", Theme.Dot(Color.Gray, false));
            severityImages.Images.Add(Severity.Info.ToString(), Theme.Dot(Color.FromArgb(91, 107, 124)));
            severityImages.Images.Add(Severity.Medium.ToString(), Theme.Dot(Color.FromArgb(212, 161, 6)));
            severityImages.Images.Add(Severity.High.ToString(), Theme.Dot(Color.FromArgb(232, 89, 12)));
            severityImages.Images.Add(Severity.Critical.ToString(), Theme.Dot(Color.FromArgb(198, 40, 40)));
            navigation.ImageList = severityImages;
            navigation.AfterSelect += (s, e) => { if (!updatingSelectors) OnNavigation(e.Node); };

            timeline.NodeSelected += (s, n) => ShowDetails(n);
            timeline.NodeActivated += (s, n) => { ShowDetails(n); details.Focus(); };
            tableView.SelectionChanged += (s, e) =>
            {
                if (tableView.CurrentRow?.DataBoundItem is TableRow row) ShowDetails(row.Node);
            };

            details.OpenInMakerRequested += (s, e) => OpenInMaker(details.Node);
            details.OpenInPluginRegistrationRequested += (s, e) => OpenInPluginRegistration(details.Node);
            details.DeclareWritesRequested += (s, e) => DeclareWrites(details.Node);
            details.SearchAssemblyRequested += (s, e) => SearchAssembly(details.Node);
            details.CopySummaryRequested += (s, e) => CopySummary(details.Node);

            alertsGrid.AlertActivated += (s, a) => SelectNode(a.NodeKeys.FirstOrDefault());
            alertsGrid.IgnoreToggled += (s, a) => ToggleIgnore(a);
            simulationPanel.SimulateRequested += (s, r) => Simulate(r);
            simulationPanel.AssumeUnknownWrites = settings.AssumeUnknownWrites;
            simulationPanel.AssumeUnknownWritesChanged += (s, e) =>
            {
                settings.AssumeUnknownWrites = simulationPanel.AssumeUnknownWrites;
                SaveSettings();
            };
            details.DeclareActivityWritesRequested += (s, activity) =>
            {
                if (details.Node != null)
                    DeclareWrites(new EventNode { Kind = EventKind.PluginStep, Entity = details.Node.Entity, TypeName = activity }, details.Node.Key);
            };
            simulationPanel.Cleared += (s, e) => ClearSimulation();
            simulationPanel.ItemActivated += (s, i) => SelectNode(i.NodeKey);
            traceLogPanel.LoadRequested += (s, e) => ExecuteMethod(LoadTraceLog);

            // Layout: navigation | timeline | details, tabs at the bottom.
            leftSplit.Panel1.Controls.Add(navigation);
            leftSplit.Panel2.Controls.Add(rightSplit);
            rightSplit.Panel1.Controls.Add(timeline);
            rightSplit.Panel1.Controls.Add(tableView);
            rightSplit.Panel2.Controls.Add(details);
            mainSplit.Panel1.Controls.Add(leftSplit);
            mainSplit.Panel2.Controls.Add(tabs);

            alertsTab = Tab(L.T("Export.Alerts"), alertsGrid);
            Tab(L.T("Export.Simulation"), simulationPanel);
            Tab(L.T("Ui.ObservedMode"), traceLogPanel);
            Tab(L.T("Ui.FormScripts"), scriptsGrid);
            Tab(L.T("Ui.Journal"), journal);

            Controls.Add(mainSplit);
            Controls.Add(warningBar);
            Controls.Add(toolbar);
            ResumeLayout();
        }

        private TabPage Tab(string text, Control content)
        {
            var page = new TabPage(text);
            page.Controls.Add(content);
            tabs.TabPages.Add(page);
            return page;
        }

        private void OnLoad(object sender, EventArgs e)
        {
            ApplyTheme();
            try
            {
                mainSplit.SplitterDistance = Math.Max(200, Height * 62 / 100);
                leftSplit.SplitterDistance = 220;
                rightSplit.SplitterDistance = Math.Max(300, rightSplit.Width - 340);
            }
            catch (InvalidOperationException)
            {
                // control too small at load time
            }
            UpdateCommands();
            if (Service != null) RestoreFromCache();
        }

        private void ApplyTheme()
        {
            theme = Theme.For(this);
            navigation.BackColor = theme.Surface;
            navigation.ForeColor = theme.Text;
            journal.BackColor = theme.Surface;
            journal.ForeColor = theme.Text;
            theme.Apply(tableView);
            theme.Apply(scriptsGrid);
            details.ApplyTheme(theme);
            alertsGrid.ApplyTheme(theme);
            simulationPanel.ApplyTheme(theme);
            traceLogPanel.ApplyTheme(theme);
            timeline.BackColor = theme.Background;
            warningBar.BackColor = theme.Dark ? Color.FromArgb(77, 61, 0) : Color.FromArgb(255, 243, 205);
            warningBar.ForeColor = theme.Text;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.F:
                    searchBox.Focus();
                    searchBox.SelectAll();
                    return true;
                case Keys.F5:
                    RefreshEnvironment();
                    return true;
                case Keys.Control | Keys.E:
                    exportButton.ShowDropDown();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ------------------------------------------------------------------ connection and loading

        public override void UpdateConnection(IOrganizationService newService, ConnectionDetail detail, string actionName, object parameter)
        {
            base.UpdateConnection(newService, detail, actionName, parameter);
            context = null;
            snapshot = null;
            graph = null;
            ShowEmpty();
            if (IsHandleCreated) RestoreFromCache();
        }

        private Guid ConnectionKey => ConnectionDetail?.ConnectionId ?? Guid.Empty;

        private void RestoreFromCache()
        {
            if (Cache.TryGetValue(ConnectionKey, out var cached)) ApplySnapshot(cached, offline: false);
            else SetWarning(L.T("Ui.ClickLoad"));
        }

        private ReadContext Context()
        {
            if (context != null) return context;
            var detail = ConnectionDetail;
            context = new ReadContext(Service, () =>
            {
                try { return (IOrganizationService)detail.GetCrmServiceClient(true) ?? Service; }
                catch (Exception) { return Service; }
            });
            return context;
        }

        private void RefreshEnvironment()
        {
            if (Service == null) return;
            Cache.Remove(ConnectionKey);
            context = null;
            ExecuteMethod(LoadEnvironment);
        }

        private void LoadEnvironment()
        {
            var ctx = Context();
            WorkAsync(new WorkAsyncInfo
            {
                Message = L.T("Ui.Loading"),
                IsCancelable = true,
                Work = (worker, args) =>
                {
                    using (var cts = new CancellationTokenSource())
                    using (new System.Threading.Timer(_ => { if (worker.CancellationPending) cts.Cancel(); }, null, 200, 200))
                    {
                        var result = new EnvironmentLoader().LoadEnvironment(ctx, settings, annotations, new SyncProgress<LoadProgress>(p => worker.ReportProgress(p.Percent, p.Message)), cts.Token);
                        args.Result = result;
                    }
                },
                ProgressChanged = e => SetWorkingMessage($"{L.T("Ui.Loading")} {e.UserState} ({e.ProgressPercentage} %)"),
                PostWorkCallBack = e =>
                {
                    RefreshJournal();
                    if (e.Cancelled || e.Error is OperationCanceledException || (e.Error?.InnerException is OperationCanceledException))
                    {
                        SetWarning(L.T("Ui.Cancelled"));
                        return;
                    }
                    if (e.Error != null)
                    {
                        ShowErrorDialog(e.Error, L.T("Ui.Load"));
                        return;
                    }
                    var loaded = (EnvironmentSnapshot)e.Result;
                    loaded.EnvironmentName = string.IsNullOrEmpty(ConnectionDetail?.ConnectionName) ? loaded.EnvironmentName : ConnectionDetail.ConnectionName;
                    loaded.EnvironmentUrl = ConnectionDetail?.WebApplicationUrl ?? loaded.EnvironmentUrl;
                    Cache[ConnectionKey] = loaded;
                    ApplySnapshot(loaded, offline: false);
                }
            });
        }

        private void ApplySnapshot(EnvironmentSnapshot value, bool offline)
        {
            snapshot = value;
            if (offline) context = null;
            graph = null;
            ClearSimulation();

            updatingSelectors = true;
            var withNodes = new HashSet<string>(snapshot.Nodes.Select(n => n.Entity), StringComparer.OrdinalIgnoreCase);
            var tables = snapshot.Entities.Select(e => e.LogicalName).Union(withNodes, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(e => withNodes.Contains(e)).ThenBy(e => e).ToArray();
            tableBox.Items.Clear();
            tableBox.Items.AddRange(tables.Cast<object>().ToArray());
            solutionBox.Items.Clear();
            solutionBox.Items.Add(L.T("Ui.AllSolutions"));
            solutionBox.Items.AddRange(snapshot.Solutions.Cast<object>().ToArray());
            solutionBox.SelectedIndex = 0;
            updatingSelectors = false;

            var warnings = new List<string>();
            if (offline) warnings.Add(string.Format(L.T("Ui.OfflineSnapshot"), snapshot.EnvironmentName, snapshot.LoadedOn));
            if (!snapshot.IsSystemAdministrator) warnings.Add(L.T("Warning.NotAdmin"));
            warnings.AddRange(snapshot.Warnings.Where(w => w != L.T("Warning.NotAdmin")).Take(3));
            if (snapshot.Warnings.Count > 3) warnings.Add(string.Format(L.T("Ui.MoreWarnings"), snapshot.Warnings.Count - 3));
            SetWarning(string.Join(Environment.NewLine, warnings));

            RefreshTree();
            RefreshJournal();
            UpdateCommands();

            string[] last = null;
            if (settings.LastSelection.TryGetValue(snapshot.OrganizationId, out var remembered)) last = remembered;
            var firstTable = last?[0] ?? withNodes.Where(e => e != "*" && e != "none").OrderBy(e => e).FirstOrDefault();
            if (firstTable != null) SelectTable(firstTable, last?.Length > 1 ? last[1] : null);
        }

        private void UpdateCommands()
        {
            var connected = Service != null;
            var hasData = snapshot != null;
            refreshButton.Enabled = connected;
            exportButton.Enabled = hasData;
            tableBox.Enabled = messageBox.Enabled = solutionBox.Enabled = hasData;
            traceLogPanel.Enabled = connected;
        }

        // ------------------------------------------------------------------ navigation

        private PipelineQuery Filters(bool forDisplay = false) => new PipelineQuery
        {
            // Rules always see disabled elements (A15); the timeline hides them unless requested.
            IncludeDisabled = !forDisplay || disabledButton.Checked,
            IncludeMicrosoft = microsoftButton.Checked,
            SolutionId = (solutionBox.SelectedItem as SolutionInfo)?.Id,
            RestrictToSolution = restrictButton.Checked && solutionBox.SelectedItem is SolutionInfo,
            IncludeInformational = true,
            IncludeClientScripts = true
        };

        /// <summary>Left column: tables → messages with at least one element, count and highest severity.</summary>
        /// <remarks>
        /// With the Microsoft steps of a large environment this means thousands of graphs: they are computed in the
        /// background (the timeline stays usable meanwhile) and kept per filter combination.
        /// </remarks>
        /// <param name="invalidate">The alerts or the elements changed: computed trees are obsolete.</param>
        private void RefreshTree(bool invalidate = false)
        {
            treeCancel?.Cancel();
            if (snapshot == null) return;
            if (invalidate || !ReferenceEquals(treeSnapshot, snapshot))
            {
                treeCache.Clear();
                treeSnapshot = snapshot;
            }
            var filters = Filters();
            var display = Filters(true);
            var key = $"{display.IncludeDisabled}|{filters.IncludeMicrosoft}|{filters.RestrictToSolution}|{filters.SolutionId}";
            if (treeCache.TryGetValue(key, out var cached))
            {
                FillTree(cached);
                return;
            }

            navigation.BeginUpdate();
            navigation.Nodes.Clear();
            navigation.Nodes.Add(new TreeNode(L.T("Ui.ComputingTree")) { ImageKey = "none", SelectedImageKey = "none" });
            navigation.EndUpdate();

            var cancel = treeCancel = new CancellationTokenSource();
            var current = snapshot;
            var currentSettings = settings;
            Task.Run(() => NavigationSummary.Build(current, builder, ruleEngine, currentSettings, filters, display, cancel.Token), cancel.Token)
                .ContinueWith(t =>
                {
                    if (cancel.IsCancellationRequested || IsDisposed || !ReferenceEquals(current, snapshot)) return;
                    if (t.IsFaulted)
                    {
                        navigation.Nodes.Clear();
                        navigation.Nodes.Add(new TreeNode(t.Exception.GetBaseException().Message));
                        return;
                    }
                    treeCache[key] = t.Result;
                    FillTree(t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void FillTree(List<NavigationTable> tables)
        {
            treeSeverity = new Dictionary<string, Severity?>();
            navigation.BeginUpdate();
            navigation.Nodes.Clear();
            foreach (var table in tables)
            {
                var tableNode = new TreeNode($"{(table.Entity == "*" ? L.T("Ui.AllTables") : DisplayName(table.Entity))} ({table.Total})") { Tag = table.Entity };
                foreach (var m in table.Messages)
                {
                    treeSeverity[$"{table.Entity}|{m.Message}"] = m.MaxSeverity;
                    var key = m.MaxSeverity?.ToString() ?? "none";
                    tableNode.Nodes.Add(new TreeNode($"{m.Message} ({m.Count})") { Tag = $"{table.Entity}|{m.Message}", ImageKey = key, SelectedImageKey = key });
                }
                var tableMax = table.MaxSeverity;
                tableNode.ImageKey = tableNode.SelectedImageKey = tableMax?.ToString() ?? "none";
                tableNode.ToolTipText = tableMax.HasValue ? $"{L.T("Col.Severity")}: {L.Severity(tableMax.Value)}" : null;
                navigation.Nodes.Add(tableNode);
            }
            navigation.EndUpdate();
            if (graph != null) SelectTreeNode(graph.Entity, graph.Message);
        }

        private string DisplayName(string entity)
        {
            var info = snapshot?.Entity(entity);
            return info?.DisplayName == null ? entity : $"{info.DisplayName} ({entity})";
        }

        private void OnNavigation(TreeNode node)
        {
            if (node?.Tag is string tag && tag.Contains("|"))
            {
                var parts = tag.Split('|');
                SelectTable(parts[0], parts[1]);
            }
            else if (node?.Tag is string entity)
            {
                SelectTable(entity);
            }
        }

        private void SelectTable(string entity, string message = null)
        {
            if (snapshot == null || string.IsNullOrWhiteSpace(entity)) return;
            entity = entity.Trim();
            var index = tableBox.Items.Cast<string>().ToList().FindIndex(t => string.Equals(t, entity, StringComparison.OrdinalIgnoreCase));
            updatingSelectors = true;
            if (index >= 0) tableBox.SelectedIndex = index;
            else tableBox.Text = entity;
            FillMessages(entity, message);
            updatingSelectors = false;
            ShowGraph();
        }

        private void OnTableChanged()
        {
            updatingSelectors = true;
            FillMessages(CurrentEntity, null);
            updatingSelectors = false;
            ShowGraph();
        }

        private string CurrentEntity => (tableBox.SelectedItem as string) ?? tableBox.Text?.Trim();
        private string CurrentMessage => messageBox.SelectedItem as string;

        private void FillMessages(string entity, string preferred)
        {
            var messages = snapshot.MessagesOf(entity).ToList();
            foreach (var m in new[] { "Create", "Update", "Delete", "Assign", "SetState" })
                if (!messages.Contains(m, StringComparer.OrdinalIgnoreCase) && entity != "*") messages.Add(m);
            messages = messages.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(EnvironmentSnapshot.MessageOrder).ToList();
            var previous = preferred ?? CurrentMessage ?? "Update";
            messageBox.Items.Clear();
            messageBox.Items.AddRange(messages.Cast<object>().ToArray());
            var i = messages.FindIndex(m => string.Equals(m, previous, StringComparison.OrdinalIgnoreCase));
            if (i < 0) i = messages.FindIndex(m => m == "Update");
            messageBox.SelectedIndex = messages.Count == 0 ? -1 : Math.Max(0, i);
        }

        // ------------------------------------------------------------------ timeline

        private void ShowGraph()
        {
            var entity = CurrentEntity;
            var message = CurrentMessage;
            if (snapshot == null || string.IsNullOrEmpty(entity) || string.IsNullOrEmpty(message))
            {
                ShowEmpty();
                return;
            }

            // Columns of the table (simulation, calculated columns) are loaded once in the background.
            if (snapshot.Metadata != null && Service != null && !snapshot.HasColumns(entity) && entity != "*")
            {
                WorkAsync(new WorkAsyncInfo
                {
                    Message = string.Format(L.T("Ui.LoadingColumns"), entity),
                    Work = (w, a) => snapshot.ColumnsOf(entity),
                    PostWorkCallBack = a => { RefreshJournal(); ShowGraph(); }
                });
                return;
            }

            graph = builder.BuildGraph(snapshot, entity, message, Filters());
            alerts = ruleEngine.Evaluate(graph, settings);
            simulation = null;
            simulationAlerts.Clear();

            timeline.ShowDisabled = disabledButton.Checked;
            timeline.SetData(graph, alerts);
            BindTableView();
            alertsGrid.SetAlerts(alerts);
            alertsTab.Text = $"{L.T("Export.Alerts")} ({alerts.Count(a => !a.IsIgnored)})";
            simulationPanel.SetColumns(graph.Columns);
            BindScripts();
            ShowDetails(timeline.SelectedNode);
            ApplySearch();

            if (!viewChosenByUser) SetTableView(graph.ServerNodes.Count() > 30);

            settings.LastSelection[snapshot.OrganizationId] = new[] { entity, message };
            SaveSettings();
            SelectTreeNode(entity, message);
        }

        private void ShowEmpty()
        {
            graph = null;
            alerts = new List<Alert>();
            timeline.SetData(null, null);
            tableView.DataSource = null;
            alertsGrid.SetAlerts(alerts);
            details.ShowNode(null, null, null);
            simulationPanel.SetColumns(null);
            scriptsGrid.DataSource = null;
            navigation.Nodes.Clear();
            UpdateCommands();
        }

        private void SelectTreeNode(string entity, string message)
        {
            foreach (TreeNode table in navigation.Nodes)
                foreach (TreeNode m in table.Nodes)
                    if (string.Equals((string)m.Tag, $"{entity}|{message}", StringComparison.OrdinalIgnoreCase) && navigation.SelectedNode != m)
                    {
                        updatingSelectors = true;
                        navigation.SelectedNode = m;
                        updatingSelectors = false;
                        return;
                    }
        }

        private IEnumerable<Alert> AllAlerts => alerts.Concat(simulationAlerts);

        private void ShowDetails(EventNode node) => details.ShowNode(node, graph, AllAlerts);

        private void SelectNode(string key)
        {
            if (key == null || graph == null) return;
            var node = graph.Find(key);
            if (node == null) return;
            if (node.State == NodeState.Disabled && !disabledButton.Checked) disabledButton.Checked = true;
            timeline.Select(key);
            foreach (DataGridViewRow row in tableView.Rows)
                if (row.DataBoundItem is TableRow r && r.Node.Key == key)
                {
                    row.Selected = true;
                    tableView.CurrentCell = row.Cells[0];
                }
            ShowDetails(node);
        }

        private void SetTableView(bool table)
        {
            tableView.Visible = table;
            timeline.Visible = !table;
            viewButton.Text = table ? L.T("Ui.TimelineView") : L.T("Ui.TableView");
        }

        private void BindTableView()
        {
            var severity = RuleEngine.MaxSeverityByNode(AllAlerts);
            var display = Filters(true);
            tableView.DataSource = new SortableBindingList<TableRow>(graph.Nodes
                .Where(n => n.Mode != ExecutionMode.Client && EventGraphBuilder.IsVisible(n, display))
                .Select((n, i) => new TableRow(n, i + 1, severity.TryGetValue(n.Key, out var s) ? (Severity?)s : null)).ToList());
            if (tableView.Columns.Contains(nameof(TableRow.Node))) tableView.Columns[nameof(TableRow.Node)].Visible = false;
        }

        private void BindScripts()
        {
            scriptsGrid.DataSource = graph.Nodes.Where(n => n.Mode == ExecutionMode.Client).Select(n => new
            {
                Event = n.ClientEvent,
                Type = n.KindLabel,
                Function = n.Name,
                Library = n.TypeName,
                Detail = n.Detail,
                State = L.State(n.State)
            }).ToList();
        }

        private void ApplySearch()
        {
            timeline.SetSearch(searchBox.Text);
            var text = searchBox.Text.Trim();
            foreach (DataGridViewRow row in tableView.Rows)
                if (row.DataBoundItem is TableRow r)
                    row.DefaultCellStyle.BackColor = text.Length > 0 && (r.Name?.IndexOf(text, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                        ? theme?.Highlight ?? Color.Yellow : theme?.Surface ?? Color.White;
        }

        // ------------------------------------------------------------------ alerts and simulation

        private void ToggleIgnore(Alert alert)
        {
            if (graph == null) return;
            if (alert.IsIgnored) settings.Unignore(graph.OrganizationId, alert.IgnoreKey);
            else settings.Ignore(graph.OrganizationId, alert.IgnoreKey);
            SaveSettings();
            var selected = timeline.SelectedNode?.Key;
            ShowGraph();
            RefreshTree(true);
            if (selected != null) SelectNode(selected);
        }

        private void Simulate(SimulationRequest request)
        {
            if (graph == null) return;
            if (request.ChangedColumns.Count == 0 && !request.CallerSendsAllColumns
                && (graph.Message == "Update"))
            {
                MessageBox.Show(this, L.T("Ui.TickColumns"), L.T("Export.Simulation"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            request.Entity = graph.Entity;
            request.Message = graph.Message;
            request.MaxWaves = settings.MaxSimulationWaves;

            // The simulation ignores the display filters: Microsoft elements and elements outside the selected solution run too.
            var full = new PipelineQuery { IncludeDisabled = true, IncludeMicrosoft = true, IncludeInformational = true, IncludeClientScripts = false };
            var graphs = new Dictionary<string, EventGraph>(StringComparer.OrdinalIgnoreCase);
            EventGraph Provider(string e, string m)
            {
                var key = e + "|" + m;
                if (!graphs.TryGetValue(key, out var g)) graphs[key] = g = builder.BuildGraph(snapshot, e, m, full);
                return g;
            }
            var connected = Service != null && snapshot.Metadata != null;
            var engine = new SimulationEngine(Provider, e => snapshot.RelationshipsOf(e, allowNetwork: connected));
            var fullGraph = Provider(graph.Entity, graph.Message);
            WorkAsync(new WorkAsyncInfo
            {
                Message = L.T("Ui.Simulating"),
                // Relationship metadata of the tables reached may be loaded: run in the background.
                Work = (w, a) => a.Result = engine.Simulate(request),
                PostWorkCallBack = a =>
                {
                    RefreshJournal();
                    if (a.Error != null) { ShowErrorDialog(a.Error, L.T("Export.Simulation")); return; }
                    ShowSimulation((SimulationResult)a.Result, fullGraph);
                }
            });
        }

        private void ShowSimulation(SimulationResult result, EventGraph fullGraph)
        {
            simulation = result;
            simulationAlerts = ruleEngine.EvaluateSimulation(simulation, fullGraph, settings);
            simulationPanel.ShowResult(simulation);
            timeline.SetSimulation(simulation);
            timeline.SetAlerts(AllAlerts);
            alertsGrid.SetAlerts(AllAlerts);
            alertsTab.Text = $"{L.T("Export.Alerts")} ({AllAlerts.Count(a => !a.IsIgnored)})";
        }

        private void ClearSimulation()
        {
            simulation = null;
            simulationAlerts = new List<Alert>();
            timeline.SetSimulation(null);
            timeline.SetAlerts(alerts);
            alertsGrid.SetAlerts(alerts);
        }

        // ------------------------------------------------------------------ observed mode

        private void LoadTraceLog()
        {
            var ctx = Context();
            var entity = traceLogPanel.CurrentOnly ? graph?.Entity : null;
            var message = traceLogPanel.CurrentOnly ? graph?.Message : null;
            var since = DateTime.UtcNow.AddHours(-traceLogPanel.Hours);
            WorkAsync(new WorkAsyncInfo
            {
                Message = L.T("Ui.LoadingTraceLog"),
                Work = (w, a) => a.Result = new TraceLogReader().Read(ctx, entity == "*" ? null : entity, message, since, 5000, CancellationToken.None),
                PostWorkCallBack = a =>
                {
                    RefreshJournal();
                    if (a.Error != null)
                    {
                        ShowErrorDialog(a.Error, L.T("Ui.ObservedMode"));
                        return;
                    }
                    traceLogPanel.ShowOperations((List<ObservedOperation>)a.Result);
                }
            });
        }

        // ------------------------------------------------------------------ exports

        private EventGraph ExportGraph()
        {
            if (graph == null) return null;
            // Exports follow the display filters (disabled elements only when shown).
            var display = Filters(true);
            return graph.WithNodes(graph.Nodes.Where(n => EventGraphBuilder.IsVisible(n, display)));
        }

        private void ExportCurrent(IExporter exporter)
        {
            var g = ExportGraph();
            if (g == null) return;
            var visibleAlerts = AllAlerts.ToList();
            if (exporter.Format == "txt")
            {
                var selection = timeline.SelectedNode == null ? null : new[] { timeline.SelectedNode.Key };
                Clipboard.SetText(TextSummaryExporter.Build(g, visibleAlerts, simulation, selection));
                SetWarning(L.T("Ui.Copied"));
                return;
            }
            using (var dlg = new SaveFileDialog
            {
                FileName = $"{g.Entity}_{g.Message}{exporter.FileExtension}",
                Filter = $"{exporter.DisplayName}|*{exporter.FileExtension}"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var fs = File.Create(dlg.FileName)) exporter.Export(g, visibleAlerts, simulation, fs);
                    if (MessageBox.Show(this, L.T("Ui.ExportDone"), exporter.DisplayName, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        OpenUrl(dlg.FileName);
                }
                catch (Exception ex)
                {
                    ShowErrorDialog(ex, exporter.DisplayName);
                }
            }
        }

        private void CopySummary(EventNode node)
        {
            if (graph == null) return;
            Clipboard.SetText(TextSummaryExporter.Build(graph, AllAlerts.ToList(), null, node == null ? null : new[] { node.Key }));
            SetWarning(L.T("Ui.Copied"));
        }

        private void ExportMultiple()
        {
            if (snapshot == null) return;
            var entities = snapshot.TablesWithMessages(n => true).Select(t => t.Entity).ToList();
            using (var form = new MultiExportForm(snapshot, entities, CurrentEntity))
            {
                if (form.ShowDialog(this) != DialogResult.OK || form.Entities.Count == 0) return;
                var exporter = form.Exporter;
                var folder = form.Folder;
                var list = form.Entities;
                var filters = Filters(true);
                WorkAsync(new WorkAsyncInfo
                {
                    Message = L.T("Ui.Exporting"),
                    Work = (w, a) => a.Result = new MultiTableExporter().Export(snapshot, list, filters, settings, exporter, folder,
                        new SyncProgress<int>(p => w.ReportProgress(p)), CancellationToken.None),
                    ProgressChanged = e => SetWorkingMessage($"{L.T("Ui.Exporting")} {e.ProgressPercentage} %"),
                    PostWorkCallBack = a =>
                    {
                        if (a.Error != null) { ShowErrorDialog(a.Error, L.T("Ui.MultiExport")); return; }
                        OpenUrl(folder);
                    }
                });
            }
        }

        private void SaveSnapshot()
        {
            if (snapshot == null) return;
            using (var dlg = new SaveFileDialog { FileName = $"{Safe(snapshot.EnvironmentName)}_{DateTime.Now:yyyyMMdd}.json", Filter = "JSON|*.json" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                using (var fs = File.Create(dlg.FileName)) JsonExporter.Write(new PipelineDocument { Snapshot = snapshot }, fs);
            }
        }

        private void OpenSnapshot()
        {
            using (var dlg = new OpenFileDialog { Filter = "Event Pipeline Inspector JSON|*.json" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var doc = JsonExporter.Read(File.ReadAllText(dlg.FileName));
                    var loaded = doc.Snapshot ?? new EnvironmentSnapshot
                    {
                        EnvironmentName = doc.Graphs.FirstOrDefault()?.EnvironmentName,
                        OrganizationId = doc.Graphs.FirstOrDefault()?.OrganizationId ?? Guid.Empty,
                        IsSystemAdministrator = true,
                        Nodes = doc.Graphs.SelectMany(g => g.Nodes).Where(n => n.ViaMessage == null && n.Mode != ExecutionMode.Informational)
                                   .GroupBy(n => n.Key).Select(g => g.First()).ToList()
                    };
                    foreach (var g in doc.Graphs.Where(g => g.Columns.Count > 0)) loaded.Columns[g.Entity] = g.Columns;
                    ApplySnapshot(loaded, offline: true);
                }
                catch (Exception ex)
                {
                    ShowErrorDialog(ex, L.T("Ui.OpenSnapshot"));
                }
            }
        }

        private void Compare()
        {
            using (var form = new CompareForm(snapshot == null ? null : (Func<PipelineDocument>)(() => new PipelineDocument { Snapshot = snapshot })))
                form.ShowDialog(this);
        }

        // ------------------------------------------------------------------ element actions

        private void OpenInMaker(EventNode node)
        {
            if (node == null || snapshot == null) return;
            var id = node.WorkflowId ?? node.Id;
            string url;
            if (node.Kind == EventKind.CloudFlow && !string.IsNullOrEmpty(snapshot.EnvironmentId) && node.WorkflowId.HasValue)
                url = $"https://make.powerautomate.com/environments/{snapshot.EnvironmentId}/flows/{id}/details";
            else if (node.Kind == EventKind.CloudFlow && !string.IsNullOrEmpty(snapshot.EnvironmentId))
                url = $"https://make.powerautomate.com/environments/{snapshot.EnvironmentId}/flows";
            else
                url = $"{(snapshot.EnvironmentUrl ?? ConnectionDetail?.WebApplicationUrl)?.TrimEnd('/')}/sfa/workflow/edit.aspx?id={{{id}}}";
            OpenUrl(url);
        }

        private void OpenInPluginRegistration(EventNode node)
        {
            if (node == null) return;
            try
            {
                OnOutgoingMessage?.Invoke(this, new MessageBusEventArgs("Plugin Registration", false) { TargetArgument = node.Id });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, L.T("Ui.PrtMissing") + Environment.NewLine + ex.Message, "Plugin Registration", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public void OnIncomingMessage(MessageBusEventArgs message)
        {
            // Another tool can open a table: TargetArgument = "account" or "account|Update".
            if (message.TargetArgument is string target && snapshot != null)
            {
                var parts = target.Split('|');
                SelectTable(parts[0], parts.Length > 1 ? parts[1] : null);
            }
        }

        private void DeclareWrites(EventNode node, string selectKey = null)
        {
            if (node?.TypeName == null || snapshot == null) return;
            annotations.TryGetValue(node.TypeName, out var existing);
            using (var form = new AnnotationForm(node, snapshot.CachedColumnsOf(node.Entity), existing))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                annotations[node.TypeName] = form.Result();
                annotations.Save(AnnotationsPath);
                PluginWritesResolver.ApplyAnnotations(snapshot.Nodes, annotations);
                var key = selectKey ?? node.Key;
                ShowGraph();
                RefreshTree();
                SelectNode(key);
            }
        }

        private void SearchAssembly(EventNode node)
        {
            if (node?.AssemblyId == null || Service == null) return;
            var text = Prompt(L.T("Ui.SearchAssembly"), L.T("Ui.SearchAssemblyPrompt"), CurrentEntity);
            if (string.IsNullOrWhiteSpace(text)) return;
            var ctx = Context();
            WorkAsync(new WorkAsyncInfo
            {
                Message = L.T("Ui.SearchAssembly"),
                Work = (w, a) => a.Result = AssemblyWritesScanner.SearchLiterals(ctx, node.AssemblyId.Value, node.AssemblyName, text, CancellationToken.None),
                PostWorkCallBack = a =>
                {
                    RefreshJournal();
                    if (a.Error != null) { ShowErrorDialog(a.Error, L.T("Ui.SearchAssembly")); return; }
                    var result = (Dictionary<string, List<string>>)a.Result;
                    var sb = new StringBuilder();
                    foreach (var kv in result.OrderBy(k => k.Key))
                        sb.AppendLine($"{kv.Key}: {string.Join(", ", kv.Value.Take(20))}");
                    MessageBox.Show(this, sb.Length == 0 ? L.T("Ui.NothingFound") : sb.ToString(), $"{node.AssemblyName} – \"{text}\"", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            });
        }

        // ------------------------------------------------------------------ settings and helpers

        private void EditSettings()
        {
            var language = settings.Language;
            var prefixes = string.Join(",", settings.IgnoredPrefixes);
            using (var form = new SettingsForm(settings, Path.Combine(SettingsFolder, "annotations.json")))
            {
                if (form.ShowDialog(this) != DialogResult.OK)
                {
                    settings = RuleSettings.Load(SettingsPath);
                    return;
                }
            }
            SaveSettings();
            annotations = PluginAnnotations.Load(AnnotationsPath);
            if (snapshot != null)
            {
                PluginWritesResolver.ApplyAnnotations(snapshot.Nodes, annotations);
                EventGraphBuilder.ApplyMicrosoftFlag(snapshot.Nodes, settings);
                RefreshTree(true);
                ShowGraph();
            }
            if (language != settings.Language)
                MessageBox.Show(this, L.T("Ui.RestartForLanguage"), L.T("Ui.Settings"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            else if (prefixes != string.Join(",", settings.IgnoredPrefixes) && Service != null)
                MessageBox.Show(this, L.T("Ui.RefreshForPrefixes"), L.T("Ui.Settings"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenAnnotations()
        {
            if (!File.Exists(AnnotationsPath)) annotations.Save(AnnotationsPath);
            OpenUrl(AnnotationsPath);
        }

        private void SaveSettings()
        {
            try { settings.Save(SettingsPath); }
            catch (Exception ex) { LogWarning("Settings not saved: {0}", ex.Message); }
        }

        private void SetWarning(string text)
        {
            warningBar.Text = text;
            warningBar.Visible = !string.IsNullOrWhiteSpace(text);
            if (!warningBar.Visible) return;
            var lines = text.Split('\n').Length;
            warningBar.Height = Math.Min(110, lines * (Font.Height + 2) + 10);
        }

        private void RefreshJournal()
        {
            var entries = (context?.Log.ToList() ?? snapshot?.Log ?? new List<QueryLogEntry>()).Select(e => e.ToString()).ToList();
            if (snapshot != null) entries.AddRange(snapshot.Warnings.Select(w => "⚠ " + w));
            journal.BeginUpdate();
            journal.Items.Clear();
            journal.Items.AddRange(entries.Cast<object>().ToArray());
            journal.EndUpdate();
        }

        private static void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { /* no handler */ }
        }

        private static string Safe(string s) => string.Concat((s ?? "environment").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

        private string Prompt(string title, string label, string value)
        {
            using (var form = new Form { Text = title, Width = 420, Height = 150, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var text = new TextBox { Text = value, Left = 12, Top = 32, Width = 380 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 236, Top = 70, Width = 75 };
                var cancel = new Button { Text = L.T("Ui.Cancel"), DialogResult = DialogResult.Cancel, Left = 317, Top = 70, Width = 75 };
                form.Controls.AddRange(new Control[] { new Label { Text = label, Left = 12, Top = 10, AutoSize = true }, text, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                return form.ShowDialog(this) == DialogResult.OK ? text.Text : null;
            }
        }

        /// <summary>Row of the "Table" view (sortable DataGridView).</summary>
        private class TableRow
        {
            public TableRow(EventNode n, int order, Severity? severity)
            {
                Node = n;
                Order = order;
                Severity = severity.HasValue ? L.Severity(severity.Value) : "";
            }

            [Browsable(false)] public EventNode Node { get; }
            [DisplayName("#")] public int Order { get; }
            public string Stage => Stages.Name(Node.Stage);
            public int Rank => Node.Rank;
            public string Type => Node.KindLabel;
            public string Name => Node.Name;
            public string Mode => Node.Mode.ToString();
            public string Filter => ExportHelper.Filter(Node);
            public string RunAs => Node.RunAs;
            public string Writes => ExportHelper.Writes(Node);
            public string State => L.State(Node.State);
            public string Severity { get; }
            public string Duration => ExportHelper.Duration(Node);
            public string Solutions => string.Join(", ", Node.Solutions);
        }
    }

    /// <summary>IProgress that reports synchronously on the worker thread (BackgroundWorker marshals to the UI).</summary>
    internal class SyncProgress<T> : IProgress<T>
    {
        private readonly Action<T> action;
        public SyncProgress(Action<T> action) { this.action = action; }
        public void Report(T value)
        {
            try { action(value); }
            catch (InvalidOperationException) { /* worker finished */ }
        }
    }
}

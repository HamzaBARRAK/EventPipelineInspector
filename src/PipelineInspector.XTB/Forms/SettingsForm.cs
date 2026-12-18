using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PipelineInspector.Core.Rules;
using PipelineInspector.Core.Settings;
using L = PipelineInspector.Core.Localization.L;

namespace PipelineInspector.XTB.Forms
{
    /// <summary>settings.json editor: thresholds, ignored prefixes, disabled rules, options.</summary>
    public class SettingsForm : Form
    {
        private readonly RuleSettings settings;
        private readonly NumericUpDown slow = new NumericUpDown { Minimum = 100, Maximum = 120000, Increment = 100, Width = 90 };
        private readonly NumericUpDown failure = new NumericUpDown { Minimum = 0, Maximum = 100, DecimalPlaces = 1, Width = 90 };
        private readonly NumericUpDown minExec = new NumericUpDown { Minimum = 0, Maximum = 1000000, Width = 90 };
        private readonly NumericUpDown waves = new NumericUpDown { Minimum = 1, Maximum = 16, Width = 90 };
        private readonly TextBox prefixes = new TextBox { Width = 320 };
        private readonly CheckedListBox rules = new CheckedListBox { Width = 420, Height = 220, CheckOnClick = true };
        private readonly CheckBox scan = new CheckBox { AutoSize = true };
        private readonly CheckBox layers = new CheckBox { AutoSize = true };
        private readonly TextBox annotations = new TextBox { Width = 320 };
        private readonly ComboBox language = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };

        public SettingsForm(RuleSettings settings, string defaultAnnotationsPath)
        {
            this.settings = settings;
            Text = "Pipeline Inspector – " + L.T("Ui.Settings");
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            Padding = new Padding(12);

            slow.Value = Math.Min(slow.Maximum, Math.Max(slow.Minimum, settings.SlowPluginThresholdMs));
            failure.Value = (decimal)Math.Round(settings.FailureRateThreshold * 100, 1);
            minExec.Value = settings.MinimumExecutionsForFailureRate;
            waves.Value = Math.Min(16, Math.Max(1, settings.MaxSimulationWaves));
            prefixes.Text = string.Join(", ", settings.IgnoredPrefixes);
            scan.Text = L.T("Ui.ScanAssemblies");
            scan.Checked = settings.ScanAssemblies;
            layers.Text = L.T("Ui.CheckLayers");
            layers.Checked = settings.CheckComponentLayers;
            annotations.Text = string.IsNullOrEmpty(settings.AnnotationsPath) ? defaultAnnotationsPath : settings.AnnotationsPath;
            language.Items.AddRange(new object[] { L.T("Ui.LanguageAuto"), "English", "Français" });
            language.SelectedIndex = settings.Language == "en" ? 1 : settings.Language == "fr" ? 2 : 0;

            foreach (var rule in new RuleEngine().Rules)
            {
                var title = rule is AlertRuleBase b ? b.Title : rule.Code;
                rules.Items.Add($"{rule.Code} – {title} ({L.Severity(rule.DefaultSeverity)})", !settings.IsDisabled(rule.Code));
            }

            var openAnnotations = new Button { Text = L.T("Ui.Open"), AutoSize = true };
            openAnnotations.Click += (s, e) =>
            {
                var path = annotations.Text;
                if (!File.Exists(path)) new PluginAnnotations { ["Contoso.Plugins.Account.CalculateCreditLimit"] = new PluginAnnotation { Writes = { ["account"] = new System.Collections.Generic.List<string> { "creditlimit" } }, Notes = "Example" } }.Save(path);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            };

            var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
            void Row(string label, Control control)
            {
                table.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(0, 6, 12, 0) });
                table.Controls.Add(control);
            }
            Row(L.T("Ui.SlowThreshold"), slow);
            Row(L.T("Ui.FailureThreshold"), failure);
            Row(L.T("Ui.MinExecutions"), minExec);
            Row(L.T("Ui.MaxWaves"), waves);
            Row(L.T("Ui.IgnoredPrefixes"), prefixes);
            Row(L.T("Ui.Rules"), rules);
            Row("", scan);
            Row("", layers);
            var annotationsRow = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
            annotationsRow.Controls.AddRange(new Control[] { annotations, openAnnotations });
            Row(L.T("Ui.AnnotationsFile"), annotationsRow);
            Row(L.T("Ui.Language"), language);

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = L.T("Ui.Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
            var resetIgnored = new Button { Text = L.T("Ui.ResetIgnored"), AutoSize = true };
            resetIgnored.Click += (s, e) => { settings.IgnoredAlerts.Clear(); resetIgnored.Enabled = false; };
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom };
            buttons.Controls.AddRange(new Control[] { cancel, ok, resetIgnored });
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += (s, e) => Save();

            Controls.Add(table);
            Controls.Add(buttons);
        }

        private void Save()
        {
            settings.SlowPluginThresholdMs = (int)slow.Value;
            settings.FailureRateThreshold = (double)failure.Value / 100;
            settings.MinimumExecutionsForFailureRate = (int)minExec.Value;
            settings.MaxSimulationWaves = (int)waves.Value;
            settings.IgnoredPrefixes = prefixes.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            settings.ScanAssemblies = scan.Checked;
            settings.CheckComponentLayers = layers.Checked;
            settings.AnnotationsPath = annotations.Text.Trim();
            settings.Language = language.SelectedIndex == 1 ? "en" : language.SelectedIndex == 2 ? "fr" : null;
            var all = new RuleEngine().Rules;
            settings.DisabledRules = all.Where((r, i) => !rules.GetItemChecked(i)).Select(r => r.Code).ToList();
        }
    }
}

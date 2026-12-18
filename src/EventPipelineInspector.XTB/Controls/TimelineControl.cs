using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EventPipelineInspector.Core.Engine;
using EventPipelineInspector.Core.Export;
using EventPipelineInspector.Core.Model;
using EventPipelineInspector.Core.Rules;
using L = EventPipelineInspector.Core.Localization.L;

namespace EventPipelineInspector.XTB.Controls
{
    /// <summary>
    /// The timeline: one horizontal lane per stage (PreValidation, PreOperation, MainOperation, platform operation, PostOperation),
    /// a "Commit" separator, then the asynchronous lane. One card per element; border color = highest alert severity.
    /// </summary>
    public class TimelineControl : ScrollableControl
    {
        private const int CardWidth = 250;
        private const int CardHeight = 76;
        private const int Gap = 10;
        private const int LaneHeaderHeight = 26;
        private const int Pad = 12;

        private readonly ToolTip tooltip = new ToolTip { InitialDelay = 400, AutoPopDelay = 20000 };
        private readonly List<(Rectangle Bounds, EventNode Node)> cards = new List<(Rectangle, EventNode)>();
        private readonly List<(Rectangle Bounds, string Tip)> zones = new List<(Rectangle, string)>();
        private EventGraph graph;
        private Dictionary<string, Severity> severities = new Dictionary<string, Severity>();
        private HashSet<string> nonDeterministic = new HashSet<string>();
        private SimulationResult simulation;
        private string search;
        private string hoverTip;
        private Theme theme;
        private Font titleFont;
        private Font smallFont;
        private Font laneFont;

        public TimelineControl()
        {
            DoubleBuffered = true;
            AutoScroll = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            TabStop = true;
        }

        public event EventHandler<EventNode> NodeSelected;
        public event EventHandler<EventNode> NodeActivated;

        public EventNode SelectedNode { get; private set; }

        /// <summary>Show disabled elements (greyed).</summary>
        public bool ShowDisabled { get; set; }

        public void SetData(EventGraph value, IEnumerable<Alert> alerts)
        {
            graph = value;
            severities = RuleEngine.MaxSeverityByNode(alerts ?? Enumerable.Empty<Alert>());
            nonDeterministic = value == null ? new HashSet<string>() : PipelineOrderer.NonDeterministicKeys(value.Nodes);
            simulation = null;
            if (SelectedNode != null && value?.Find(SelectedNode.Key) == null) SelectedNode = null;
            Relayout();
        }

        public void SetAlerts(IEnumerable<Alert> alerts)
        {
            severities = RuleEngine.MaxSeverityByNode(alerts ?? Enumerable.Empty<Alert>());
            Invalidate();
        }

        /// <summary>Cards not triggered by the simulation fade out.</summary>
        public void SetSimulation(SimulationResult result)
        {
            simulation = result;
            Invalidate();
        }

        public void SetSearch(string text)
        {
            search = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            var first = search == null ? default : cards.FirstOrDefault(c => Matches(c.Node));
            if (first.Node != null) EnsureVisible(first.Bounds);
            Invalidate();
        }

        public void Select(string nodeKey)
        {
            var card = cards.FirstOrDefault(c => c.Node.Key == nodeKey);
            if (card.Node == null) return;
            SelectedNode = card.Node;
            EnsureVisible(card.Bounds);
            Invalidate();
            NodeSelected?.Invoke(this, SelectedNode);
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            theme = null;
            Invalidate();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            titleFont = smallFont = laneFont = null;
            Relayout();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Relayout();
        }

        private bool Matches(EventNode n)
            => search != null && ((n.Name?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                                  || (n.TypeName?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                                  || n.FilteringAttributes.Any(a => a.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                                  || n.Writes.Any(a => a.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));

        private IEnumerable<EventNode> VisibleIn(Lane lane)
            => graph.InLane(lane).Where(n => ShowDisabled || n.State == NodeState.Active);

        /// <summary>Lanes in timeline order, with the fixed markers.</summary>
        private IEnumerable<(Lane? Lane, string Marker)> Rows()
        {
            if (VisibleIn(Lane.Declarative).Any()) yield return (Lane.Declarative, null);
            yield return (Lane.PreValidation, null);
            yield return (Lane.PreOperation, null);
            if (VisibleIn(Lane.MainOperation).Any()) yield return (Lane.MainOperation, null);
            yield return (null, "platform");
            yield return (Lane.PostOperation, null);
            yield return (null, "commit");
            yield return (Lane.Async, null);
            if (VisibleIn(Lane.Informational).Any()) yield return (Lane.Informational, null);
        }

        private int Columns => Math.Max(1, (ClientSize.Width - 2 * Pad - 16 + Gap) / (CardWidth + Gap));

        private void Relayout()
        {
            cards.Clear();
            zones.Clear();
            if (graph == null)
            {
                AutoScrollMinSize = Size.Empty;
                Invalidate();
                return;
            }

            var y = Pad;
            var width = Math.Max(ClientSize.Width - 2 * Pad, CardWidth + 2 * Gap);
            foreach (var (lane, marker) in Rows())
            {
                if (marker != null)
                {
                    zones.Add((new Rectangle(Pad, y, width, 28), marker));
                    y += 28 + Gap;
                    continue;
                }
                var nodes = VisibleIn(lane.Value).ToList();
                var rows = Math.Max(1, (int)Math.Ceiling(nodes.Count / (double)Columns));
                var laneRect = new Rectangle(Pad, y, width, LaneHeaderHeight + rows * (CardHeight + Gap) + Gap);
                zones.Add((laneRect, lane.ToString()));
                for (var i = 0; i < nodes.Count; i++)
                {
                    var col = i % Columns;
                    var row = i / Columns;
                    cards.Add((new Rectangle(Pad + Gap + col * (CardWidth + Gap), y + LaneHeaderHeight + row * (CardHeight + Gap), CardWidth, CardHeight), nodes[i]));
                }
                y = laneRect.Bottom + Gap;
            }
            AutoScrollMinSize = new Size(CardWidth + 4 * Pad, y + Pad);
            Invalidate();
        }

        private void EnsureVisible(Rectangle bounds)
        {
            var visibleTop = -AutoScrollPosition.Y;
            if (bounds.Top < visibleTop || bounds.Bottom > visibleTop + ClientSize.Height)
                AutoScrollPosition = new Point(0, Math.Max(0, bounds.Top - Pad));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            theme = theme ?? Theme.For(Parent ?? this);
            titleFont = titleFont ?? new Font(Font.FontFamily, Font.Size, FontStyle.Bold);
            smallFont = smallFont ?? new Font(Font.FontFamily, Math.Max(6.5f, Font.Size - 1f));
            laneFont = laneFont ?? new Font(Font.FontFamily, Math.Max(6.5f, Font.Size - 0.5f), FontStyle.Bold);

            var g = e.Graphics;
            g.Clear(theme.Background);
            if (graph == null)
            {
                DrawText(g, L.T("Ui.TimelineEmpty"), Font, ClientRectangle, theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }

            g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
            DrawTransactionZone(g);
            foreach (var (bounds, tip) in zones) DrawZone(g, bounds, tip);
            foreach (var (bounds, node) in cards) DrawCard(g, bounds, node);
        }

        private void DrawTransactionZone(Graphics g)
        {
            var tx = zones.Where(z => z.Tip == nameof(Lane.PreOperation) || z.Tip == nameof(Lane.MainOperation) || z.Tip == "platform" || z.Tip == nameof(Lane.PostOperation)).ToList();
            if (tx.Count == 0) return;
            var rect = Rectangle.FromLTRB(tx.Min(z => z.Bounds.Left) - 6, tx.Min(z => z.Bounds.Top) - 6, tx.Max(z => z.Bounds.Right) + 6, tx.Max(z => z.Bounds.Bottom) + 6);
            using (var path = Theme.Rounded(rect, 8))
            using (var b = new SolidBrush(theme.Transaction))
            using (var p = new Pen(theme.Selection) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            var label = " " + L.T("Ui.Transaction") + " ";
            var size = TextRenderer.MeasureText(label, smallFont);
            var labelRect = new Rectangle(rect.Right - size.Width - 16, rect.Top - size.Height / 2, size.Width, size.Height);
            using (var lb = new SolidBrush(theme.Background)) g.FillRectangle(lb, labelRect);
            DrawText(g, label, smallFont, labelRect, theme.Selection);
        }

        private void DrawZone(Graphics g, Rectangle r, string kind)
        {
            if (kind == "platform")
            {
                using (var b = new SolidBrush(theme.Line)) g.FillRectangle(b, r.X, r.Y + 6, r.Width, r.Height - 12);
                DrawText(g, "▶ " + L.T("Ui.PlatformOperation") + $" ({graph.Message} {graph.Entity})", laneFont, r, theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            if (kind == "commit")
            {
                using (var p = new Pen(theme.Muted, 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                    g.DrawLine(p, r.Left, r.Top + r.Height / 2, r.Right, r.Top + r.Height / 2);
                var label = " Commit ";
                var size = TextRenderer.MeasureText(label, laneFont);
                var lr = new Rectangle(r.Left + (r.Width - size.Width) / 2, r.Top + (r.Height - size.Height) / 2, size.Width, size.Height);
                using (var b = new SolidBrush(theme.Background)) g.FillRectangle(b, lr);
                DrawText(g, label, laneFont, lr, theme.Muted);
                return;
            }

            var lane = (Lane)Enum.Parse(typeof(Lane), kind);
            using (var path = Theme.Rounded(r, 6))
            using (var b = new SolidBrush(Color.FromArgb(theme.Dark ? 60 : 120, theme.Surface)))
            using (var p = new Pen(theme.Line))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            var count = VisibleIn(lane).Count();
            DrawText(g, $"{ExportHelper.LaneTitle(lane).ToUpperInvariant()}  ·  {count}", laneFont,
                new Rectangle(r.X + 8, r.Y + 5, r.Width - 16, LaneHeaderHeight - 6), theme.Muted, TextFormatFlags.EndEllipsis);
            if (count == 0)
                DrawText(g, L.T("Ui.EmptyLane"), smallFont, new Rectangle(r.X + Gap, r.Y + LaneHeaderHeight, r.Width - 2 * Gap, CardHeight),
                    theme.Muted, TextFormatFlags.VerticalCenter);
        }

        private void DrawCard(Graphics g, Rectangle r, EventNode n)
        {
            var faded = n.State == NodeState.Disabled
                        || (search != null && !Matches(n))
                        || (simulation != null && simulation.OutcomeOf(n.Key) == SimulationOutcome.NotTriggered);
            severities.TryGetValue(n.Key, out var sev);
            var hasSeverity = severities.ContainsKey(n.Key);
            var border = hasSeverity ? theme.SeverityColor(sev) : theme.Line;
            var alpha = faded ? 90 : 255;

            using (var path = Theme.Rounded(r, 6))
            using (var b = new SolidBrush(Color.FromArgb(alpha, theme.Surface)))
            using (var p = new Pen(Color.FromArgb(alpha, n == SelectedNode ? theme.Selection : theme.Line), n == SelectedNode ? 2 : 1))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }
            using (var sb = new SolidBrush(Color.FromArgb(alpha, border)))
                g.FillRectangle(sb, r.X + 1, r.Y + 4, 4, r.Height - 8);
            if (search != null && Matches(n))
                using (var hp = new Pen(theme.Highlight, 2)) g.DrawRectangle(hp, Rectangle.Inflate(r, 2, 2));

            var text = Color.FromArgb(alpha, theme.Text);
            var muted = Color.FromArgb(alpha, theme.Muted);
            Theme.DrawKindIcon(g, n.Kind, new Rectangle(r.X + 10, r.Y + 8, 20, 20), smallFont);

            var rankText = n.Mode == ExecutionMode.Sync || n.Mode == ExecutionMode.Async ? $"#{n.Rank}" : "";
            var rankSize = TextRenderer.MeasureText(rankText, smallFont);
            DrawText(g, rankText, smallFont, new Rectangle(r.Right - rankSize.Width - 6, r.Y + 8, rankSize.Width, 18), muted);
            DrawText(g, ShortName(n), titleFont, new Rectangle(r.X + 36, r.Y + 6, r.Width - 44 - rankSize.Width, 20), text, TextFormatFlags.EndEllipsis);
            DrawText(g, n.KindLabel + (n.ViaMessage != null ? $" · via {n.ViaMessage}" : ""), smallFont,
                new Rectangle(r.X + 36, r.Y + 24, r.Width - 44, 16), muted, TextFormatFlags.EndEllipsis);
            DrawText(g, "⚑ " + ExportHelper.Filter(n), smallFont, new Rectangle(r.X + 10, r.Y + 40, r.Width - 18, 16), muted, TextFormatFlags.EndEllipsis);

            // Badges
            var x = r.X + 10;
            foreach (var badge in Badges(n))
            {
                var size = TextRenderer.MeasureText(badge.Text, smallFont);
                var br = new Rectangle(x, r.Bottom - 19, size.Width + 2, 15);
                if (br.Right > r.Right - 6) break;
                using (var path = Theme.Rounded(br, 6))
                using (var bp = new Pen(Color.FromArgb(alpha, badge.Color)))
                    g.DrawPath(bp, path);
                DrawText(g, badge.Text, smallFont, br, Color.FromArgb(alpha, badge.Color), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x = br.Right + 4;
            }

            if (simulation != null)
            {
                var outcome = simulation.OutcomeOf(n.Key);
                if (outcome.HasValue)
                    using (var ob = new SolidBrush(theme.OutcomeColor(outcome.Value)))
                        g.FillEllipse(ob, r.Right - 14, r.Bottom - 14, 8, 8);
            }
        }

        private IEnumerable<(string Text, Color Color)> Badges(EventNode n)
        {
            if (severities.TryGetValue(n.Key, out var sev)) yield return ("⚠ " + L.Severity(sev), theme.SeverityColor(sev));
            if (nonDeterministic.Contains(n.Key)) yield return (L.T("Ui.BadgeOrder"), theme.SeverityColor(Severity.Medium));
            if (n.Images.Count > 0) yield return ($"img {n.Images.Count}", theme.Muted);
            if (n.ImpersonatingUserId.HasValue && n.Kind == EventKind.PluginStep) yield return ("👤 " + L.T("Ui.BadgeImpersonation"), theme.Muted);
            if (n.IsManaged) yield return ("managed", theme.Muted);
            if (n.OutsideSolution && n.Kind == EventKind.CloudFlow) yield return (L.T("Ui.BadgeOutsideSolution"), theme.Muted);
            if (n.State == NodeState.Disabled) yield return (L.State(n.State), theme.Muted);
        }

        private static string ShortName(EventNode n)
        {
            if (n.Kind == EventKind.PluginStep && !string.IsNullOrEmpty(n.TypeName))
            {
                var parts = n.TypeName.Split('.');
                return parts.Length >= 2 ? string.Join(".", parts.Skip(parts.Length - 2)) : n.TypeName;
            }
            return n.Name;
        }

        /// <summary>TextRenderer ignores the scroll translation unless asked to preserve it.</summary>
        private static void DrawText(Graphics g, string text, Font font, Rectangle bounds, Color color, TextFormatFlags flags = TextFormatFlags.Default)
            => TextRenderer.DrawText(g, text, font, bounds, color, flags | TextFormatFlags.PreserveGraphicsTranslateTransform);

        private EventNode HitTest(Point location)
        {
            var p = new Point(location.X - AutoScrollPosition.X, location.Y - AutoScrollPosition.Y);
            return cards.FirstOrDefault(c => c.Bounds.Contains(p)).Node;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            var node = HitTest(e.Location);
            if (node == null) return;
            SelectedNode = node;
            Invalidate();
            NodeSelected?.Invoke(this, node);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            var node = HitTest(e.Location);
            if (node != null) NodeActivated?.Invoke(this, node);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var node = HitTest(e.Location);
            string tip = null;
            if (node != null)
            {
                tip = $"{node.Name}\n{node.KindLabel} · {Stages.Name(node.RegisteredStage)} · {L.T("Col.Rank")} {node.Rank} · {node.Mode}\n{L.T("Col.Filter")}: {ExportHelper.Filter(node)}";
                var writes = ExportHelper.Writes(node);
                if (!string.IsNullOrEmpty(writes)) tip += $"\n{L.T("Col.Writes")}: {writes}";
                if (node.IsTransactional) tip += "\n\n" + L.T("Ui.TransactionTip");
                else if (node.Mode == ExecutionMode.Async) tip += "\n\n" + L.T("Lane.AsyncNote");
                if (nonDeterministic.Contains(node.Key)) tip += "\n" + L.T("Badge.NonDeterministic");
            }
            else
            {
                var p = new Point(e.X - AutoScrollPosition.X, e.Y - AutoScrollPosition.Y);
                var zone = zones.FirstOrDefault(z => z.Bounds.Contains(p));
                if (zone.Tip == nameof(Lane.PreOperation) || zone.Tip == nameof(Lane.PostOperation) || zone.Tip == nameof(Lane.MainOperation)) tip = L.T("Ui.TransactionTip");
                else if (zone.Tip == nameof(Lane.PreValidation)) tip = L.T("Ui.PreValidationTip");
                else if (zone.Tip == nameof(Lane.Declarative)) tip = L.T("BusinessRule.PositionHypothesis");
                else if (zone.Tip == "commit" || zone.Tip == nameof(Lane.Async)) tip = L.T("Lane.AsyncNote");
            }
            if (tip != hoverTip)
            {
                hoverTip = tip;
                tooltip.SetToolTip(this, tip);
            }
        }

        protected override bool IsInputKey(Keys keyData)
            => keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (cards.Count == 0) return;
            var index = SelectedNode == null ? -1 : cards.FindIndex(c => c.Node == SelectedNode);
            var next = index;
            switch (e.KeyCode)
            {
                case Keys.Right: next = Math.Min(cards.Count - 1, index + 1); break;
                case Keys.Left: next = Math.Max(0, index - 1); break;
                case Keys.Down: next = Math.Min(cards.Count - 1, index + Columns); break;
                case Keys.Up: next = Math.Max(0, index - Columns); break;
                case Keys.Enter:
                    if (SelectedNode != null) NodeActivated?.Invoke(this, SelectedNode);
                    return;
                default: return;
            }
            if (next >= 0 && next != index) Select(cards[next].Node.Key);
            e.Handled = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tooltip.Dispose();
                titleFont?.Dispose();
                smallFont?.Dispose();
                laneFont?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

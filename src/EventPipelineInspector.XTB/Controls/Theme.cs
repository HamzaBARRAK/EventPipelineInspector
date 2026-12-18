using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EventPipelineInspector.Core.Model;

namespace EventPipelineInspector.XTB.Controls
{
    /// <summary>Colors of the tool, light or dark depending on the background chosen by XrmToolBox.</summary>
    public class Theme
    {
        public bool Dark { get; private set; }
        public Color Background { get; private set; }
        public Color Surface { get; private set; }
        public Color Text { get; private set; }
        public Color Muted { get; private set; }
        public Color Line { get; private set; }
        public Color Transaction { get; private set; }
        public Color Selection { get; private set; }
        public Color Highlight { get; private set; }

        public static Theme For(Control control)
        {
            var back = control?.BackColor ?? SystemColors.Control;
            var dark = back.GetBrightness() < 0.4f;
            return dark
                ? new Theme
                {
                    Dark = true,
                    Background = Color.FromArgb(30, 32, 36),
                    Surface = Color.FromArgb(42, 45, 51),
                    Text = Color.FromArgb(230, 230, 230),
                    Muted = Color.FromArgb(150, 160, 170),
                    Line = Color.FromArgb(70, 75, 82),
                    Transaction = Color.FromArgb(34, 44, 62),
                    Selection = Color.FromArgb(90, 150, 255),
                    Highlight = Color.FromArgb(255, 210, 80)
                }
                : new Theme
                {
                    Dark = false,
                    Background = Color.FromArgb(247, 247, 245),
                    Surface = Color.White,
                    Text = Color.FromArgb(31, 35, 40),
                    Muted = Color.FromArgb(101, 109, 118),
                    Line = Color.FromArgb(216, 222, 228),
                    Transaction = Color.FromArgb(236, 243, 255),
                    Selection = Color.FromArgb(9, 105, 218),
                    Highlight = Color.FromArgb(255, 200, 40)
                };
        }

        public Color SeverityColor(Severity? severity)
        {
            switch (severity)
            {
                case Severity.Critical: return Color.FromArgb(198, 40, 40);
                case Severity.High: return Color.FromArgb(232, 89, 12);
                case Severity.Medium: return Color.FromArgb(212, 161, 6);
                case Severity.Info: return Color.FromArgb(91, 107, 124);
                default: return Line;
            }
        }

        public Color OutcomeColor(SimulationOutcome outcome)
        {
            switch (outcome)
            {
                case SimulationOutcome.Triggered: return Color.FromArgb(26, 127, 55);
                case SimulationOutcome.Conditional: return Color.FromArgb(191, 135, 0);
                default: return Muted;
            }
        }

        /// <summary>Color and letter of the type icon.</summary>
        public static (Color Color, string Glyph) KindIcon(EventKind kind)
        {
            switch (kind)
            {
                case EventKind.PluginStep: return (Color.FromArgb(111, 66, 193), "P");
                case EventKind.RealtimeWorkflow: return (Color.FromArgb(9, 105, 218), "W");
                case EventKind.BackgroundWorkflow: return (Color.FromArgb(84, 174, 255), "W");
                case EventKind.CloudFlow: return (Color.FromArgb(0, 102, 255), "F");
                case EventKind.BusinessRule: return (Color.FromArgb(26, 127, 55), "R");
                case EventKind.Webhook: return (Color.FromArgb(207, 34, 46), "H");
                case EventKind.ServiceEndpoint: return (Color.FromArgb(207, 34, 46), "S");
                case EventKind.CustomApiMain: return (Color.FromArgb(130, 80, 223), "A");
                case EventKind.CalculatedColumn: return (Color.FromArgb(101, 109, 118), "Σ");
                case EventKind.RollupColumn: return (Color.FromArgb(101, 109, 118), "∑");
                case EventKind.FormScript: return (Color.FromArgb(191, 135, 0), "JS");
                default: return (Color.FromArgb(101, 109, 118), "i");
            }
        }

        public static void DrawKindIcon(Graphics g, EventKind kind, Rectangle r, Font font)
        {
            var (color, glyph) = KindIcon(kind);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(color)) g.FillEllipse(b, r);
            TextRenderer.DrawText(g, glyph, font, r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsTranslateTransform);
        }

        /// <summary>Small colored dot used by the navigation tree (severity).</summary>
        public static Bitmap Dot(Color color, bool filled = true)
        {
            var bmp = new Bitmap(16, 16);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (filled) using (var b = new SolidBrush(color)) g.FillEllipse(b, 3, 3, 10, 10);
                else using (var p = new Pen(color, 1.5f)) g.DrawEllipse(p, 3, 3, 10, 10);
            }
            return bmp;
        }

        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            var d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public void Apply(DataGridView grid)
        {
            grid.BackgroundColor = Surface;
            grid.GridColor = Line;
            grid.BorderStyle = BorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.DefaultCellStyle.BackColor = Surface;
            grid.DefaultCellStyle.ForeColor = Text;
            grid.DefaultCellStyle.SelectionBackColor = Selection;
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Background;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
            grid.RowHeadersVisible = false;
        }
    }
}

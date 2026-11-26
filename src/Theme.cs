// ADLdapEventAnalyzer - Theme.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Colours, the tool logo (drawn with GDI+, no image files) and a few styled controls.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ADLdapEventAnalyzer
{
    public static class Theme
    {
        public static readonly Color Window = Color.FromArgb(246, 248, 250);
        public static readonly Color Card = Color.White;
        public static readonly Color Line = Color.FromArgb(221, 227, 233);
        public static readonly Color Line2 = Color.FromArgb(238, 242, 245);
        public static readonly Color Ink = Color.FromArgb(22, 34, 46);
        public static readonly Color Ink2 = Color.FromArgb(77, 93, 108);
        public static readonly Color Ink3 = Color.FromArgb(122, 138, 153);
        public static readonly Color Brand = Color.FromArgb(15, 108, 124);
        public static readonly Color Brand2 = Color.FromArgb(11, 58, 92);
        public static readonly Color BrandSoft = Color.FromArgb(227, 241, 243);
        public static readonly Color Amber = Color.FromArgb(245, 165, 36);
        public static readonly Color AmberInk = Color.FromArgb(138, 86, 0);
        public static readonly Color AmberSoft = Color.FromArgb(255, 243, 221);
        public static readonly Color Red = Color.FromArgb(196, 43, 28);
        public static readonly Color RedSoft = Color.FromArgb(253, 236, 234);
        public static readonly Color Green = Color.FromArgb(16, 124, 65);
        public static readonly Color GreenSoft = Color.FromArgb(230, 244, 234);
        public static readonly Color Blue = Color.FromArgb(15, 108, 189);
        public static readonly Color BlueSoft = Color.FromArgb(232, 241, 251);
        public static readonly Color Violet = Color.FromArgb(107, 79, 187);
        public static readonly Color LogBack = Color.FromArgb(15, 23, 32);

        public static Font UiFont(float size, FontStyle style = FontStyle.Regular)
        {
            try { return new Font("Segoe UI", size, style); } catch { return new Font(FontFamily.GenericSansSerif, size, style); }
        }
        public static Font Mono(float size)
        {
            foreach (var n in new[] { "Cascadia Mono", "Consolas" })
            {
                try { var f = new Font(n, size); if (f.Name == n) return f; f.Dispose(); } catch { }
            }
            return new Font(FontFamily.GenericMonospace, size);
        }

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Max(1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>The tool logo: a teal tile with event-log lines, one amber line, and a magnifier.</summary>
        public static Bitmap Logo(int size)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                DrawLogo(g, new RectangleF(0, 0, size, size));
            }
            return bmp;
        }

        public static void DrawLogo(Graphics g, RectangleF box)
        {
            float k = box.Width / 64f;
            Func<float, float> X = v => box.X + v * k;
            Func<float, float> Y = v => box.Y + v * k;
            using (var path = Rounded(new RectangleF(X(2), Y(2), 60 * k, 60 * k), 15 * k))
            using (var br = new LinearGradientBrush(new PointF(X(2), Y(2)), new PointF(X(62), Y(62)), Color.FromArgb(20, 137, 155), Brand2))
            {
                g.FillPath(br, path);
            }
            Action<float, float, Color> line = (y, w, c) =>
            {
                using (var p = Rounded(new RectangleF(X(12), Y(y), w * k, 4.5f * k), 2.25f * k))
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
            };
            line(15, 28, Color.White);
            line(24, 22, Color.FromArgb(191, 255, 255, 255));
            line(33, 15, Amber);
            line(42, 11, Color.FromArgb(140, 255, 255, 255));
            using (var pen = new Pen(Color.White, 4 * k)) g.DrawEllipse(pen, X(30), Y(27), 20 * k, 20 * k);
            using (var b = new SolidBrush(Amber)) g.FillEllipse(b, X(37), Y(34), 6 * k, 6 * k);
            using (var pen = new Pen(Color.White, 5 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, X(47.5f), Y(44.5f), X(54), Y(51));
        }

        public static Button MakeButton(string text, bool primary = false)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = FlatStyle.Flat,
                Font = UiFont(9f, FontStyle.Bold),
                Padding = new Padding(10, 3, 10, 3),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            if (primary)
            {
                b.BackColor = Amber; b.ForeColor = Color.FromArgb(29, 19, 0);
                b.FlatAppearance.BorderColor = Color.FromArgb(224, 149, 26);
                b.FlatAppearance.MouseOverBackColor = Color.FromArgb(255, 180, 58);
            }
            else
            {
                b.BackColor = Color.White; b.ForeColor = Ink;
                b.FlatAppearance.BorderColor = Line;
                b.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 248);
            }
            return b;
        }

        public static Label MakeLabel(string text, Color color, float size = 9f, FontStyle style = FontStyle.Regular)
        {
            return new Label { Text = text, ForeColor = color, Font = UiFont(size, style), AutoSize = true, BackColor = Color.Transparent };
        }

        public static void StyleGrid(DataGridView g)
        {
            g.BackgroundColor = Color.White;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Line2;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.ReadOnly = true;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(247, 249, 251);
            g.ColumnHeadersDefaultCellStyle.ForeColor = Ink2;
            g.ColumnHeadersDefaultCellStyle.Font = UiFont(9f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 6, 4, 6);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(247, 249, 251);
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            g.DefaultCellStyle.Font = UiFont(9f);
            g.DefaultCellStyle.ForeColor = Ink;
            g.DefaultCellStyle.SelectionBackColor = BrandSoft;
            g.DefaultCellStyle.SelectionForeColor = Ink;
            g.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
            g.RowTemplate.Height = 28;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
            typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(g, true, null);
        }
    }

    /// <summary>White rounded card with a title, used to group settings and charts.</summary>
    public class Card : Panel
    {
        public string Title;
        public string Hint = "";
        public Card(string title)
        {
            Title = title;
            BackColor = Theme.Window;
            Padding = new Padding(16, 40, 16, 12);
            DoubleBuffered = true;
            ResizeRedraw = true;
            Margin = new Padding(0, 0, 0, 12);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = Theme.Rounded(r, 9))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Line)) g.DrawPath(pen, p);
            }
            using (var f = Theme.UiFont(10f, FontStyle.Bold))
            using (var b = new SolidBrush(Theme.Ink)) g.DrawString(Title, f, b, 14, 12);
            if (!string.IsNullOrEmpty(Hint))
            {
                using (var f = Theme.UiFont(8.5f))
                using (var b = new SolidBrush(Theme.Ink3))
                {
                    var sz = g.MeasureString(Hint, f);
                    g.DrawString(Hint, f, b, Width - sz.Width - 14, 14);
                }
            }
        }
    }

    /// <summary>Flat tab strip with an underline for the selected tab.</summary>
    public class TabStrip : Panel
    {
        public readonly System.Collections.Generic.List<string> Tabs = new System.Collections.Generic.List<string>();
        public readonly System.Collections.Generic.Dictionary<int, string> Badges = new System.Collections.Generic.Dictionary<int, string>();
        public int Selected;
        public event Action<int> SelectedChanged;
        readonly System.Collections.Generic.List<RectangleF> hit = new System.Collections.Generic.List<RectangleF>();
        public TabStrip() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Color.White; Height = 44; Cursor = Cursors.Hand; }
        public void Select(int i) { Selected = i; Invalidate(); var h = SelectedChanged; if (h != null) h(i); }
        public void SetBadge(int i, string text) { Badges[i] = text; Invalidate(); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            for (int i = 0; i < hit.Count; i++) if (hit[i].Contains(e.Location)) { Select(i); return; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            hit.Clear();
            float x = 14;
            using (var f = Theme.UiFont(9.5f, FontStyle.Bold))
            using (var fb = Theme.UiFont(8f, FontStyle.Bold))
            {
                for (int i = 0; i < Tabs.Count; i++)
                {
                    var sz = g.MeasureString(Tabs[i], f);
                    string badge;
                    float bw = 0;
                    if (Badges.TryGetValue(i, out badge) && !string.IsNullOrEmpty(badge)) bw = g.MeasureString(badge, fb).Width + 12;
                    float w = sz.Width + 24 + bw;
                    var rect = new RectangleF(x, 0, w, Height);
                    hit.Add(rect);
                    bool on = i == Selected;
                    using (var b = new SolidBrush(on ? Theme.Brand : Theme.Ink2)) g.DrawString(Tabs[i], f, b, x + 12, (Height - sz.Height) / 2f);
                    if (bw > 0)
                    {
                        var br = new RectangleF(x + 12 + sz.Width + 2, (Height - 18) / 2f, bw - 4, 18);
                        using (var p = Theme.Rounded(br, 9)) using (var b = new SolidBrush(Theme.Line2)) g.FillPath(b, p);
                        using (var b = new SolidBrush(Theme.Ink2))
                        {
                            var bs = g.MeasureString(badge, fb);
                            g.DrawString(badge, fb, b, br.X + (br.Width - bs.Width) / 2f, br.Y + (br.Height - bs.Height) / 2f);
                        }
                    }
                    if (on) using (var b = new SolidBrush(Theme.Brand)) g.FillRectangle(b, x + 4, Height - 3, w - 8, 3);
                    x += w;
                }
            }
            using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    /// <summary>Header band: gradient, logo, title, tagline. Buttons are added as child controls on the right.</summary>
    public class HeaderBand : Panel
    {
        public string Status = "Ready";
        public Color StatusDot = Color.FromArgb(127, 224, 166);
        public HeaderBand() { DoubleBuffered = true; ResizeRedraw = true; Height = 78; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (var br = new LinearGradientBrush(ClientRectangle, Theme.Brand2, Theme.Brand, LinearGradientMode.Horizontal)) g.FillRectangle(br, ClientRectangle);
            float s = Height - 28;
            Theme.DrawLogo(g, new RectangleF(18, 14, s, s));
            using (var f = Theme.UiFont(15f, FontStyle.Bold)) g.DrawString(Branding.Title, f, Brushes.White, 18 + s + 12, 12);
            using (var f = Theme.UiFont(9f))
            using (var b = new SolidBrush(Color.FromArgb(220, 255, 255, 255)))
                g.DrawString(Branding.Tagline, f, b, 18 + s + 14, 42);
            // status pill, left of the first child control
            int left = Width;
            foreach (Control c in Controls) if (c.Visible) left = Math.Min(left, c.Left);
            using (var f = Theme.UiFont(9f, FontStyle.Bold))
            {
                var sz = g.MeasureString(Status, f);
                var r = new RectangleF(left - sz.Width - 40, (Height - 26) / 2f, sz.Width + 28, 26);
                using (var p = Theme.Rounded(r, 13)) using (var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255))) g.FillPath(b, p);
                using (var b = new SolidBrush(StatusDot)) g.FillEllipse(b, r.X + 10, r.Y + 9, 8, 8);
                g.DrawString(Status, f, Brushes.White, r.X + 22, r.Y + (r.Height - sz.Height) / 2f);
            }
        }
    }
}

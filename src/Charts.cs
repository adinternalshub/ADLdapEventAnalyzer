// ADLdapEventAnalyzer - Charts.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Small GDI+ charts for the dashboard: KPI tile, stacked bars per day, donut, horizontal bar list.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace ADLdapEventAnalyzer
{
    public abstract class ChartBase : Control
    {
        public string Title = "";
        protected ChartBase()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Window;
            Margin = new Padding(0, 0, 12, 12);
        }
        protected RectangleF CardRect() { return new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f); }
        protected void PaintCard(Graphics g, Color? stripe = null)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (var p = Theme.Rounded(CardRect(), 9))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                if (stripe.HasValue)
                {
                    var old = g.Clip;
                    g.SetClip(p);
                    using (var b = new SolidBrush(stripe.Value)) g.FillRectangle(b, 0, 0, 5, Height);
                    g.Clip = old;
                }
                using (var pen = new Pen(Theme.Line)) g.DrawPath(pen, p);
            }
            if (Title != "")
                using (var f = Theme.UiFont(10f, FontStyle.Bold)) using (var b = new SolidBrush(Theme.Ink)) g.DrawString(Title, f, b, 14, 12);
        }
    }

    public class KpiTile : ChartBase
    {
        public string Value = "-";
        public string Sub = "";
        public Color Accent = Theme.Brand;
        public KpiTile(string title, Color accent) { Title = title; Accent = accent; Height = 96; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            string t = Title; Title = "";
            PaintCard(g, Accent);
            Title = t;
            using (var f = Theme.UiFont(9f)) using (var b = new SolidBrush(Theme.Ink2)) g.DrawString(Title, f, b, 16, 12);
            using (var f = Theme.UiFont(20f, FontStyle.Bold)) using (var b = new SolidBrush(Theme.Ink)) g.DrawString(Value, f, b, 13, 30);
            using (var f = Theme.UiFont(8.5f)) using (var b = new SolidBrush(Theme.Ink3)) g.DrawString(Sub, f, b, 16, Height - 26);
        }
    }

    /// <summary>Stacked bars: one bar per day, simple binds (red) under unsigned SASL binds (amber).</summary>
    public class DayBars : ChartBase
    {
        public List<DateTime> Days = new List<DateTime>();
        public List<int> Simple = new List<int>();
        public List<int> Sasl = new List<int>();
        public List<int> Other = new List<int>();
        public DayBars() { Title = "Unprotected binds per day"; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            PaintCard(g);
            using (var f = Theme.UiFont(8.5f))
            {
                // legend
                float lx = Width - 14;
                var items = new[] { Tuple.Create("Other (CBT)", Theme.Blue), Tuple.Create("SASL without signing", Theme.Amber), Tuple.Create("Simple bind (clear text)", Theme.Red) };
                foreach (var it in items)
                {
                    var sz = g.MeasureString(it.Item1, f);
                    lx -= sz.Width;
                    using (var b = new SolidBrush(Theme.Ink2)) g.DrawString(it.Item1, f, b, lx, 14);
                    lx -= 14;
                    using (var b = new SolidBrush(it.Item2)) g.FillRectangle(b, lx, 18, 10, 10);
                    lx -= 14;
                }
                if (Days.Count == 0)
                {
                    using (var b = new SolidBrush(Theme.Ink3)) g.DrawString("No client binds in the selected range.", f, b, 16, 60);
                    return;
                }
                float top = 46, bottom = Height - 30, left = 46, right = Width - 16;
                int max = 1;
                for (int i = 0; i < Days.Count; i++) max = Math.Max(max, Simple[i] + Sasl[i] + Other[i]);
                int stepV = Nice(max);
                int axisMax = ((max + stepV - 1) / stepV) * stepV;
                using (var pen = new Pen(Theme.Line2))
                using (var b = new SolidBrush(Theme.Ink3))
                {
                    for (int v = 0; v <= axisMax; v += stepV)
                    {
                        float y = bottom - (v / (float)axisMax) * (bottom - top);
                        g.DrawLine(pen, left, y, right, y);
                        string s = v.ToString("N0");
                        var sz = g.MeasureString(s, f);
                        g.DrawString(s, f, b, left - sz.Width - 4, y - sz.Height / 2);
                    }
                }
                int n = Days.Count;
                float slot = (right - left) / n;
                float bw = Math.Max(3, Math.Min(52, slot * 0.62f));
                int labelEvery = Math.Max(1, (int)Math.Ceiling(n / Math.Max(1f, (right - left) / 56f)));
                for (int i = 0; i < n; i++)
                {
                    float x = left + i * slot + (slot - bw) / 2;
                    float y = bottom;
                    foreach (var part in new[] { Tuple.Create(Simple[i], Theme.Red), Tuple.Create(Sasl[i], Theme.Amber), Tuple.Create(Other[i], Theme.Blue) })
                    {
                        if (part.Item1 <= 0) continue;
                        float h = part.Item1 / (float)axisMax * (bottom - top);
                        using (var b = new SolidBrush(part.Item2)) g.FillRectangle(b, x, y - h, bw, Math.Max(1, h - 1));
                        y -= h;
                    }
                    if (i % labelEvery == 0)
                    {
                        string s = Days[i].ToString("MMM d");
                        var sz = g.MeasureString(s, f);
                        using (var b = new SolidBrush(Theme.Ink2)) g.DrawString(s, f, b, x + bw / 2 - sz.Width / 2, bottom + 6);
                    }
                }
            }
        }
        static int Nice(int max)
        {
            double raw = max / 4.0;
            double mag = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, raw))));
            foreach (var m in new[] { 1, 2, 5, 10 }) if (m * mag >= raw) return Math.Max(1, (int)(m * mag));
            return Math.Max(1, (int)(10 * mag));
        }
    }

    public class Donut : ChartBase
    {
        public List<Tuple<string, int, Color, string>> Parts = new List<Tuple<string, int, Color, string>>();
        public Donut() { Title = "Type of bind"; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            PaintCard(g);
            int total = Parts.Sum(p => p.Item2);
            float d = Math.Min(Height - 70, 150);
            var rc = new RectangleF(24, 50, d, d);
            using (var f = Theme.UiFont(8.5f))
            {
                if (total == 0)
                {
                    using (var b = new SolidBrush(Theme.Ink3)) g.DrawString("No client binds in the selected range.", f, b, 16, 60);
                    return;
                }
                float start = -90;
                foreach (var p in Parts)
                {
                    if (p.Item2 <= 0) continue;
                    float sweep = p.Item2 / (float)total * 360f;
                    using (var pen = new Pen(p.Item3, d * 0.16f)) g.DrawArc(pen, rc.X + d * 0.08f, rc.Y + d * 0.08f, d * 0.84f, d * 0.84f, start, Math.Max(0.5f, sweep));
                    start += sweep;
                }
                var first = Parts[0];
                string pct = (first.Item2 * 100.0 / total).ToString("0") + "%";
                using (var fb = Theme.UiFont(16f, FontStyle.Bold))
                using (var b = new SolidBrush(Theme.Ink))
                {
                    var sz = g.MeasureString(pct, fb);
                    g.DrawString(pct, fb, b, rc.X + d / 2 - sz.Width / 2, rc.Y + d / 2 - sz.Height / 2 - 6);
                }
                using (var b = new SolidBrush(Theme.Ink2))
                {
                    var sz = g.MeasureString("clear text", f);
                    g.DrawString("clear text", f, b, rc.X + d / 2 - sz.Width / 2, rc.Y + d / 2 + 10);
                }
                float tx = rc.Right + 22, ty = 58;
                using (var fb = Theme.UiFont(9f, FontStyle.Bold))
                using (var fs = Theme.UiFont(8.5f))
                {
                    foreach (var p in Parts)
                    {
                        using (var b = new SolidBrush(p.Item3)) g.FillRectangle(b, tx, ty + 4, 10, 10);
                        using (var b = new SolidBrush(Theme.Ink)) g.DrawString(p.Item1 + "   " + p.Item2.ToString("N0"), fb, b, tx + 16, ty);
                        using (var b = new SolidBrush(Theme.Ink3))
                            g.DrawString(p.Item4, fs, b, new RectangleF(tx + 16, ty + 18, Math.Max(60, Width - tx - 30), 34));
                        ty += 56;
                    }
                }
            }
        }
    }

    public class BarList : ChartBase
    {
        public List<Tuple<string, int>> Items = new List<Tuple<string, int>>();
        public List<string> Subs = new List<string>();   // optional second column, drawn in grey (e.g. the IP address)
        public Color Bar = Theme.Brand;
        public string Empty = "Nothing to show.";
        public BarList(string title, Color bar) { Title = title; Bar = bar; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            PaintCard(g);
            using (var f = Theme.UiFont(9f))
            using (var fb = Theme.UiFont(9f, FontStyle.Bold))
            {
                if (Items.Count == 0) { using (var b = new SolidBrush(Theme.Ink3)) g.DrawString(Empty, f, b, 16, 50); return; }
                int max = Math.Max(1, Items.Max(i => i.Item2));
                bool two = Subs.Count == Items.Count && Subs.Count > 0;
                float y = 46, labelW = Math.Min(two ? 290 : 200, Width * (two ? 0.56f : 0.42f)), numW = 56;
                float nameW = two ? labelW * 0.56f : labelW;
                float barX = 16 + labelW + 8, barW = Math.Max(20, Width - barX - numW - 16);
                for (int k = 0; k < Items.Count; k++)
                {
                    var it = Items[k];
                    if (y + 22 > Height - 6) break;
                    using (var b = new SolidBrush(Theme.Ink))
                    using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                        g.DrawString(it.Item1, f, b, new RectangleF(16, y, nameW, 20), sf);
                    if (two)
                        using (var b = new SolidBrush(Theme.Ink3))
                        using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                            g.DrawString(Subs[k], f, b, new RectangleF(16 + nameW + 6, y, labelW - nameW - 6, 20), sf);
                    var track = new RectangleF(barX, y + 5, barW, 10);
                    using (var p = Theme.Rounded(track, 5)) using (var b = new SolidBrush(Theme.Line2)) g.FillPath(b, p);
                    float w = Math.Max(4, barW * it.Item2 / (float)max);
                    using (var p = Theme.Rounded(new RectangleF(barX, y + 5, w, 10), 5)) using (var b = new SolidBrush(Bar)) g.FillPath(b, p);
                    string s = it.Item2.ToString("N0");
                    var sz = g.MeasureString(s, fb);
                    using (var b = new SolidBrush(Theme.Ink)) g.DrawString(s, fb, b, Width - 16 - sz.Width, y);
                    y += 26;
                }
            }
        }
    }
}

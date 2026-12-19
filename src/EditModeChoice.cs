using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Notewll
{
    sealed class EditModeChoice : RadioButton
    {
        readonly string icon;
        bool hovering;

        internal EditModeChoice(string label, string glyph)
        {
            Text = AccessibleName = label;
            icon = glyph;
            AccessibleRole = AccessibleRole.RadioButton;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Surface.CanvasColor(Parent)); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; Invalidate(); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            OnPaintBackground(e);
            if (Width < 2 || Height < 2) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = Height / 28f;
            bool highContrast = SystemInformation.HighContrast;
            Color ink = highContrast && Checked ? SystemColors.HighlightText : ThemeColors.Ink;
            Color detail = highContrast ? ink : Checked ? ThemeColors.Accent : ThemeColors.Muted;
            using (var row = Surface.Shape(new RectangleF(.5f, .5f, Width - 1, Height - 1), 6 * scale))
            {
                if (Checked || hovering)
                    using (var background = new SolidBrush(Checked ? ThemeColors.Selected : ThemeColors.Hover)) g.FillPath(background, row);
                if (Focused && ShowFocusCues)
                    using (var focus = new Pen(highContrast && Checked ? SystemColors.HighlightText : ThemeColors.Accent)) g.DrawPath(focus, row);
            }

            var textFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            using (var glyph = new Font("Segoe MDL2 Assets", Font.SizeInPoints))
                TextRenderer.DrawText(g, icon, glyph, new Rectangle((int)(8 * scale), 0, (int)(17 * scale), Height), detail,
                    textFlags | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            int labelX = (int)(31 * scale);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(labelX, 0, Math.Max(1, Width - labelX - (int)(20 * scale)), Height), ink,
                textFlags | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (Checked)
            {
                float x = Width - 17 * scale, y = Height / 2f;
                using (var tick = new Pen(detail, 1.6f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(tick, new[] { new PointF(x, y), new PointF(x + 3 * scale, y + 3 * scale), new PointF(x + 8 * scale, y - 3 * scale) });
            }
        }
    }
}

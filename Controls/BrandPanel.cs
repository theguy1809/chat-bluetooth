using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>App logo + title + tagline drawn into the top bar.</summary>
    public sealed class BrandPanel : Control
    {
        private readonly Font _titleFont = Theme.Ui(16.5F, FontStyle.Bold);
        private readonly Font _subFont = Theme.Ui(8.25F, FontStyle.Regular);

        public BrandPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(270, 46);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float scale = IsHandleCreated ? DeviceDpi / 96f : 1f;
            float size = 40f * scale;
            float top = (Height - size) / 2f;
            var logo = new RectangleF(0, top, size, size);

            // Monochrome app tile: white rounded square with a black speech bubble.
            using (GraphicsPath bg = Theme.RoundRect(logo, 11.5f * scale))
            using (var brush = new SolidBrush(Theme.Accent))
            {
                g.FillPath(brush, bg);
            }

            float bw = 21f * scale;
            float bh = 15f * scale;
            float bx = logo.X + (size - bw) / 2f;
            float by = logo.Y + (size - bh) / 2f - 1.5f * scale;
            var bubble = new RectangleF(bx, by, bw, bh);
            using (GraphicsPath bp = Theme.RoundRect(bubble, 5f * scale))
            using (var ink = new SolidBrush(Theme.TextOnAccent))
            {
                g.FillPath(ink, bp);
                var tail = new[]
                {
                    new PointF(bx + 5f * scale, by + bh - 1f),
                    new PointF(bx + 4.5f * scale, by + bh + 4.5f * scale),
                    new PointF(bx + 11.5f * scale, by + bh - 1f)
                };
                g.FillPolygon(ink, tail);
            }

            // Three tiny white dots inside the bubble for a friendly, app-icon feel.
            using (var dot = new SolidBrush(Theme.Accent))
            {
                float d = 2.1f * scale;
                float cy = by + bh / 2f - d / 2f;
                for (int i = 0; i < 3; i++)
                    g.FillEllipse(dot, bx + bw / 2f + (i - 1) * 4.2f * scale - d / 2f, cy, d, d);
            }

            float textLeft = 50f * scale;
            var titleRect = new Rectangle((int)textLeft, (int)(2f * scale), Math.Max(0, Width - (int)textLeft), (int)(25f * scale));
            TextRenderer.DrawText(g, "Bluetooth Chat", _titleFont, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            var subRect = new Rectangle((int)textLeft, (int)(26f * scale), Math.Max(0, Width - (int)textLeft), (int)(17f * scale));
            TextRenderer.DrawText(g, Loc.Tagline, _subFont, subRect, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _subFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

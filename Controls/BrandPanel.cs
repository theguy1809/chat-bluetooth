using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>App logo + title + tagline drawn into the top bar.</summary>
    public sealed class BrandPanel : Control
    {
        private readonly Font _titleFont = new Font("Segoe UI", 14F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _subFont = new Font("Segoe UI", 8F, FontStyle.Regular, GraphicsUnit.Point);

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
            float size = 38f * scale;
            float top = (Height - size) / 2f;
            var logo = new RectangleF(0, top, size, size);

            using (GraphicsPath bg = Theme.RoundRect(logo, 11f * scale))
            using (var brush = new LinearGradientBrush(
                       new PointF(logo.Left, logo.Top), new PointF(logo.Right, logo.Bottom),
                       Color.FromArgb(96, 165, 250), Color.FromArgb(37, 99, 235)))
            {
                g.FillPath(brush, bg);
            }

            // White chat bubble with a small tail.
            float bw = 21f * scale;
            float bh = 15f * scale;
            float bx = logo.X + (size - bw) / 2f;
            float by = logo.Y + (size - bh) / 2f - 1.2f * scale;
            var bubble = new RectangleF(bx, by, bw, bh);
            using (GraphicsPath bp = Theme.RoundRect(bubble, 5f * scale))
            using (var white = new SolidBrush(Color.White))
            {
                g.FillPath(white, bp);
                var tail = new[]
                {
                    new PointF(bx + 5.5f * scale, by + bh - 1f),
                    new PointF(bx + 4.5f * scale, by + bh + 4.2f * scale),
                    new PointF(bx + 11.5f * scale, by + bh - 1f)
                };
                g.FillPolygon(white, tail);
            }
            using (var dot = new SolidBrush(Color.FromArgb(37, 99, 235)))
            {
                float d = 3f * scale;
                for (int i = 0; i < 3; i++)
                {
                    g.FillEllipse(dot, bx + (6.2f + i * 4.4f) * scale - d / 2f, by + bh / 2f - d / 2f, d, d);
                }
            }

            float textLeft = 48f * scale;
            var titleRect = new Rectangle((int)textLeft, (int)(3f * scale), Math.Max(0, Width - (int)textLeft), (int)(24f * scale));
            TextRenderer.DrawText(g, "Bluetooth Chat", _titleFont, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            var subRect = new Rectangle((int)textLeft, (int)(25f * scale), Math.Max(0, Width - (int)textLeft), (int)(17f * scale));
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

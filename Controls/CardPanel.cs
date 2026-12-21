using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>Sidebar card with a rounded surface, title and optional right-aligned subtitle.</summary>
    public sealed class CardPanel : Panel
    {
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private readonly Font _titleFont = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _subtitleFont = new Font("Segoe UI", 8F, FontStyle.Regular, GraphicsUnit.Point);

        public string Title
        {
            get { return _title; }
            set { _title = value ?? string.Empty; Invalidate(); }
        }

        public string Subtitle
        {
            get { return _subtitle; }
            set { _subtitle = value ?? string.Empty; Invalidate(); }
        }

        public int CornerRadius { get; set; } = 14;

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Padding = new Padding(10, 42, 10, 10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float scale = IsHandleCreated ? DeviceDpi / 96f : 1f;
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0f, Width - 1f), Math.Max(0f, Height - 1f));
            float radius = CornerRadius * scale;

            using (GraphicsPath path = Theme.RoundRect(rect, radius))
            {
                using (var brush = new SolidBrush(Theme.Surface)) g.FillPath(brush, path);
                using (var pen = new Pen(Theme.Border, 1f)) g.DrawPath(pen, path);
            }

            int left = Padding.Left;
            var titleRect = new Rectangle(left, 10, Math.Max(0, Width - left - 12), 24);
            TextRenderer.DrawText(g, _title, _titleFont, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            if (!string.IsNullOrEmpty(_subtitle))
            {
                int titleWidth = TextRenderer.MeasureText(g, _title, _titleFont, new Size(int.MaxValue, 40),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                int subLeft = Math.Min(Width - 12, left + titleWidth + 8);
                var subRect = new Rectangle(subLeft, 10, Math.Max(0, Width - subLeft - 12), 24);
                TextRenderer.DrawText(g, _subtitle, _subtitleFont, subRect, Theme.TextFaint,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _subtitleFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>Compact status pill with a coloured dot, e.g. "● Listening · ch 15".</summary>
    public sealed class HealthPill : Control
    {
        private string _text = string.Empty;
        private Color _dotColor = Theme.TextFaint;
        private Color _fillColor = Theme.Surface2;
        private Color _pillBorder = Theme.Border;
        private readonly Font _font = Theme.Ui(8.25F, FontStyle.Bold);

        public override string Text
        {
            get { return _text; }
            set { value = value ?? string.Empty; if (_text != value) { _text = value; Invalidate(); } }
        }

        public Color DotColor
        {
            get { return _dotColor; }
            set { if (_dotColor != value) { _dotColor = value; Invalidate(); } }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { if (_fillColor != value) { _fillColor = value; Invalidate(); } }
        }

        public Color PillBorder
        {
            get { return _pillBorder; }
            set { if (_pillBorder != value) { _pillBorder = value; Invalidate(); } }
        }

        public HealthPill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        /// <summary>Minimum pixel width that shows the current text without ellipsis at the current DPI.</summary>
        public int MeasureDesiredWidth()
        {
            Size textSize = TextRenderer.MeasureText(_text ?? string.Empty, _font, new Size(4000, 200),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            float scale = IsHandleCreated ? DeviceDpi / 96f : 1f;
            return (int)Math.Ceiling(32f * scale) + textSize.Width;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float scale = IsHandleCreated ? DeviceDpi / 96f : 1f;
            var rect = new RectangleF(0.5f, 0.5f, Math.Max(0f, Width - 1f), Math.Max(0f, Height - 1f));
            using (GraphicsPath path = Theme.RoundRect(rect, rect.Height / 2f))
            {
                using (var brush = new SolidBrush(_fillColor)) g.FillPath(brush, path);
                using (var pen = new Pen(_pillBorder, 1f)) g.DrawPath(pen, path);
            }

            float dot = 7f * scale;
            var dotRect = new RectangleF(12f * scale, (Height - dot) / 2f, dot, dot);
            using (var brush = new SolidBrush(_dotColor)) g.FillEllipse(brush, dotRect);

            var textRect = new Rectangle((int)(24f * scale), 0, Math.Max(0, Width - (int)(32f * scale)), Height);
            Color textColor = _fillColor.A > 180 ? Theme.ContrastText(_fillColor) : Theme.Text;
            TextRenderer.DrawText(g, _text, _font, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _font.Dispose();
            base.Dispose(disposing);
        }
    }
}

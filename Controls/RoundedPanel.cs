using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>Rounded, optionally bordered panel used for surface cards and input shells.</summary>
    public class RoundedPanel : Panel
    {
        private Color _fillColor = Theme.Surface;
        private Color _borderColor = Theme.Border;
        private int _cornerRadius = 14;
        private bool _drawShadow;

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = Math.Max(0, value); Invalidate(); }
        }

        public bool DrawShadow
        {
            get { return _drawShadow; }
            set { _drawShadow = value; Invalidate(); }
        }

        public RoundedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float scale = IsHandleCreated ? DeviceDpi / 96f : 1f;
            float pad = DrawShadow ? 2f * scale : 0.5f;
            var rect = new RectangleF(pad, pad, Math.Max(0f, Width - pad * 2f - 1f), Math.Max(0f, Height - pad * 2f - 1f));
            float radius = CornerRadius * scale;

            using (GraphicsPath path = Theme.RoundRect(rect, radius))
            {
                if (_fillColor.A > 0)
                {
                    using (var brush = new SolidBrush(_fillColor)) g.FillPath(brush, path);
                }
                if (_borderColor.A > 0)
                {
                    using (var pen = new Pen(_borderColor, 1f)) g.DrawPath(pen, path);
                }
            }
        }
    }
}

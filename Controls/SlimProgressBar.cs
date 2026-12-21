using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>Thin rounded progress bar drawn in the theme colours (unlike the native ProgressBar).</summary>
    public sealed class SlimProgressBar : Control
    {
        private int _minimum;
        private int _maximum = 1000;
        private int _value;

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = Math.Max(value, _minimum + 1); Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
                if (_value == clamped) return;
                _value = clamped;
                Invalidate();
            }
        }

        public Color BarColor { get; set; } = Theme.Accent;
        public Color TrackColor { get; set; } = Theme.Surface3;
        public bool Vertical { get; set; }

        public SlimProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 8;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new RectangleF(0, 0, Width, Height);
            float radius = Vertical ? Width / 2f : Height / 2f;

            using (GraphicsPath track = Theme.RoundRect(rect, radius))
            using (var brush = new SolidBrush(TrackColor))
            {
                g.FillPath(brush, track);
            }

            int span = _maximum - _minimum;
            if (span <= 0 || _value <= _minimum) return;

            float fraction = Math.Max(0f, Math.Min(1f, (_value - _minimum) / (float)span));
            if (Vertical)
            {
                float h = Math.Max(4f, Height * fraction);
                var fill = new RectangleF(0, Height - h, Width, h);
                using (GraphicsPath path = Theme.RoundRect(fill, radius))
                using (var brush = new SolidBrush(BarColor)) g.FillPath(brush, path);
            }
            else
            {
                float w = Math.Max(Math.Min(Height, Width), Width * fraction);
                var fill = new RectangleF(0, 0, w, Height);
                using (GraphicsPath path = Theme.RoundRect(fill, radius))
                using (var brush = new SolidBrush(BarColor)) g.FillPath(brush, path);
            }
        }
    }
}

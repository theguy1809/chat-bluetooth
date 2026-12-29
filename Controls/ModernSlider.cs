using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>
    /// Owner-drawn monochrome slider with discrete stops. Used for the Demo Peer chess
    /// difficulty so the value fits the dark pill-and-card look of the game room.
    /// </summary>
    internal sealed class ModernSlider : Control
    {
        private int _minimum;
        private int _maximum = 4;
        private int _value = 2;
        private bool _dragging;
        private bool _hover;

        public event EventHandler ValueChanged;

        public ModernSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Size = new Size(180, 28);
            AccessibleRole = AccessibleRole.Slider;
            UpdateStyles();
        }

        public int Minimum
        {
            get { return _minimum; }
            set
            {
                _minimum = value;
                if (_maximum < _minimum) _maximum = _minimum;
                if (_value < _minimum) _value = _minimum;
                if (_value > _maximum) _value = _maximum;
                Invalidate();
            }
        }

        public int Maximum
        {
            get { return _maximum; }
            set
            {
                _maximum = Math.Max(value, _minimum);
                if (_value < _minimum) _value = _minimum;
                if (_value > _maximum) _value = _maximum;
                Invalidate();
            }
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
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private float ThumbRadius
        {
            get { return Math.Max(5f, Height * 0.23f); }
        }

        private float HorizontalPad
        {
            get { return ThumbRadius + 2f; }
        }

        private float Fraction
        {
            get
            {
                int span = _maximum - _minimum;
                if (span <= 0) return 0f;
                return Math.Max(0f, Math.Min(1f, (_value - _minimum) / (float)span));
            }
        }

        // ------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(Theme.Bg)) g.FillRectangle(bg, ClientRectangle);

            bool enabled = Enabled;
            float pad = HorizontalPad;
            float left = pad;
            float right = Math.Max(left + 1f, Width - pad);
            float length = right - left;
            float trackY = Height * 0.42f;
            float tickY = Height * 0.80f;
            float trackH = Math.Max(3.5f, Height * 0.14f);
            float thumbR = ThumbRadius;
            float thumbX = left + length * Fraction;

            Color trackColor = enabled ? Theme.Surface3 : Theme.BorderSoft;
            Color activeColor = enabled ? Theme.Accent : Theme.TextFaint;

            // Track
            var trackRect = new RectangleF(left, trackY - trackH / 2f, length, trackH);
            using (GraphicsPath path = Theme.RoundRect(trackRect, trackH / 2f))
            using (var brush = new SolidBrush(trackColor))
            {
                g.FillPath(brush, path);
            }

            // Filled part up to the thumb
            if (Fraction > 0f)
            {
                float fillW = Math.Max(trackH, thumbX - left);
                var fillRect = new RectangleF(left, trackY - trackH / 2f, Math.Min(length, fillW), trackH);
                using (GraphicsPath path = Theme.RoundRect(fillRect, trackH / 2f))
                using (var brush = new SolidBrush(activeColor))
                {
                    g.FillPath(brush, path);
                }
            }

            // Stop dots beneath the track
            int span = _maximum - _minimum;
            if (span > 0)
            {
                float dot = Math.Max(1.6f, Height * 0.055f);
                using (var on = new SolidBrush(enabled ? Theme.TextMuted : Theme.TextFaint))
                using (var off = new SolidBrush(Theme.Border))
                {
                    for (int i = _minimum; i <= _maximum; i++)
                    {
                        float t = (i - _minimum) / (float)span;
                        float x = left + length * t;
                        g.FillEllipse(i <= _value ? on : off, x - dot, tickY - dot, dot * 2f, dot * 2f);
                    }
                }
            }

            // Thumb
            if (Focused && enabled)
            {
                using (var ring = new Pen(Theme.TextMuted, 1.5f))
                    g.DrawEllipse(ring, thumbX - thumbR - 3f, trackY - thumbR - 3f,
                        (thumbR + 3f) * 2f, (thumbR + 3f) * 2f);
            }

            Color thumbColor = !enabled ? Theme.TextFaint : (_hover || _dragging ? Theme.Accent : Theme.Text);
            using (var brush = new SolidBrush(thumbColor))
                g.FillEllipse(brush, thumbX - thumbR, trackY - thumbR, thumbR * 2f, thumbR * 2f);

            if (enabled)
            {
                float inner = Math.Max(1.8f, thumbR * 0.32f);
                using (var brush = new SolidBrush(Theme.Bg))
                    g.FillEllipse(brush, thumbX - inner, trackY - inner, inner * 2f, inner * 2f);
            }
        }

        // ------------------------------------------------------------- input

        private void SetFromMouseX(int x)
        {
            float pad = HorizontalPad;
            float usable = Math.Max(1f, Width - pad * 2f);
            float t = Math.Max(0f, Math.Min(1f, (x - pad) / usable));
            int span = _maximum - _minimum;
            if (span <= 0) return;
            Value = _minimum + (int)Math.Round(t * span);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            Focus();
            _dragging = true;
            Capture = true;
            SetFromMouseX(e.X);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && (e.Button & MouseButtons.Left) != 0) SetFromMouseX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging) return;
            _dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _dragging)
            {
                _dragging = false;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                case Keys.Home:
                case Keys.End:
                case Keys.PageUp:
                case Keys.PageDown:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;

            int next = _value;
            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Down:
                    next = _value - 1;
                    break;
                case Keys.Right:
                case Keys.Up:
                    next = _value + 1;
                    break;
                case Keys.Home:
                    next = _minimum;
                    break;
                case Keys.End:
                    next = _maximum;
                    break;
                case Keys.PageDown:
                    next = _value - 1;
                    break;
                case Keys.PageUp:
                    next = _value + 1;
                    break;
                default:
                    return;
            }

            e.Handled = true;
            e.SuppressKeyPress = true;
            Value = next;
        }
    }
}

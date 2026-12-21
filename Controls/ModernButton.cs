using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    public enum ModernButtonStyle
    {
        Primary,
        Secondary,
        Ghost,
        Success,
        Danger
    }

    /// <summary>Vector-drawn glyphs instead of emoji fonts (GDI mangles colour emoji glyphs).</summary>
    public enum ButtonIcon
    {
        None,
        Smiley,
        Bell,
        BellMuted
    }

    /// <summary>Flat rounded button with hover/pressed/disabled states drawn in the dark theme.</summary>
    public sealed class ModernButton : Button
    {
        private bool _hover;
        private bool _pressed;
        private ModernButtonStyle _buttonStyle = ModernButtonStyle.Secondary;

        public ModernButtonStyle ButtonStyle
        {
            get { return _buttonStyle; }
            set { if (_buttonStyle != value) { _buttonStyle = value; Invalidate(); } }
        }

        public int CornerRadius { get; set; } = 8;
        public int HorizontalPadding { get; set; } = 8;

        private ButtonIcon _iconKind = ButtonIcon.None;
        public ButtonIcon IconKind
        {
            get { return _iconKind; }
            set { if (_iconKind != value) { _iconKind = value; Invalidate(); } }
        }

        public ModernButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            SetStyle(ControlStyles.SupportsTransparentBackColor, false);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            UseMnemonic = false;
            // Opaque background: WinForms' simulated transparency mis-blits at 125%/150% DPI,
            // leaving ghost pixels from elsewhere on the form. OnPaint fills the real surface.
            BackColor = Theme.Surface;
            Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        /// <summary>Colour painted behind the rounded corners: the nearest ancestor's surface colour.</summary>
        private Color ResolveSurfaceColor()
        {
            Control parent = Parent;
            while (parent != null)
            {
                var rounded = parent as RoundedPanel;
                if (rounded != null) return rounded.FillColor;

                if (parent is CardPanel) return Theme.Surface;

                if (parent.BackColor.A == 255) return parent.BackColor;
                parent = parent.Parent;
            }
            return Theme.Bg;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { if (_pressed) { _pressed = false; Invalidate(); } base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color surface = ResolveSurfaceColor();
            using (var surfaceBrush = new SolidBrush(surface))
                g.FillRectangle(surfaceBrush, ClientRectangle);

            float scale = IsHandleCreated ? DeviceDpi / 96f : 1f;
            float inset = 0.5f;
            var rect = new RectangleF(inset, inset, Math.Max(0f, Width - 1f), Math.Max(0f, Height - 1f));
            float radius = CornerRadius * scale;

            Color fill;
            Color border;
            Color text;
            bool hasBorder = true;

            switch (ButtonStyle)
            {
                case ModernButtonStyle.Primary:
                    fill = _pressed ? Theme.AccentDeep : (_hover ? Color.FromArgb(70, 143, 255) : Theme.Accent);
                    border = _pressed ? Theme.AccentDeep : Theme.AccentLight;
                    text = Theme.TextOnAccent;
                    break;
                case ModernButtonStyle.Success:
                    fill = _pressed ? Color.FromArgb(15, 118, 86) : (_hover ? Color.FromArgb(30, 170, 120) : Color.FromArgb(20, 140, 100));
                    border = Color.FromArgb(52, 211, 153);
                    text = Theme.TextOnAccent;
                    break;
                case ModernButtonStyle.Danger:
                    fill = _pressed ? Color.FromArgb(127, 29, 29) : (_hover ? Color.FromArgb(120, 38, 46) : Color.FromArgb(74, 30, 40));
                    border = _hover ? Theme.Red : Color.FromArgb(110, 48, 60);
                    text = Color.FromArgb(254, 202, 202);
                    break;
                case ModernButtonStyle.Ghost:
                    fill = _pressed ? Theme.Surface3 : (_hover ? Theme.Surface2 : surface);
                    border = _hover ? Theme.Border : surface;
                    text = Enabled ? Theme.Text : Theme.TextFaint;
                    hasBorder = _hover;
                    break;
                default:
                    fill = _pressed ? Theme.Surface3 : (_hover ? Theme.Surface3 : Theme.Surface2);
                    border = _hover ? Color.FromArgb(64, 88, 124) : Theme.Border;
                    text = Theme.Text;
                    break;
            }

            if (!Enabled)
            {
                if (ButtonStyle == ModernButtonStyle.Ghost)
                {
                    fill = surface;
                    border = surface;
                    text = Theme.TextFaint;
                    hasBorder = false;
                }
                else
                {
                    fill = ButtonStyle == ModernButtonStyle.Primary || ButtonStyle == ModernButtonStyle.Success
                        ? Theme.Surface2
                        : Color.FromArgb(18, 28, 44);
                    border = Theme.BorderSoft;
                    text = Theme.TextFaint;
                    hasBorder = true;
                }
            }

            if (fill.A > 0)
            {
                using (GraphicsPath path = Theme.RoundRect(rect, radius))
                using (var brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }
            }

            if (hasBorder && border.A > 0)
            {
                using (GraphicsPath path = Theme.RoundRect(rect, radius))
                using (var pen = new Pen(Focused && ShowFocusCues && Enabled ? Theme.AccentLight : border, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            if (_iconKind != ButtonIcon.None)
            {
                DrawIcon(g, _iconKind, text, Enabled, scale);
                return;
            }

            var textRect = new Rectangle(HorizontalPadding, 0, Math.Max(0, Width - HorizontalPadding * 2), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private void DrawIcon(Graphics g, ButtonIcon icon, Color color, bool enabled, float scale)
        {
            float s = Math.Min(Width, Height) * 0.46f;
            float cx = Width / 2f;
            float cy = Height / 2f;
            float penWidth = Math.Max(1.5f, 1.7f * scale);

            using (var pen = new Pen(color, penWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                if (icon == ButtonIcon.Smiley)
                {
                    var face = new RectangleF(cx - s, cy - s, s * 2f, s * 2f);
                    g.DrawEllipse(pen, face);

                    float eye = Math.Max(1.3f, 1.5f * scale);
                    float eyeY = cy - s * 0.28f;
                    using (var brush = new SolidBrush(color))
                    {
                        g.FillEllipse(brush, cx - s * 0.42f - eye / 2f, eyeY - eye / 2f, eye, eye);
                        g.FillEllipse(brush, cx + s * 0.42f - eye / 2f, eyeY - eye / 2f, eye, eye);
                    }

                    var mouth = new RectangleF(cx - s * 0.58f, cy - s * 0.42f, s * 1.16f, s * 1.08f);
                    g.DrawArc(pen, mouth, 28f, 124f);
                    return;
                }

                // Bell body: flat rim, shoulders, rounded top, flared skirt.
                float top = cy - s * 0.95f;
                float rim = cy + s * 0.55f;
                using (var path = new GraphicsPath())
                {
                    path.AddBezier(cx - s * 0.78f, rim,
                                   cx - s * 0.44f, rim - s * 0.28f,
                                   cx - s * 0.42f, rim - s * 0.48f,
                                   cx - s * 0.42f, rim - s * 0.78f);
                    path.AddBezier(cx - s * 0.42f, rim - s * 0.78f,
                                   cx - s * 0.42f, top + s * 0.20f,
                                   cx - s * 0.26f, top,
                                   cx, top);
                    path.AddBezier(cx, top,
                                   cx + s * 0.26f, top,
                                   cx + s * 0.42f, top + s * 0.20f,
                                   cx + s * 0.42f, rim - s * 0.78f);
                    path.AddBezier(cx + s * 0.42f, rim - s * 0.78f,
                                   cx + s * 0.42f, rim - s * 0.48f,
                                   cx + s * 0.44f, rim - s * 0.28f,
                                   cx + s * 0.78f, rim);
                    g.DrawPath(pen, path);
                }

                // Clapper.
                g.DrawArc(pen, cx - s * 0.24f, rim - s * 0.04f, s * 0.48f, s * 0.44f, 10f, 160f);

                if (icon == ButtonIcon.BellMuted)
                {
                    Color slashColor = enabled ? Theme.Red : color;
                    using (var slashPen = new Pen(slashColor, penWidth))
                    {
                        slashPen.StartCap = LineCap.Round;
                        slashPen.EndCap = LineCap.Round;
                        g.DrawLine(slashPen, cx - s * 0.92f, cy + s * 0.92f, cx + s * 0.92f, cy - s * 0.92f);
                    }
                }
            }
        }
    }
}

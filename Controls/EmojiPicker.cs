using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Threading;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>Emoji palette shown above the composer button in a borderless popup.</summary>
    internal static class EmojiPicker
    {
        public static void Show(Control anchor, Action<string> onPick)
        {
            if (anchor == null || onPick == null) return;

            var popup = new ToolStripDropDown
            {
                AutoClose = true,
                AutoSize = true,
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                BackColor = Theme.Surface,
                DropShadowEnabled = true
            };

            float scale = anchor.DeviceDpi > 0 ? anchor.DeviceDpi / 96f : 1f;
            var grid = new EmojiGrid(Theme.Emojis, onPick, () => popup.Close(), scale);

            var host = new ToolStripControlHost(grid)
            {
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                AutoSize = false,
                Size = grid.Size
            };
            popup.Items.Add(host);
            SynchronizationContext context = SynchronizationContext.Current;
            popup.Closed += (s, e) =>
            {
                // Dispose after the click message returns: ToolStripManager still references
                // the active popup during mouse routing and throws if it is already disposed.
                if (context != null)
                {
                    context.Post(_ => { try { if (!popup.IsDisposed) popup.Dispose(); } catch { } }, null);
                    return;
                }
                try { if (!popup.IsDisposed) popup.Dispose(); } catch { }
            };

            popup.Show(anchor, new Point(0, -6), ToolStripDropDownDirection.AboveLeft);
        }

        /// <summary>
        /// Grid of emoji drawn with GDI+ on a solid surface. Native buttons using GDI and a colour
        /// emoji font leave black boxes on some Windows builds, so everything is owner-drawn here.
        /// </summary>
        private sealed class EmojiGrid : Control
        {
            private const int Columns = 9;

            private readonly string[] _emojis;
            private readonly Action<string> _onPick;
            private readonly Action _close;
            private readonly Font _font;
            private readonly int _cell;
            private readonly int _pad;
            private readonly int _rows;
            private int _hover = -1;
            private int _pressed = -1;

            public EmojiGrid(string[] emojis, Action<string> onPick, Action close, float scale)
            {
                _emojis = emojis ?? new string[0];
                _onPick = onPick;
                _close = close;
                _cell = Math.Max(28, (int)Math.Round(40 * scale));
                _pad = Math.Max(6, (int)Math.Round(10 * scale));
                _rows = Math.Max(1, (_emojis.Length + Columns - 1) / Columns);
                _font = new Font("Segoe UI Emoji", 14.5F, FontStyle.Regular, GraphicsUnit.Point);

                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Surface;
                Cursor = Cursors.Hand;
                TabStop = false;

                Size = new Size(_pad * 2 + Columns * _cell, _pad * 2 + _rows * _cell);
            }

            private int CellAt(Point point)
            {
                int col = (point.X - _pad) / _cell;
                int row = (point.Y - _pad) / _cell;
                if (point.X < _pad || point.Y < _pad || col < 0 || col >= Columns || row < 0 || row >= _rows)
                    return -1;

                int index = row * Columns + col;
                return index >= 0 && index < _emojis.Length ? index : -1;
            }

            private Rectangle CellRect(int index)
            {
                int col = index % Columns;
                int row = index / Columns;
                return new Rectangle(_pad + col * _cell, _pad + row * _cell, _cell, _cell);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int index = CellAt(e.Location);
                if (index != _hover)
                {
                    _hover = index;
                    Invalidate();
                }
                base.OnMouseMove(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                if (_hover != -1 || _pressed != -1)
                {
                    _hover = -1;
                    _pressed = -1;
                    Invalidate();
                }
                base.OnMouseLeave(e);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    _pressed = CellAt(e.Location);
                    Invalidate();
                }
                base.OnMouseDown(e);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    int index = CellAt(e.Location);
                    bool pick = index >= 0 && index == _pressed;
                    _pressed = -1;
                    Invalidate();

                    if (pick)
                    {
                        try { _onPick(_emojis[index]); } catch { }
                        try { _close(); } catch { }
                    }
                }
                base.OnMouseUp(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                using (var back = new SolidBrush(Theme.Surface))
                    g.FillRectangle(back, ClientRectangle);

                using (var hoverBrush = new SolidBrush(Theme.Surface3))
                using (var pressedBrush = new SolidBrush(Theme.AccentSoft))
                using (var format = new StringFormat(StringFormat.GenericTypographic)
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
                })
                {
                    for (int i = 0; i < _emojis.Length; i++)
                    {
                        Rectangle cell = CellRect(i);
                        if (i == _pressed || i == _hover)
                        {
                            RectangleF inset = RectangleF.Inflate(cell, -2f, -2f);
                            using (GraphicsPath path = Theme.RoundRect(inset, 8f))
                                g.FillPath(i == _pressed ? pressedBrush : hoverBrush, path);
                        }

                        // Nudge the glyph down slightly: GDI+ reports extra leading above emoji.
                        var glyphRect = new RectangleF(cell.X, cell.Y + _cell * 0.08f, cell.Width, cell.Height);
                        g.DrawString(_emojis[i], _font, Brushes.White, glyphRect, format);
                    }
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _font.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}

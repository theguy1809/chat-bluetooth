using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>Owner-drawn dark pill dropdown used where the old ComboBox sat inside the chrome.</summary>
    internal sealed class ModernDropDown : Control
    {
        public sealed class ItemCollection : IEnumerable
        {
            private readonly ModernDropDown _owner;
            private readonly List<object> _items = new List<object>();

            internal ItemCollection(ModernDropDown owner) { _owner = owner; }

            public int Count { get { return _items.Count; } }
            public object this[int index] { get { return _items[index]; } }

            public int Add(object item)
            {
                _items.Add(item);
                _owner.OnItemsChanged();
                return _items.Count - 1;
            }

            public void Clear()
            {
                if (_items.Count == 0) return;
                _items.Clear();
                _owner.OnItemsChanged();
            }

            internal object Get(int index)
            {
                return index >= 0 && index < _items.Count ? _items[index] : null;
            }

            public IEnumerator GetEnumerator() { return _items.GetEnumerator(); }
        }

        private readonly ItemCollection _items;
        private int _selectedIndex = -1;
        private int _itemHeight = 28;
        private int _dropDownHeight = 240;
        private bool _hover;
        private bool _updating;
        private bool _pendingChange;
        private ToolStripDropDown _dropDown;
        private DropList _list;

        public event EventHandler SelectedIndexChanged;

        public ModernDropDown()
        {
            _items = new ItemCollection(this);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = Theme.Ui(9.5F, FontStyle.Regular);
            BackColor = Theme.InputBg;
            ForeColor = Theme.Text;
            Size = new Size(200, 34);
            AccessibleRole = AccessibleRole.ComboBox;
            UpdateStyles();
        }

        public ItemCollection Items { get { return _items; } }

        public int ItemHeight
        {
            get { return _itemHeight; }
            set { _itemHeight = Math.Max(18, value); }
        }

        public int DropDownHeight
        {
            get { return _dropDownHeight; }
            set { _dropDownHeight = Math.Max(48, value); }
        }

        public string PlaceholderText { get; set; }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = value >= 0 && value < _items.Count ? value : -1;
                if (next == _selectedIndex) return;
                _selectedIndex = next;
                if (_updating)
                {
                    _pendingChange = true;
                    return;
                }
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return _selectedIndex >= 0 ? _items.Get(_selectedIndex) : null; }
        }

        public void BeginUpdate() { _updating = true; }

        public void EndUpdate()
        {
            if (!_updating) return;
            _updating = false;
            Invalidate();
            if (_pendingChange)
            {
                _pendingChange = false;
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OnItemsChanged()
        {
            if (_selectedIndex >= _items.Count)
            {
                _selectedIndex = -1;
                if (_updating) _pendingChange = true;
            }
            if (!_updating) Invalidate();
        }

        // ------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = Theme.Bg;
            using (var bg = new SolidBrush(back)) g.FillRectangle(bg, ClientRectangle);

            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Math.Max(0f, r.Height / 2f);
            bool enabled = Enabled;

            Color fill = enabled ? (_hover ? Theme.Surface3 : Theme.Surface2) : Theme.Surface;
            Color border = !enabled ? Theme.BorderSoft : (_hover || Focused ? Theme.Accent : Theme.Border);
            Color fore = enabled ? Theme.Text : Theme.TextFaint;

            using (GraphicsPath path = Theme.RoundRect(r, radius))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(border, Focused && enabled ? 1.6f : 1f)) g.DrawPath(p, path);
            }

            float pad = Math.Max(10f, Height * 0.42f);
            float chevronZone = Math.Max(22f, Height * 0.78f);
            var textRect = new Rectangle((int)Math.Round(pad), 0, Math.Max(0, Width - (int)Math.Round(pad + chevronZone)), Height);
            object selected = SelectedItem;
            string text = selected != null ? selected.ToString() : (PlaceholderText ?? string.Empty);
            Color textColor = selected != null ? fore : Theme.TextFaint;
            TextRenderer.DrawText(g, text, Font, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            // Chevron
            float cx = Width - chevronZone * 0.56f;
            float cy = Height / 2f;
            float half = Math.Max(3.5f, Height * 0.105f);
            Color chev = enabled ? Theme.TextMuted : Theme.TextFaint;
            using (var pen = new Pen(chev, Math.Max(1.4f, 1.6f * (DeviceDpi > 0 ? DeviceDpi / 96f : 1f))))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - half, cy - half * 0.45f),
                    new PointF(cx, cy + half * 0.55f),
                    new PointF(cx + half, cy - half * 0.45f)
                });
            }
        }

        // -------------------------------------------------------------- input

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled) CloseDropDown();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            Focus();
            if (_dropDown != null && _dropDown.Visible) CloseDropDown();
            else OpenDropDown();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right ||
                key == Keys.Enter || key == Keys.Space || key == Keys.F4)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                e.Handled = true;
                int dir = e.KeyCode == Keys.Down ? 1 : -1;
                if (_dropDown != null && _dropDown.Visible) { _list.MoveHover(dir); return; }
                if (_items.Count == 0) return;
                int next = _selectedIndex < 0 ? (dir > 0 ? 0 : _items.Count - 1) : _selectedIndex + dir;
                if (next >= 0 && next < _items.Count) SelectedIndex = next;
            }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.F4)
            {
                e.Handled = true;
                if (_dropDown != null && _dropDown.Visible) CommitHover();
                else OpenDropDown();
            }
            else if (e.KeyCode == Keys.Escape && _dropDown != null && _dropDown.Visible)
            {
                e.Handled = true;
                CloseDropDown();
            }
        }

        private void OpenDropDown()
        {
            if (!Enabled || _items.Count == 0 || _dropDown != null) return;

            _list = new DropList(_items, _selectedIndex, ItemHeight, DropDownHeight, DeviceDpi > 0 ? DeviceDpi / 96f : 1f);
            int width = Width;
            for (int i = 0; i < _items.Count; i++)
            {
                string s = _items[i] != null ? _items[i].ToString() : string.Empty;
                int need = TextRenderer.MeasureText(s, Font, new Size(4000, 100),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + (int)Math.Round(52 * _list.UiScale);
                if (need > width) width = need;
            }
            width = Math.Min(width, Math.Max(Width, 560));
            _list.Size = new Size(width, _list.MeasureHeight());
            _list.Chosen += OnListChosen;
            _list.Cancelled += OnListCancelled;

            _dropDown = new ToolStripDropDown
            {
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                AutoSize = false,
                AutoClose = true,
                DropShadowEnabled = true,
                BackColor = Theme.Surface
            };
            var host = new ToolStripControlHost(_list)
            {
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                AutoSize = false,
                Size = _list.Size
            };
            _dropDown.Items.Add(host);
            _dropDown.Size = _list.Size;
            ToolStripDropDown opened = _dropDown;
            opened.Closed += (s, e) => OnDropDownClosed(opened);
            opened.Show(this, new Point(0, Height + 4));
            _list.Focus();
        }

        private void OnListChosen(int index)
        {
            SelectedIndex = index;
            CloseDropDown();
        }

        private void OnListCancelled()
        {
            CloseDropDown();
        }

        private void CommitHover()
        {
            if (_list == null) return;
            int idx = _list.HoverIndex;
            if (idx >= 0) SelectedIndex = idx;
            CloseDropDown();
        }

        private void CloseDropDown()
        {
            ToolStripDropDown d = _dropDown;
            if (d == null) return;
            _dropDown = null;
            _list = null;
            try { d.Close(); } catch { }
            DisposeDropDownLater(d);
            if (!IsDisposed) Invalidate();
        }

        private void OnDropDownClosed(ToolStripDropDown closed)
        {
            if (closed == null) return;
            if (ReferenceEquals(_dropDown, closed))
            {
                _dropDown = null;
                _list = null;
            }
            DisposeDropDownLater(closed);
            if (!IsDisposed) Invalidate();
        }

        /// <summary>
        /// Disposes a closed ToolStripDropDown after the current Windows message. ToolStripManager
        /// still holds the active popup while mouse messages are being routed; disposing it inside
        /// that same click throws ObjectDisposedException and closes the app.
        /// </summary>
        private static void DisposeDropDownLater(ToolStripDropDown dropDown)
        {
            if (dropDown == null || dropDown.IsDisposed) return;

            SynchronizationContext context = SynchronizationContext.Current;
            if (context != null)
            {
                context.Post(_ =>
                {
                    try { if (!dropDown.IsDisposed) dropDown.Dispose(); } catch { }
                }, null);
                return;
            }

            try { if (!dropDown.IsDisposed) dropDown.Dispose(); } catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) CloseDropDown();
            base.Dispose(disposing);
        }

        private sealed class DropList : Control
        {
            private const int Pad = 6;
            private readonly ItemCollection _items;
            private readonly int _itemHeight;
            private readonly int _maxHeight;
            private readonly float _scale;
            private int _hoverIndex;
            private readonly Font _font;

            public event Action<int> Chosen;
            public event Action Cancelled;

            public DropList(ItemCollection items, int selected, int itemHeight, int maxHeight, float scale)
            {
                _items = items;
                _itemHeight = itemHeight;
                _maxHeight = maxHeight;
                _scale = scale;
                _hoverIndex = selected;
                _font = Theme.Ui(9.5F, FontStyle.Regular);
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                         ControlStyles.Selectable, true);
                TabStop = true;
                BackColor = Theme.Surface;
                UpdateStyles();
            }

            public float UiScale { get { return _scale; } }
            public int HoverIndex { get { return _hoverIndex; } }

            public int MeasureHeight()
            {
                int rows = Math.Max(1, Math.Min(_items.Count, Math.Max(1, (_maxHeight - Pad * 2) / Math.Max(1, _itemHeight))));
                return rows * _itemHeight + Pad * 2;
            }

            private int Sc(int v) { return (int)Math.Round(v * _scale); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Theme.Surface);
                RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                using (GraphicsPath path = Theme.RoundRect(outer, Sc(12)))
                using (var p = new Pen(Theme.Border)) g.DrawPath(p, path);

                int visible = Math.Max(1, (Height - Pad * 2) / Math.Max(1, _itemHeight));
                int first = 0;
                if (_hoverIndex >= visible) first = _hoverIndex - visible + 1;
                if (first > Math.Max(0, _items.Count - visible)) first = Math.Max(0, _items.Count - visible);

                for (int row = 0; row < visible; row++)
                {
                    int index = first + row;
                    if (index >= _items.Count) break;
                    Rectangle rowRect = new Rectangle(Sc(4), Pad + row * _itemHeight, Width - Sc(8), _itemHeight);
                    bool hot = index == _hoverIndex;
                    if (hot)
                    {
                        using (GraphicsPath rp = Theme.RoundRect(new RectangleF(rowRect.X, rowRect.Y + Sc(1), rowRect.Width, rowRect.Height - Sc(2)), Sc(8)))
                        using (var b = new SolidBrush(Theme.Surface3)) g.FillPath(b, rp);
                    }
                    string text = _items[index] != null ? _items[index].ToString() : string.Empty;
                    var textRect = new Rectangle(rowRect.X + Sc(12), rowRect.Y, Math.Max(0, rowRect.Width - Sc(20)), rowRect.Height);
                    TextRenderer.DrawText(g, text, _font, textRect, hot ? Theme.Text : Theme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int index = IndexAt(e.Y);
                if (index >= 0 && index != _hoverIndex) { _hoverIndex = index; Invalidate(); }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                int index = IndexAt(e.Y);
                if (index >= 0) Chosen?.Invoke(index);
            }

            private int IndexAt(int y)
            {
                int row = (y - Pad) / Math.Max(1, _itemHeight);
                if (row < 0 || row >= _items.Count) return -1;
                // Account for scrolling when more rows exist than fit.
                int visible = Math.Max(1, (Height - Pad * 2) / Math.Max(1, _itemHeight));
                int first = 0;
                if (_hoverIndex >= visible) first = _hoverIndex - visible + 1;
                if (first > Math.Max(0, _items.Count - visible)) first = Math.Max(0, _items.Count - visible);
                int index = first + row;
                return index < _items.Count ? index : -1;
            }

            public void MoveHover(int dir)
            {
                if (_items.Count == 0) return;
                int next = _hoverIndex < 0 ? (dir > 0 ? 0 : _items.Count - 1) : _hoverIndex + dir;
                if (next < 0) next = 0;
                if (next >= _items.Count) next = _items.Count - 1;
                if (next != _hoverIndex) { _hoverIndex = next; Invalidate(); }
            }

            protected override bool IsInputKey(Keys keyData)
            {
                Keys key = keyData & Keys.KeyCode;
                if (key == Keys.Up || key == Keys.Down || key == Keys.Enter || key == Keys.Escape)
                    return true;
                return base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Down) { e.Handled = true; MoveHover(1); }
                else if (e.KeyCode == Keys.Up) { e.Handled = true; MoveHover(-1); }
                else if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    if (_hoverIndex >= 0) Chosen?.Invoke(_hoverIndex);
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    Cancelled?.Invoke();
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

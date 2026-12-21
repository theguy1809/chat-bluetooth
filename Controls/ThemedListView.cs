using System;
using System.Drawing;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>Owner-drawn ListView (Details view) styled for the dark theme.</summary>
    public sealed class ThemedListView : ListView
    {
        private readonly Font _headerFont = new Font("Segoe UI", 8F, FontStyle.Bold, GraphicsUnit.Point);

        public ThemedListView()
        {
            OwnerDraw = true;
            View = View.Details;
            FullRowSelect = true;
            MultiSelect = false;
            HideSelection = false;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            using (var bg = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(bg, e.Bounds);
            using (var line = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

            var rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height - 2);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, _headerFont, rect, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            e.DrawDefault = false;
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            Color bg = e.Item.Selected ? Theme.Selection : Theme.Surface;
            using (var brush = new SolidBrush(bg)) e.Graphics.FillRectangle(brush, e.Bounds);
            using (var line = new Pen(Theme.WithAlpha(Theme.BorderSoft, 130)))
                e.Graphics.DrawLine(line, e.Bounds.Left + 6, e.Bounds.Bottom - 1, e.Bounds.Right - 6, e.Bounds.Bottom - 1);
            e.DrawDefault = false;
        }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            bool selected = e.Item.Selected;
            Color color;
            if (selected) color = Theme.Text;
            else if (e.Item.ForeColor != ForeColor && e.Item.ForeColor != SystemColors.WindowText) color = e.Item.ForeColor;
            else color = e.ColumnIndex == 0 ? Theme.Text : Theme.TextMuted;

            Font font = e.Item.Font ?? Font;
            var rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font, rect, color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            e.DrawDefault = false;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            FitLastColumn();
        }

        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            FitLastColumn();
        }

        private bool _columnsScaled;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ScaleColumns();
            FitLastColumn();
        }

        /// <summary>ListView column widths are not auto-scaled by WinForms, so scale them once for the current DPI.</summary>
        private void ScaleColumns()
        {
            if (_columnsScaled || !IsHandleCreated || DeviceDpi <= 0) return;
            _columnsScaled = true;

            float scale = DeviceDpi / 96f;
            if (Math.Abs(scale - 1f) < 0.01f) return;

            foreach (ColumnHeader column in Columns)
                column.Width = Math.Max(40, (int)Math.Round(column.Width * scale));
        }

        /// <summary>Re-stretches the final column after column widths or language changed.</summary>
        public void RefreshColumns()
        {
            FitLastColumn();
            Invalidate();
        }

        /// <summary>Stretches the final column across any leftover header tail so no white strip shows.</summary>
        private void FitLastColumn()
        {
            if (!IsHandleCreated || Columns.Count == 0 || ClientSize.Width <= 0) return;

            int used = 0;
            for (int i = 0; i < Columns.Count - 1; i++) used += Columns[i].Width;
            int lastWidth = Math.Max(56, ClientSize.Width - used);
            if (Columns[Columns.Count - 1].Width != lastWidth)
                Columns[Columns.Count - 1].Width = lastWidth;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _headerFont.Dispose();
            base.Dispose(disposing);
        }
    }
}

using System.Drawing;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>StatusStrip rendered in the dark theme (no system gradient or bright border).</summary>
    public sealed class ThemedStatusStrip : StatusStrip
    {
        public ThemedStatusStrip()
        {
            BackColor = Theme.Header;
            ForeColor = Theme.TextMuted;
            SizingGrip = false;
            Renderer = new DarkRenderer();
            Padding = new Padding(8, 0, 8, 0);
        }

        private sealed class DarkRenderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using (var brush = new SolidBrush(Theme.Header)) e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var pen = new Pen(Theme.BorderSoft))
                    e.Graphics.DrawLine(pen, 0, 0, e.ToolStrip.Width, 0);
            }
        }
    }
}

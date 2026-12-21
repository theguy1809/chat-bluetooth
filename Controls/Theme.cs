using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BluetoothChat.Controls
{
    /// <summary>Colours, fonts and drawing helpers shared by the custom controls.</summary>
    internal static class Theme
    {
        // Surfaces
        public static readonly Color Bg = Color.FromArgb(10, 15, 24);            // window / sidebar backdrop
        public static readonly Color Header = Color.FromArgb(11, 17, 28);        // top bar
        public static readonly Color ChatBg = Color.FromArgb(13, 20, 32);        // transcript card
        public static readonly Color Surface = Color.FromArgb(18, 27, 42);       // cards
        public static readonly Color Surface2 = Color.FromArgb(24, 36, 55);      // raised / hover
        public static readonly Color Surface3 = Color.FromArgb(33, 48, 72);      // active / chips
        public static readonly Color InputBg = Color.FromArgb(14, 22, 36);
        public static readonly Color Border = Color.FromArgb(37, 53, 78);
        public static readonly Color BorderSoft = Color.FromArgb(27, 41, 62);
        public static readonly Color Selection = Color.FromArgb(27, 48, 80);

        // Text
        public static readonly Color Text = Color.FromArgb(232, 239, 249);
        public static readonly Color TextMuted = Color.FromArgb(143, 160, 184);
        public static readonly Color TextFaint = Color.FromArgb(96, 115, 141);
        public static readonly Color TextOnAccent = Color.FromArgb(248, 250, 255);

        // Accents & status
        public static readonly Color Accent = Color.FromArgb(59, 130, 246);
        public static readonly Color AccentLight = Color.FromArgb(96, 165, 250);
        public static readonly Color AccentDark = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentDeep = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentSoft = Color.FromArgb(22, 44, 78);
        public static readonly Color Green = Color.FromArgb(52, 211, 153);
        public static readonly Color GreenDeep = Color.FromArgb(22, 101, 72);
        public static readonly Color Amber = Color.FromArgb(251, 191, 36);
        public static readonly Color Red = Color.FromArgb(248, 113, 113);
        public static readonly Color RedDeep = Color.FromArgb(127, 29, 29);
        public static readonly Color LinkBlue = Color.FromArgb(125, 211, 252);

        // Bubbles
        public static readonly Color BubbleOther = Color.FromArgb(27, 40, 60);
        public static readonly Color BubbleOtherBorder = Color.FromArgb(43, 61, 88);
        public static readonly Color BubbleHistory = Color.FromArgb(20, 31, 47);
        public static readonly Color BubbleOwnBorder = Color.FromArgb(96, 165, 250);

        /// <summary>Avatar / sender-name colours, picked deterministically from the sender name.</summary>
        public static readonly Color[] SenderPalette =
        {
            Color.FromArgb(245, 158, 11),   // amber
            Color.FromArgb(52, 211, 153),   // emerald
            Color.FromArgb(244, 114, 182),  // pink
            Color.FromArgb(167, 139, 250),  // violet
            Color.FromArgb(34, 211, 238),   // cyan
            Color.FromArgb(251, 146, 60),   // orange
            Color.FromArgb(163, 230, 53),   // lime
            Color.FromArgb(96, 165, 250)    // sky
        };

        public static readonly string[] Emojis =
        {
            "😀", "😃", "😄", "😁", "😆", "😅", "😂", "🙂", "🙃", "😉", "😊", "😍",
            "🥰", "😘", "😋", "😎", "🤩", "🥳", "😏", "😢", "😭", "😤", "😱", "🤔",
            "🤗", "🤫", "😴", "🤯", "😇", "🥶", "😈", "👻", "👍", "👎", "👌", "✌️",
            "🤞", "🤝", "👏", "🙌", "🙏", "💪", "👋", "🫡", "❤️", "🧡", "💛", "💚",
            "💙", "💜", "🔥", "✨", "🎉", "🎈", "💯", "⭐", "☕", "🍕", "🎵", "📷",
            "📎", "📁", "💻", "📱", "🚀", "🌙", "☀️", "🌈", "🍀", "⚡", "✅", "❌"
        };

        public static Font Ui(float points, FontStyle style = FontStyle.Regular)
        {
            return new Font("Segoe UI", points, style, GraphicsUnit.Point);
        }

        public static Color WithAlpha(Color color, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color.R, color.G, color.B);
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            radius = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
            return RoundRect(rect, radius, radius, radius, radius);
        }

        /// <summary>Rounded rectangle with independent corner radii (tl, tr, br, bl).</summary>
        public static GraphicsPath RoundRect(RectangleF r, float topLeft, float topRight, float bottomRight, float bottomLeft)
        {
            float max = Math.Min(r.Width, r.Height) / 2f;
            float tl = ClampCorner(topLeft, max);
            float tr = ClampCorner(topRight, max);
            float br = ClampCorner(bottomRight, max);
            float bl = ClampCorner(bottomLeft, max);

            var path = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0) return path;

            path.AddArc(r.X, r.Y, tl * 2, tl * 2, 180, 90);
            path.AddArc(r.Right - tr * 2, r.Y, tr * 2, tr * 2, 270, 90);
            path.AddArc(r.Right - br * 2, r.Bottom - br * 2, br * 2, br * 2, 0, 90);
            path.AddArc(r.X, r.Bottom - bl * 2, bl * 2, bl * 2, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static float ClampCorner(float value, float max)
        {
            return Math.Max(0f, Math.Min(value, max));
        }

        /// <summary>Chat bubble outline: sharp-ish corner at the speaker's side, round elsewhere.</summary>
        public static GraphicsPath BubblePath(RectangleF r, float radius, bool own)
        {
            float tail = Math.Max(3f, radius * 0.32f);
            return own
                ? RoundRect(r, radius, radius, tail, radius)
                : RoundRect(r, radius, radius, radius, tail);
        }

        public static Color SenderColor(string sender)
        {
            if (string.IsNullOrEmpty(sender)) return SenderPalette[0];
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in sender.Trim().ToLowerInvariant())
                {
                    hash ^= c;
                    hash *= 16777619;
                }
                return SenderPalette[hash % (uint)SenderPalette.Length];
            }
        }

        public static Color Darken(Color c, float amount)
        {
            amount = Math.Max(0f, Math.Min(1f, amount));
            return Color.FromArgb(c.A,
                (int)(c.R * (1f - amount)),
                (int)(c.G * (1f - amount)),
                (int)(c.B * (1f - amount)));
        }
    }
}

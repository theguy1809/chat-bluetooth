using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BluetoothChat.Controls
{
    /// <summary>Colours, fonts and drawing helpers shared by the custom controls.</summary>
    internal static class Theme
    {
        // Calm graphite surfaces with a single muted steel-blue accent.
        public static readonly Color Bg = Color.FromArgb(16, 18, 21);            // window / sidebar backdrop
        public static readonly Color Header = Color.FromArgb(18, 20, 24);        // top bar
        public static readonly Color ChatBg = Color.FromArgb(20, 23, 27);        // transcript card
        public static readonly Color Surface = Color.FromArgb(25, 28, 33);       // cards
        public static readonly Color Surface2 = Color.FromArgb(33, 37, 44);      // raised / hover
        public static readonly Color Surface3 = Color.FromArgb(43, 48, 57);      // active / chips
        public static readonly Color InputBg = Color.FromArgb(21, 24, 29);
        public static readonly Color Border = Color.FromArgb(48, 54, 64);
        public static readonly Color BorderSoft = Color.FromArgb(35, 40, 48);
        public static readonly Color Selection = Color.FromArgb(45, 61, 82);

        // Text
        public static readonly Color Text = Color.FromArgb(228, 231, 236);
        public static readonly Color TextMuted = Color.FromArgb(152, 160, 173);
        public static readonly Color TextFaint = Color.FromArgb(104, 113, 127);
        public static readonly Color TextOnAccent = Color.FromArgb(245, 247, 250);

        // Accents & status
        public static readonly Color Accent = Color.FromArgb(78, 113, 150);
        public static readonly Color AccentLight = Color.FromArgb(143, 178, 214);
        public static readonly Color AccentDark = Color.FromArgb(62, 94, 128);
        public static readonly Color AccentDeep = Color.FromArgb(52, 80, 108);
        public static readonly Color AccentSoft = Color.FromArgb(37, 51, 68);
        public static readonly Color Green = Color.FromArgb(111, 174, 143);
        public static readonly Color GreenDeep = Color.FromArgb(43, 97, 76);
        public static readonly Color Amber = Color.FromArgb(201, 160, 91);
        public static readonly Color Red = Color.FromArgb(201, 106, 106);
        public static readonly Color RedDeep = Color.FromArgb(111, 39, 42);
        public static readonly Color LinkBlue = Color.FromArgb(143, 178, 214);

        // Bubbles
        public static readonly Color BubbleOther = Color.FromArgb(33, 38, 46);
        public static readonly Color BubbleOtherBorder = Color.FromArgb(49, 56, 68);
        public static readonly Color BubbleHistory = Color.FromArgb(26, 30, 36);
        public static readonly Color BubbleOwnBorder = Color.FromArgb(100, 138, 176);

        /// <summary>Avatar / sender-name colours, picked deterministically from the sender name.</summary>
        public static readonly Color[] SenderPalette =
        {
            Color.FromArgb(176, 138, 78),   // amber
            Color.FromArgb(103, 158, 128),  // green
            Color.FromArgb(172, 123, 140),  // rose
            Color.FromArgb(140, 126, 184),  // violet
            Color.FromArgb(96, 155, 170),   // teal
            Color.FromArgb(184, 126, 90),   // orange
            Color.FromArgb(140, 155, 100),  // olive
            Color.FromArgb(112, 143, 184)   // blue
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

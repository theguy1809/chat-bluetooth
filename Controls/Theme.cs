using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>
    /// Monochrome, Apple-inspired design tokens. Pure black backdrop, layered dark greys for
    /// cards and controls, white primary actions and one soft semibold type scale.
    /// </summary>
    internal static class Theme
    {
        // Surfaces (pure black backdrop, layered neutral greys)
        public static readonly Color Bg = Color.FromArgb(0, 0, 0);              // window / sidebar backdrop
        public static readonly Color Header = Color.FromArgb(0, 0, 0);          // top bar
        public static readonly Color ChatBg = Color.FromArgb(14, 14, 14);       // transcript card
        public static readonly Color Surface = Color.FromArgb(24, 24, 24);      // cards / sheets
        public static readonly Color Surface2 = Color.FromArgb(36, 36, 36);     // raised / controls
        public static readonly Color Surface3 = Color.FromArgb(56, 56, 56);     // active / hover
        public static readonly Color InputBg = Color.FromArgb(28, 28, 28);      // fields
        public static readonly Color Border = Color.FromArgb(56, 56, 56);
        public static readonly Color BorderSoft = Color.FromArgb(36, 36, 36);
        public static readonly Color Selection = Color.FromArgb(62, 62, 62);

        // Text
        public static readonly Color Text = Color.FromArgb(245, 245, 245);
        public static readonly Color TextMuted = Color.FromArgb(160, 160, 160);
        public static readonly Color TextFaint = Color.FromArgb(108, 108, 108);
        public static readonly Color TextOnAccent = Color.FromArgb(0, 0, 0);

        // Accents & status (strictly greyscale: white marks the active/positive state)
        public static readonly Color Accent = Color.FromArgb(255, 255, 255);
        public static readonly Color AccentLight = Color.FromArgb(245, 245, 245);
        public static readonly Color AccentDark = Color.FromArgb(214, 214, 214);
        public static readonly Color AccentDeep = Color.FromArgb(190, 190, 190);
        public static readonly Color AccentSoft = Color.FromArgb(46, 46, 46);
        public static readonly Color Green = Color.FromArgb(255, 255, 255);
        public static readonly Color GreenDeep = Color.FromArgb(82, 82, 82);
        public static readonly Color Amber = Color.FromArgb(190, 190, 190);
        public static readonly Color Red = Color.FromArgb(232, 232, 232);
        public static readonly Color RedDeep = Color.FromArgb(72, 72, 72);
        public static readonly Color LinkBlue = Color.FromArgb(245, 245, 245);

        // Bubbles
        public static readonly Color BubbleOther = Color.FromArgb(30, 30, 30);
        public static readonly Color BubbleOtherBorder = Color.FromArgb(48, 48, 48);
        public static readonly Color BubbleHistory = Color.FromArgb(21, 21, 21);
        public static readonly Color BubbleOwnBorder = Color.FromArgb(245, 245, 245);

        /// <summary>Greyscale avatar / sender tones, picked deterministically from the sender name.</summary>
        public static readonly Color[] SenderPalette =
        {
            Color.FromArgb(245, 245, 245),  // white
            Color.FromArgb(209, 209, 209),  // silver
            Color.FromArgb(178, 178, 178),  // light grey
            Color.FromArgb(226, 226, 226),  // mist
            Color.FromArgb(160, 160, 160),  // mid grey
            Color.FromArgb(232, 232, 232),  // pale
            Color.FromArgb(190, 190, 190),  // ash
            Color.FromArgb(200, 200, 200)   // stone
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

        // Always use one variable-capable family and request its bold weight. Separate
        // "Segoe UI Semibold" families render as a substituted face on some Windows builds.
        private static readonly string RegularFamily = ResolveFamily("Segoe UI Variable Text", "Segoe UI");

        private static string ResolveFamily(params string[] candidates)
        {
            try
            {
                using (var installed = new InstalledFontCollection())
                {
                    var names = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (FontFamily family in installed.Families) names.Add(family.Name);
                    foreach (string candidate in candidates)
                    {
                        if (names.Contains(candidate)) return candidate;
                    }
                }
            }
            catch
            {
                // Font enumeration is best-effort; the Segoe UI fallback always exists on Windows.
            }
            return "Segoe UI";
        }

        /// <summary>Single type helper so every control picks up the Apple-like semibold hierarchy.</summary>
        public static Font Ui(float points, FontStyle style = FontStyle.Regular)
        {
            return new Font(RegularFamily, points, style, GraphicsUnit.Point);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>Paints the native caption in pure black with light text so it blends into the app chrome.</summary>
        public static void ApplyDarkTitleBar(Form form)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                int enabled = 1;
                if (DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));

                // Windows 11 caption colour overrides (COLORREF is 0x00BBGGRR). Older builds ignore these.
                int caption = 0x00000000; // black
                int captionText = 0x00F5F5F5; // near-white (#F5F5F5)
                DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int));
                DwmSetWindowAttribute(form.Handle, 36, ref captionText, sizeof(int));
            }
            catch
            {
                // Cosmetic only.
            }
        }

        /// <summary>Black or white text for legible labels on any greyscale swatch.</summary>
        public static Color ContrastText(Color color)
        {
            int luminance = (color.R * 299 + color.G * 587 + color.B * 114) / 1000;
            return luminance >= 150 ? Color.FromArgb(0, 0, 0) : Color.FromArgb(255, 255, 255);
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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>
    /// Owner-drawn, scrollable chat transcript: bubbles, avatars, sender colours, link hits,
    /// image previews, file cards, system pills and smart auto-scroll (no native scrollbar).
    /// All coordinates in LayoutItem / HitTarget are content coordinates (y = 0 at the top of
    /// the transcript); painting subtracts _scroll.
    /// </summary>
    public sealed class ChatView : Control
    {
        public event Action<bool> UnseenChanged;
        public event Action<string> Notice;
        /// <summary>Raised when the user clicks Retry on a failed outgoing file card.</summary>
        public event Action<ChatMessage> RetryRequested;

        public string EmptyTitle { get; set; } = Loc.EmptyPublicTitle;
        public string EmptySubtitle { get; set; } = string.Empty;
        public bool HasUnseen { get { return _hasUnseen; } }

        private enum HitKind { Link, FileOpen, FileShow, FileRetry }

        private sealed class WrappedLine
        {
            public string Text;
            public int Start;
            public int Width;
        }

        private sealed class HitTarget
        {
            public RectangleF Bounds;
            public HitKind Kind;
            public string Value;
            public ChatMessage Message;
        }

        private sealed class FileAction
        {
            public string Label;
            public RectangleF Rect;
            public HitKind Kind;
            public string Value;
        }

        private sealed class LayoutItem
        {
            public ChatMessage Message;
            public bool Own;
            public bool IsHistory;
            public bool IsFile;
            public bool IsError;
            public RectangleF Bounds;
            public RectangleF BubbleRect;
            public RectangleF AvatarRect;
            public RectangleF TextRect;
            public RectangleF MetaRect;
            public List<WrappedLine> Lines;
            public IReadOnlyList<TextLink> Links;
            // file bubbles
            public bool FileExists;
            public bool HasThumb;
            public Image ThumbImage;
            public RectangleF ThumbRect;
            public RectangleF BadgeRect;
            public RectangleF NameRect;
            public RectangleF FileMetaRect;
            public string FileName;
            public string ExtLabel;
            public Color ExtColor;
            public List<FileAction> Actions;
            // notice pills
            public int NoticePadX;
            public int NoticePadY;
        }

        private const TextFormatFlags NoPadFlags =
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

        private readonly List<ChatMessage> _messages = new List<ChatMessage>();
        private readonly List<LayoutItem> _layout = new List<LayoutItem>();
        private readonly List<HitTarget> _hits = new List<HitTarget>();
        private readonly Dictionary<string, Image> _thumbs = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _thumbLoading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _thumbFailed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly Font _textFont = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _boldFont = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _metaBoldFont = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _metaFont = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _smallFont = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font _actionFont = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _extFont = new Font("Segoe UI", 7.25F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _avatarFont = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _emptyTitleFont = new Font("Segoe UI", 13.5F, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font _emptySubFont = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

        private int _scroll;
        private int _contentHeight;
        private int _lastWidth;
        private int _lastHeight;
        private float _scale = 1f;
        private int _textLineH = 18;
        private int _smallLineH = 16;
        private bool _hasUnseen;

        private bool _draggingScroll;
        private int _scrollDragOffset;
        private bool _hoverScroll;

        public ChatView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Theme.ChatBg;
            TabStop = true;
        }

        // ------------------------------------------------------------ public API

        public static bool IsImageFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".png":
                case ".jpg":
                case ".jpeg":
                case ".bmp":
                case ".gif":
                case ".tif":
                case ".tiff":
                    return true;
                default:
                    return false;
            }
        }

        private static string ExtensionLabel(string fileName, string path)
        {
            string ext = Path.GetExtension(string.IsNullOrEmpty(fileName) ? (path ?? string.Empty) : fileName);
            if (!string.IsNullOrEmpty(ext)) ext = ext.TrimStart('.');
            if (string.IsNullOrEmpty(ext)) return Loc.FileBadgeFallback;
            ext = ext.ToUpperInvariant();
            return ext.Length > 4 ? ext.Substring(0, 4) : ext;
        }

        private static Color ExtensionColor(string fileName, string path)
        {
            string ext = Path.GetExtension(string.IsNullOrEmpty(fileName) ? (path ?? string.Empty) : fileName).ToLowerInvariant();
            switch (ext)
            {
                case ".png":
                case ".jpg":
                case ".jpeg":
                case ".bmp":
                case ".gif":
                case ".tif":
                case ".tiff":
                case ".webp":
                    return Color.FromArgb(15, 118, 110);   // teal - image
                case ".pdf":
                    return Color.FromArgb(190, 50, 62);    // red - PDF
                case ".zip":
                case ".rar":
                case ".7z":
                case ".tar":
                case ".gz":
                    return Color.FromArgb(180, 116, 22);   // amber - archive
                case ".txt":
                case ".md":
                case ".csv":
                case ".doc":
                case ".docx":
                case ".xls":
                case ".xlsx":
                case ".ppt":
                case ".pptx":
                case ".log":
                case ".json":
                case ".xml":
                    return Color.FromArgb(37, 99, 235);    // blue - document
                case ".mp3":
                case ".wav":
                case ".mp4":
                case ".mov":
                case ".avi":
                case ".mkv":
                    return Color.FromArgb(124, 58, 237);   // violet - media
                case ".exe":
                case ".msi":
                case ".bat":
                case ".cmd":
                case ".ps1":
                    return Color.FromArgb(100, 110, 128);  // slate - program/script
                default:
                    return Color.FromArgb(71, 105, 150);
            }
        }

        public void AddMessage(ChatMessage message)
        {
            if (message == null || _messages == null) return;

            if (message.Kind == ChatMessageKind.FileUpdate)
            {
                if (ApplyFileUpdate(message))
                {
                    bool near = IsNearBottom();
                    RebuildLayout(near);
                }
                return;
            }

            bool wasNearBottom = _layout.Count == 0 || IsNearBottom();
            bool unreadKind = message.Kind == ChatMessageKind.Text ||
                              message.Kind == ChatMessageKind.File ||
                              message.Kind == ChatMessageKind.History;
            bool follow = message.IsOutgoing || !unreadKind || wasNearBottom;

            _messages.Add(message);
            RebuildLayout(follow);

            if (!follow && unreadKind) SetUnseen(true);
        }

        /// <summary>Used when the full peer list is re-rendered (not normally needed).</summary>
        public void ClearMessages()
        {
            _messages.Clear();
            _scroll = 0;
            SetUnseen(false);
            RebuildLayout(false);
        }

        public void ClearUnseen()
        {
            SetUnseen(false);
        }

        public void ScrollToLatest()
        {
            _scroll = MaxScroll;
            SetUnseen(false);
            Invalidate();
        }

        public void SetEmptyState(string title, string subtitle)
        {
            EmptyTitle = title ?? string.Empty;
            EmptySubtitle = subtitle ?? string.Empty;
            if (_messages.Count == 0) Invalidate();
        }

        /// <summary>Re-measures localized labels and timestamps after a language switch.</summary>
        public void RefreshLanguage()
        {
            RebuildLayout(IsNearBottom());
            Invalidate();
        }

        // ------------------------------------------------------------ state helpers

        private int S(int pixels)
        {
            return (int)Math.Round(pixels * _scale);
        }

        private int MaxScroll
        {
            get { return Math.Max(0, _contentHeight - ClientSize.Height); }
        }

        private bool IsNearBottom()
        {
            return _scroll >= MaxScroll - S(24);
        }

        private int ClampScroll(int value)
        {
            return Math.Max(0, Math.Min(MaxScroll, value));
        }

        private void SetUnseen(bool value)
        {
            if (_hasUnseen == value) return;
            _hasUnseen = value;
            try { UnseenChanged?.Invoke(value); } catch { }
        }

        private void OnUserScrolled()
        {
            if (IsNearBottom()) SetUnseen(false);
        }

        private bool ApplyFileUpdate(ChatMessage update)
        {
            for (int i = _messages.Count - 1; i >= 0; i--)
            {
                ChatMessage existing = _messages[i];
                if (existing.Kind == ChatMessageKind.File &&
                    string.Equals(existing.MessageId, update.MessageId, StringComparison.OrdinalIgnoreCase))
                {
                    existing.FileState = update.FileState;
                    existing.FileStateDetail = update.FileStateDetail;
                    existing.FileSize = update.FileSize > 0 ? update.FileSize : existing.FileSize;
                    return true;
                }
            }
            return false;
        }

        private static string NormalizeText(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
        }

        private static int TextWidth(Font font, string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(text, font, new Size(100000, 100000), NoPadFlags).Width;
        }

        private static int LineHeight(Font font)
        {
            return TextRenderer.MeasureText("Ag", font, new Size(1000, 1000), NoPadFlags).Height;
        }

        private static string FormatTime(DateTime local)
        {
            return Loc.FormatTimestamp(local);
        }

        private static string Initials(string name)
        {
            string s = (name ?? string.Empty).Trim();
            if (s.Length == 0) return "?";
            string[] parts = s.Split(new[] { ' ', '\t', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
                return (char.ToUpperInvariant(parts[0][0]).ToString() + char.ToUpperInvariant(parts[1][0]));
            return char.ToUpperInvariant(s[0]).ToString();
        }

        // ------------------------------------------------------------ layout

        private void RebuildLayout(bool followBottom)
        {
            if (_messages == null || _textFont == null) return;

            int width = ClientSize.Width;
            int height = ClientSize.Height;
            if (width <= 0 || height <= 0)
            {
                _contentHeight = 0;
                return;
            }

            _scale = IsHandleCreated && DeviceDpi > 0 ? DeviceDpi / 96f : 1f;
            _textLineH = LineHeight(_textFont) + S(1);
            _smallLineH = LineHeight(_smallFont) + S(1);

            _layout.Clear();
            _hits.Clear();

            int contentW = Math.Max(280, width - S(14));   // leave the scrollbar gutter free
            int y = S(16);
            foreach (ChatMessage message in _messages)
            {
                if (message.Kind == ChatMessageKind.System || message.Kind == ChatMessageKind.Error)
                    LayoutNotice(message, contentW, ref y);
                else if (message.Kind == ChatMessageKind.File && !string.IsNullOrEmpty(message.FileName))
                    LayoutFile(message, contentW, ref y);
                else
                    LayoutText(message, contentW, ref y);
            }

            _contentHeight = _layout.Count == 0 ? 0 : y + S(8);
            _scroll = ClampScroll(_scroll);
            if (followBottom)
            {
                _scroll = MaxScroll;
                SetUnseen(false);
            }
            if (MaxScroll <= 0) _scroll = 0;
            Invalidate();
        }

        private void LayoutText(ChatMessage m, int W, ref int y)
        {
            bool own = m.IsOutgoing;
            bool history = m.Kind == ChatMessageKind.History;
            int pad = S(18), avatar = S(32), gutter = S(10), padX = S(13), padY = S(9);
            int metaH = S(16), gap = S(12);

            int bubbleMax = Math.Min(S(540), Math.Max(S(200), (int)(W * 0.66)));
            int maxAvail = W - pad * 2 - avatar - gutter;
            bubbleMax = Math.Max(S(140), Math.Min(bubbleMax, maxAvail));
            int maxTextW = Math.Max(S(80), bubbleMax - padX * 2);

            string norm = NormalizeText(m.Text);
            if (norm.Length == 0) norm = " ";
            int maxLineW;
            List<WrappedLine> lines = WrapLines(norm, _textFont, maxTextW, out maxLineW);
            int textW = Math.Min(maxTextW, maxLineW);
            int textH = lines.Count * _textLineH;
            int bubbleW = Math.Max(S(46), Math.Min(bubbleMax, textW + padX * 2));
            int bubbleH = textH + padY * 2;

            var li = new LayoutItem
            {
                Message = m,
                Own = own,
                IsHistory = history,
                Lines = lines,
                Links = LinkDetector.FindLinks(norm),
                Actions = new List<FileAction>()
            };

            float bubbleX;
            if (own)
            {
                int avX = W - pad - avatar;
                bubbleX = avX - gutter - bubbleW;
                li.AvatarRect = new RectangleF(avX, y + metaH - S(1), avatar, avatar);
                li.MetaRect = new RectangleF(bubbleX, y, bubbleW, metaH);
            }
            else
            {
                int avX = pad;
                bubbleX = pad + avatar + gutter;
                li.AvatarRect = new RectangleF(avX, y + metaH - S(1), avatar, avatar);
                li.MetaRect = new RectangleF(bubbleX + S(2), y, Math.Max(0, W - (bubbleX + S(2)) - pad), metaH);
            }

            li.BubbleRect = new RectangleF(bubbleX, y + metaH, bubbleW, bubbleH);
            li.TextRect = new RectangleF(bubbleX + padX, y + metaH + padY, Math.Max(S(20), bubbleW - padX * 2), textH);
            li.Bounds = RectangleF.FromLTRB(pad, y, W - pad, li.BubbleRect.Bottom);

            // Clickable link rectangles (one per wrapped line fragment).
            if (li.Links.Count > 0)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    WrappedLine line = lines[i];
                    int lineStart = line.Start;
                    int lineEnd = line.Start + line.Text.Length;
                    foreach (TextLink link in li.Links)
                    {
                        int a = Math.Max(link.Start, lineStart);
                        int b = Math.Min(link.End, lineEnd);
                        if (b <= a) continue;

                        int relA = a - lineStart;
                        int relB = b - lineStart;
                        string prefix = line.Text.Substring(0, relA);
                        string piece = line.Text.Substring(relA, relB - relA);
                        var rect = new RectangleF(
                            li.TextRect.X + TextWidth(_textFont, prefix),
                            li.TextRect.Y + i * _textLineH,
                            Math.Max(1, TextWidth(_textFont, piece)),
                            _textLineH);
                        _hits.Add(new HitTarget { Bounds = rect, Kind = HitKind.Link, Value = link.Url });
                    }
                }
            }

            _layout.Add(li);
            y = (int)Math.Ceiling(li.BubbleRect.Bottom) + gap;
        }

        private void LayoutNotice(ChatMessage m, int W, ref int y)
        {
            bool error = m.Kind == ChatMessageKind.Error;
            int pad = S(18);
            int maxWidth = Math.Min(S(520), Math.Max(S(140), W - pad * 2 - S(16)));
            string text = NormalizeText(m.Text);
            if (error) text = "!  " + (text.Length == 0 ? Loc.SomethingWentWrong : text);
            if (text.Length == 0) text = " ";

            int maxLineW;
            List<WrappedLine> lines = WrapLines(text, _smallFont, maxWidth, out maxLineW);
            int padX = S(13), padY = S(6);
            int pillW = Math.Min(W - pad * 2, Math.Max(S(54), maxLineW + padX * 2));
            int pillH = lines.Count * _smallLineH + padY * 2;
            int x = Math.Max(pad, (W - pillW) / 2);

            var li = new LayoutItem
            {
                Message = m,
                IsError = error,
                Lines = lines,
                Links = new List<TextLink>(),
                Actions = new List<FileAction>(),
                BubbleRect = new RectangleF(x, y, pillW, pillH),
                Bounds = new RectangleF(0, y, W, pillH),
                NoticePadX = padX,
                NoticePadY = padY
            };
            _layout.Add(li);
            y += pillH + S(9);
        }

        private void LayoutFile(ChatMessage m, int W, ref int y)
        {
            bool own = m.IsOutgoing;
            int pad = S(18), avatar = S(32), gutter = S(10), padX = S(12), padY = S(12);
            int gap = S(10), metaH = S(16);

            int maxAvail = W - pad * 2 - avatar - gutter;
            int bubbleW = Math.Max(S(200), Math.Min(S(342), maxAvail));
            int innerW = Math.Max(S(100), bubbleW - padX * 2);

            string path = m.FilePath ?? string.Empty;
            bool exists = path.Length > 0 && File.Exists(path);
            bool wantImage = exists && IsImageFile(path) && !_thumbFailed.Contains(path);
            Image thumb = null;
            bool hasThumb = false;
            int thumbW = 0, thumbH = 0;
            if (wantImage)
            {
                hasThumb = true;
                if (_thumbs.TryGetValue(path, out thumb) && thumb != null)
                {
                    Size fit = FitSize(thumb.Width, thumb.Height, innerW, S(200));
                    thumbW = Math.Max(S(24), fit.Width);
                    thumbH = Math.Max(S(24), fit.Height);
                }
                else
                {
                    EnsureThumbnail(path);
                    thumbW = innerW;
                    thumbH = S(128);
                }
            }

            int badge = S(42);
            int textX = padX + badge + S(10);
            int nameW = Math.Max(S(60), bubbleW - textX - padX);
            string fileName = !string.IsNullOrWhiteSpace(m.FileName)
                ? m.FileName
                : (exists ? Path.GetFileName(path) : Loc.FileDefaultName);

            Size nameSize = TextRenderer.MeasureText(fileName, _boldFont, new Size(nameW, S(400)),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            int nameH = Math.Min(Math.Max(S(18), nameSize.Height), S(40));
            int fileMetaH = S(16);
            int rowH = Math.Max(badge, nameH + S(2) + fileMetaH);
            int actionH = exists ? S(26) : 0;
            int bubbleH = padY + (hasThumb ? thumbH + gap : 0) + rowH + (exists ? S(10) + actionH : 0) + padY;

            float bubbleX;
            RectangleF avatarRect;
            if (own)
            {
                int avX = W - pad - avatar;
                bubbleX = avX - gutter - bubbleW;
                avatarRect = new RectangleF(avX, y + metaH - S(1), avatar, avatar);
            }
            else
            {
                int avX = pad;
                bubbleX = pad + avatar + gutter;
                avatarRect = new RectangleF(avX, y + metaH - S(1), avatar, avatar);
            }

            var bubble = new RectangleF(bubbleX, y + metaH, bubbleW, bubbleH);
            var li = new LayoutItem
            {
                Message = m,
                Own = own,
                IsFile = true,
                BubbleRect = bubble,
                AvatarRect = avatarRect,
                Lines = new List<WrappedLine>(),
                Links = new List<TextLink>(),
                Actions = new List<FileAction>(),
                Bounds = RectangleF.FromLTRB(pad, y, W - pad, bubble.Bottom),
                MetaRect = own
                    ? new RectangleF(bubble.X, y, bubbleW, metaH)
                    : new RectangleF(bubble.X + S(2), y, Math.Max(0, W - (bubble.X + S(2)) - pad), metaH),
                FileExists = exists,
                HasThumb = hasThumb,
                ThumbImage = thumb,
                FileName = fileName,
                ExtLabel = ExtensionLabel(fileName, path),
                ExtColor = ExtensionColor(fileName, path)
            };

            if (hasThumb)
            {
                li.ThumbRect = new RectangleF(bubble.X + padX + (innerW - thumbW) / 2f, bubble.Y + padY, thumbW, thumbH);
                if (exists) _hits.Add(new HitTarget { Bounds = li.ThumbRect, Kind = HitKind.FileOpen, Value = path });
            }

            int rowY = (int)Math.Round(bubble.Y) + padY + (hasThumb ? thumbH + gap : 0);
            li.BadgeRect = new RectangleF(bubble.X + padX, rowY, badge, badge);
            li.NameRect = new RectangleF(bubble.X + textX, rowY, nameW, nameH);
            li.FileMetaRect = new RectangleF(bubble.X + textX, rowY + nameH + S(2), nameW, fileMetaH);

            if (exists)
            {
                int ax = (int)Math.Round(bubble.X) + padX;
                int ay = rowY + rowH + S(10);
                int bh = S(22);
                var actionDefs = new List<KeyValuePair<string, HitKind>>();
                if (own && m.FileState == FileDeliveryState.Failed)
                    actionDefs.Add(new KeyValuePair<string, HitKind>(Loc.FileActionRetry, HitKind.FileRetry));
                actionDefs.Add(new KeyValuePair<string, HitKind>(Loc.FileActionOpen, HitKind.FileOpen));
                actionDefs.Add(new KeyValuePair<string, HitKind>(Loc.FileActionShow, HitKind.FileShow));
                foreach (KeyValuePair<string, HitKind> def in actionDefs)
                {
                    int bw = TextWidth(_actionFont, def.Key) + S(18);
                    var rect = new RectangleF(ax, ay, bw, bh);
                    li.Actions.Add(new FileAction { Label = def.Key, Rect = rect, Kind = def.Value, Value = path });
                    _hits.Add(new HitTarget { Bounds = rect, Kind = def.Value, Value = path, Message = m });
                    ax += bw + S(6);
                }
            }

            _layout.Add(li);
            y = (int)Math.Ceiling(li.BubbleRect.Bottom) + S(12);
        }

        // ------------------------------------------------------------ word wrapping

        private static bool IsSpace(char c) { return c == ' ' || c == '\t'; }

        /// <summary>Greedy word-wrap using real GDI text measurement (supports explicit newlines).</summary>
        private static List<WrappedLine> WrapLines(string text, Font font, int maxWidth, out int maxLineWidth)
        {
            maxWidth = Math.Max(40, maxWidth);
            var lines = new List<WrappedLine>();
            string norm = text ?? string.Empty;
            int pos = 0;
            int n = norm.Length;

            while (pos <= n)
            {
                int pEnd = norm.IndexOf('\n', pos);
                if (pEnd < 0) pEnd = n;
                WrapParagraph(norm, pos, pEnd, font, maxWidth, lines);
                if (pEnd >= n) break;
                pos = pEnd + 1;
            }

            if (lines.Count == 0) lines.Add(new WrappedLine { Text = string.Empty, Start = 0, Width = 0 });

            maxLineWidth = 0;
            foreach (WrappedLine line in lines) if (line.Width > maxLineWidth) maxLineWidth = line.Width;
            return lines;
        }

        private static void WrapParagraph(string norm, int start, int end, Font font, int maxWidth, List<WrappedLine> lines)
        {
            int before = lines.Count;
            int i = start;
            int lineStart = -1, lineEnd = -1;

            while (i < end)
            {
                if (IsSpace(norm[i])) { i++; continue; }

                int wordStart = i;
                while (i < end && !IsSpace(norm[i])) i++;
                int wordEnd = i;

                if (lineStart >= 0)
                {
                    string candidate = norm.Substring(lineStart, wordEnd - lineStart);
                    if (TextWidth(font, candidate) <= maxWidth)
                    {
                        lineEnd = wordEnd;
                        continue;
                    }
                    EmitLine(lines, norm, lineStart, lineEnd, font);
                    lineStart = -1;
                    lineEnd = -1;
                }

                string word = norm.Substring(wordStart, wordEnd - wordStart);
                if (TextWidth(font, word) <= maxWidth)
                {
                    lineStart = wordStart;
                    lineEnd = wordEnd;
                    continue;
                }

                // A single word wider than the bubble: split it by text elements.
                int segStart = wordStart;
                int j = wordStart;
                while (j < wordEnd)
                {
                    int next = j + 1;
                    if (next < wordEnd && char.IsHighSurrogate(norm[j]) && char.IsLowSurrogate(norm[next])) next++;
                    if (j > segStart)
                    {
                        string seg = norm.Substring(segStart, next - segStart);
                        if (TextWidth(font, seg) > maxWidth)
                        {
                            EmitLine(lines, norm, segStart, j, font);
                            segStart = j;
                        }
                    }
                    j = next;
                }
                lineStart = segStart;
                lineEnd = wordEnd;
            }

            if (lineStart >= 0) EmitLine(lines, norm, lineStart, lineEnd, font);
            if (lines.Count == before) lines.Add(new WrappedLine { Text = string.Empty, Start = start, Width = 0 });
        }

        private static void EmitLine(List<WrappedLine> lines, string norm, int start, int end, Font font)
        {
            if (end < start) end = start;
            string text = norm.Substring(start, end - start);
            lines.Add(new WrappedLine { Text = text, Start = start, Width = TextWidth(font, text) });
        }

        // ------------------------------------------------------------ thumbnails

        private static Size FitSize(int width, int height, int maxWidth, int maxHeight)
        {
            if (width <= 0 || height <= 0) return new Size(1, 1);
            double scale = Math.Min(maxWidth / (double)width, maxHeight / (double)height);
            if (scale > 1.0) scale = 1.0;
            return new Size(Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
        }

        private static Image LoadThumbnail(string path, int maxWidth, int maxHeight)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var ms = new MemoryStream())
            {
                fs.CopyTo(ms);
                ms.Position = 0;
                using (Image source = Image.FromStream(ms, false, false))
                {
                    Size fit = FitSize(source.Width, source.Height, maxWidth, maxHeight);
                    var bmp = new Bitmap(fit.Width, fit.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.DrawImage(source, 0, 0, fit.Width, fit.Height);
                    }
                    return bmp;
                }
            }
        }

        private void EnsureThumbnail(string path)
        {
            if (_thumbLoading.Contains(path) || _thumbs.ContainsKey(path) || _thumbFailed.Contains(path)) return;
            _thumbLoading.Add(path);

            int maxW = S(360);
            int maxH = S(220);
            Task.Run(() =>
            {
                Image loaded = null;
                try { loaded = LoadThumbnail(path, maxW, maxH); }
                catch { loaded = null; }

                if (IsDisposed) { if (loaded != null) loaded.Dispose(); return; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (IsDisposed) { if (loaded != null) loaded.Dispose(); return; }
                        _thumbLoading.Remove(path);
                        if (loaded != null)
                        {
                            if (!_thumbs.ContainsKey(path)) _thumbs[path] = loaded;
                            else loaded.Dispose();
                        }
                        else
                        {
                            _thumbFailed.Add(path);
                        }
                        RebuildLayout(IsNearBottom());
                    }));
                }
                catch
                {
                    if (loaded != null) loaded.Dispose();
                }
            });
        }

        // ------------------------------------------------------------ painting

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (_messages == null || _textFont == null) return;

            if (_layout.Count == 0)
            {
                DrawEmptyState(g);
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            int top = _scroll;
            int bottom = _scroll + ClientSize.Height;
            int oy = -_scroll;

            foreach (LayoutItem li in _layout)
            {
                if (li.Bounds.Bottom < top - 4 || li.Bounds.Top > bottom + 4) continue;
                PaintItem(g, li, oy);
            }

            PaintScrollbar(g);
        }

        private static RectangleF Shift(RectangleF r, int oy)
        {
            return new RectangleF(r.X, r.Y + oy, r.Width, r.Height);
        }

        private void PaintItem(Graphics g, LayoutItem li, int oy)
        {
            if (li.Message.Kind == ChatMessageKind.System || li.Message.Kind == ChatMessageKind.Error)
            {
                PaintNotice(g, li, oy);
                return;
            }

            PaintMeta(g, li, oy);
            PaintAvatar(g, li, oy);

            if (li.IsFile) PaintFileBubble(g, li, oy);
            else PaintTextBubble(g, li, oy);
        }

        private void PaintMeta(Graphics g, LayoutItem li, int oy)
        {
            ChatMessage m = li.Message;
            var area = new Rectangle((int)li.MetaRect.X, (int)li.MetaRect.Y + oy, (int)li.MetaRect.Width, (int)li.MetaRect.Height);
            if (area.Width <= 0) return;

            if (li.Own)
            {
                string you = Loc.YouLabel;
                string rest = "  ·  " + FormatTime(m.TimestampLocal);
                int wYou = TextWidth(_metaBoldFont, you);
                int wRest = TextWidth(_metaFont, rest);
                int x = Math.Max(area.X, area.Right - wYou - wRest);
                TextRenderer.DrawText(g, you, _metaBoldFont, new Rectangle(x, area.Y, wYou + 2, area.Height), Theme.AccentLight,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g, rest, _metaFont, new Rectangle(x + wYou, area.Y, wRest + 2, area.Height), Theme.TextFaint,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                return;
            }

            string sender = string.IsNullOrWhiteSpace(m.Sender) ? Loc.PeerMetaFallback : m.Sender;
            string tail = "  ·  " + FormatTime(m.TimestampLocal) + (li.IsHistory ? "  ·  " + Loc.HistoryTag : string.Empty);
            int wTail = TextWidth(_metaFont, tail);
            int avail = Math.Max(S(12), area.Width - wTail);
            int wSender = Math.Min(TextWidth(_metaBoldFont, sender), avail);
            Color senderColor = Theme.SenderColor(sender);

            TextRenderer.DrawText(g, sender, _metaBoldFont, new Rectangle(area.X, area.Y, Math.Max(S(8), wSender), area.Height), senderColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, tail, _metaFont, new Rectangle(area.X + wSender, area.Y, Math.Max(0, area.Width - wSender), area.Height), Theme.TextFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        private void PaintAvatar(Graphics g, LayoutItem li, int oy)
        {
            RectangleF r = Shift(li.AvatarRect, oy);
            if (r.Width <= 0) return;
            Color senderColor = Theme.SenderColor(li.Message.Sender);
            float radius = r.Width / 2f;

            if (li.Own)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(r);
                    using (var brush = new LinearGradientBrush(
                               new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2),
                               Color.FromArgb(96, 165, 250), Color.FromArgb(37, 99, 235), 55f))
                    {
                        g.FillPath(brush, path);
                    }
                    using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), Math.Max(1f, _scale))) g.DrawPath(pen, path);
                }
            }
            else
            {
                using (var brush = new SolidBrush(senderColor)) g.FillEllipse(brush, r);
                using (var pen = new Pen(Theme.WithAlpha(Theme.Darken(senderColor, 0.3f), 230), Math.Max(1f, _scale)))
                    g.DrawEllipse(pen, r);
            }

            string initials = Initials(li.Message.Sender);
            Color textColor = li.Own ? Theme.TextOnAccent : Color.FromArgb(10, 18, 30);
            TextRenderer.DrawText(g, initials, _avatarFont, Rectangle.Round(r), textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private void PaintTextBubble(Graphics g, LayoutItem li, int oy)
        {
            bool own = li.Own;
            bool history = li.IsHistory;
            float radius = S(14);
            RectangleF bubble = Shift(li.BubbleRect, oy);

            // soft shadow
            var shadow = new RectangleF(bubble.X, bubble.Y + S(2), bubble.Width, bubble.Height);
            using (GraphicsPath sp = Theme.BubblePath(shadow, radius, own))
            using (var sb = new SolidBrush(Color.FromArgb(48, 0, 0, 0))) g.FillPath(sb, sp);

            using (GraphicsPath path = Theme.BubblePath(bubble, radius, own))
            {
                if (own)
                {
                    var gradRect = new RectangleF(bubble.X - 1, bubble.Y - 1, bubble.Width + 2, bubble.Height + 2);
                    using (var brush = new LinearGradientBrush(gradRect, Color.FromArgb(59, 130, 250), Color.FromArgb(29, 78, 216), 35f))
                        g.FillPath(brush, path);
                    using (var pen = new Pen(Color.FromArgb(110, 147, 197, 253), Math.Max(1f, _scale))) g.DrawPath(pen, path);
                }
                else
                {
                    Color fill = history ? Theme.BubbleHistory : Theme.BubbleOther;
                    Color border = history ? Theme.BorderSoft : Theme.BubbleOtherBorder;
                    using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                    using (var pen = new Pen(border, Math.Max(1f, _scale))) g.DrawPath(pen, path);
                }
            }

            Color textColor = own ? Theme.TextOnAccent : (history ? Color.FromArgb(190, 203, 222) : Theme.Text);
            Color linkColor = own ? Color.FromArgb(219, 234, 254) : Theme.LinkBlue;
            PaintRichLines(g, li, oy, textColor, linkColor);
        }

        private void PaintRichLines(Graphics g, LayoutItem item, int oy, Color normal, Color linkColor)
        {
            int lh = _textLineH;
            int baseX = (int)item.TextRect.X;
            int baseY = (int)item.TextRect.Y + oy;

            for (int i = 0; i < item.Lines.Count; i++)
            {
                WrappedLine line = item.Lines[i];
                if (line.Text.Length == 0) continue;
                int y = baseY + i * lh;
                int lineStart = line.Start;
                int lineEnd = line.Start + line.Text.Length;

                if (item.Links == null || item.Links.Count == 0)
                {
                    TextRenderer.DrawText(g, line.Text, _textFont, new Point(baseX, y), normal, NoPadFlags);
                    continue;
                }

                int pos = 0;
                foreach (TextLink link in item.Links)
                {
                    int a = Math.Max(link.Start, lineStart);
                    int b = Math.Min(link.End, lineEnd);
                    if (b <= a) continue;

                    int relA = Math.Max(pos, a - lineStart);
                    int relB = b - lineStart;
                    if (relB <= relA) continue;

                    if (relA > pos)
                    {
                        string before = line.Text.Substring(pos, relA - pos);
                        TextRenderer.DrawText(g, before, _textFont, new Point(baseX + TextWidth(_textFont, line.Text.Substring(0, pos)), y), normal, NoPadFlags);
                    }

                    string prefix = line.Text.Substring(0, relA);
                    string piece = line.Text.Substring(relA, relB - relA);
                    int lx = baseX + TextWidth(_textFont, prefix);
                    int lw = TextWidth(_textFont, piece);
                    TextRenderer.DrawText(g, piece, _textFont, new Point(lx, y), linkColor, NoPadFlags);
                    using (var pen = new Pen(Color.FromArgb(180, linkColor.R, linkColor.G, linkColor.B), Math.Max(1f, _scale)))
                        g.DrawLine(pen, lx, y + lh - S(2), lx + lw, y + lh - S(2));
                    pos = relB;
                }

                if (pos < line.Text.Length)
                {
                    string rest = line.Text.Substring(pos);
                    TextRenderer.DrawText(g, rest, _textFont, new Point(baseX + TextWidth(_textFont, line.Text.Substring(0, pos)), y), normal, NoPadFlags);
                }
            }
        }

        private void PaintFileBubble(Graphics g, LayoutItem li, int oy)
        {
            ChatMessage m = li.Message;
            bool own = li.Own;
            bool failed = m.FileState == FileDeliveryState.Failed;
            float radius = S(14);
            RectangleF bubble = Shift(li.BubbleRect, oy);

            var shadow = new RectangleF(bubble.X, bubble.Y + S(2), bubble.Width, bubble.Height);
            using (GraphicsPath sp = Theme.BubblePath(shadow, radius, own))
            using (var sb = new SolidBrush(Color.FromArgb(48, 0, 0, 0))) g.FillPath(sb, sp);

            using (GraphicsPath path = Theme.BubblePath(bubble, radius, own))
            {
                if (own)
                {
                    if (failed)
                    {
                        using (var brush = new SolidBrush(Color.FromArgb(92, 38, 50))) g.FillPath(brush, path);
                        using (var pen = new Pen(Color.FromArgb(185, 76, 92), Math.Max(1f, _scale))) g.DrawPath(pen, path);
                    }
                    else
                    {
                        var gradRect = new RectangleF(bubble.X - 1, bubble.Y - 1, bubble.Width + 2, bubble.Height + 2);
                        using (var brush = new LinearGradientBrush(gradRect, Color.FromArgb(55, 124, 246), Color.FromArgb(29, 78, 216), 35f))
                            g.FillPath(brush, path);
                        using (var pen = new Pen(Color.FromArgb(110, 147, 197, 253), Math.Max(1f, _scale))) g.DrawPath(pen, path);
                    }
                }
                else
                {
                    Color fill = failed ? Color.FromArgb(48, 26, 35) : Theme.BubbleOther;
                    Color border = failed ? Color.FromArgb(120, 58, 72) : Theme.BubbleOtherBorder;
                    using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                    using (var pen = new Pen(border, Math.Max(1f, _scale))) g.DrawPath(pen, path);
                }
            }

            if (li.HasThumb)
            {
                RectangleF tr = Shift(li.ThumbRect, oy);
                using (GraphicsPath clip = Theme.RoundRect(tr, S(9)))
                {
                    GraphicsState state = g.Save();
                    g.SetClip(clip, CombineMode.Replace);
                    using (var dark = new SolidBrush(Color.FromArgb(9, 15, 26))) g.FillRectangle(dark, tr);
                    if (li.ThumbImage != null)
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(li.ThumbImage, tr);
                    }
                    else
                    {
                        TextRenderer.DrawText(g, Loc.LoadingPreview, _smallFont, Rectangle.Round(tr), Theme.TextMuted,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }
                    g.Restore(state);
                }
                using (GraphicsPath border = Theme.RoundRect(tr, S(9)))
                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255), Math.Max(1f, _scale))) g.DrawPath(pen, border);
            }

            // Extension badge
            RectangleF br = Shift(li.BadgeRect, oy);
            using (GraphicsPath bp = Theme.RoundRect(br, S(10)))
            using (var brush = new SolidBrush(li.ExtColor)) g.FillPath(brush, bp);
            TextRenderer.DrawText(g, li.ExtLabel, _extFont, Rectangle.Round(br), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            // File name
            RectangleF nr = Shift(li.NameRect, oy);
            TextRenderer.DrawText(g, li.FileName, _boldFont, Rectangle.Round(nr), own ? Theme.TextOnAccent : Theme.Text,
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);

            // State line
            RectangleF mr = Shift(li.FileMetaRect, oy);
            Color stateColor = failed
                ? Color.FromArgb(254, 202, 202)
                : own ? Color.FromArgb(219, 234, 254) : Theme.TextMuted;
            TextRenderer.DrawText(g, BuildFileStateLine(m, li.FileExists), _smallFont, Rectangle.Round(mr), stateColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

            // Action pills
            foreach (FileAction action in li.Actions)
            {
                RectangleF ar = Shift(action.Rect, oy);
                bool retry = action.Kind == HitKind.FileRetry;
                using (GraphicsPath ap = Theme.RoundRect(ar, ar.Height / 2f))
                {
                    Color fill = retry
                        ? Color.FromArgb(70, 251, 191, 36)
                        : own ? Color.FromArgb(54, 255, 255, 255) : Theme.Surface3;
                    Color edge = retry
                        ? Color.FromArgb(175, 251, 191, 36)
                        : own ? Color.FromArgb(70, 255, 255, 255) : Theme.Border;
                    using (var brush = new SolidBrush(fill)) g.FillPath(brush, ap);
                    using (var pen = new Pen(edge, Math.Max(1f, _scale))) g.DrawPath(pen, ap);
                }
                Color actionText = retry
                    ? Color.FromArgb(254, 243, 199)
                    : own ? Theme.TextOnAccent : Color.FromArgb(191, 219, 254);
                TextRenderer.DrawText(g, action.Label, _actionFont, Rectangle.Round(ar), actionText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        private static string BuildFileStateLine(ChatMessage m, bool exists)
        {
            string size = FileNames.FormatSize(m.FileSize);
            switch (m.FileState)
            {
                case FileDeliveryState.Sending:
                    return size + Loc.FileStateSending;
                case FileDeliveryState.Sent:
                    return size + Loc.FileStateSent + (string.IsNullOrEmpty(m.FileStateDetail) ? string.Empty : " · " + m.FileStateDetail);
                case FileDeliveryState.Failed:
                    return size + Loc.FileStateFailed + (string.IsNullOrEmpty(m.FileStateDetail) ? string.Empty : " · " + m.FileStateDetail);
                case FileDeliveryState.Received:
                    return size + Loc.FileStateSaved + (exists ? string.Empty : Loc.FileStateMissing);
                default:
                    return size;
            }
        }

        private void PaintNotice(Graphics g, LayoutItem li, int oy)
        {
            RectangleF pill = Shift(li.BubbleRect, oy);
            bool error = li.IsError;
            Color fill = error ? Color.FromArgb(43, 21, 27) : Color.FromArgb(17, 27, 43);
            Color border = error ? Color.FromArgb(107, 38, 53) : Color.FromArgb(29, 44, 66);
            Color textColor = error ? Color.FromArgb(252, 165, 165) : Color.FromArgb(142, 160, 184);
            float radius = Math.Min(pill.Height / 2f, S(12));

            using (GraphicsPath path = Theme.RoundRect(pill, radius))
            {
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                using (var pen = new Pen(border, Math.Max(1f, _scale))) g.DrawPath(pen, path);
            }

            int x0 = (int)pill.X + li.NoticePadX;
            int y0 = (int)pill.Y + li.NoticePadY;
            for (int i = 0; i < li.Lines.Count; i++)
            {
                WrappedLine line = li.Lines[i];
                int lx = x0 + Math.Max(0, ((int)pill.Width - li.NoticePadX * 2 - line.Width) / 2);
                TextRenderer.DrawText(g, line.Text, _smallFont, new Point(lx, y0 + i * _smallLineH), textColor, NoPadFlags);
            }
        }

        private void DrawEmptyState(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = ClientSize.Width / 2;
            int cy = Math.Max(S(70), ClientSize.Height / 2 - S(34));
            float r = S(34);

            using (var brush = new SolidBrush(Color.FromArgb(20, 36, 62))) g.FillEllipse(brush, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(Color.FromArgb(35, 64, 105), Math.Max(1f, _scale))) g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);

            // chat bubble glyph
            float bw = S(30), bh = S(21);
            var bubble = new RectangleF(cx - bw / 2f, cy - bh / 2f - S(2), bw, bh);
            using (GraphicsPath path = Theme.RoundRect(bubble, S(7)))
            using (var brush = new SolidBrush(Theme.AccentLight))
            {
                g.FillPath(brush, path);
                var tail = new[]
                {
                    new PointF(bubble.X + S(8), bubble.Bottom - S(1)),
                    new PointF(bubble.X + S(6), bubble.Bottom + S(6)),
                    new PointF(bubble.X + S(15), bubble.Bottom - S(1))
                };
                g.FillPolygon(brush, tail);
            }
            using (var dot = new SolidBrush(Color.FromArgb(20, 36, 62)))
            {
                float d = S(4);
                for (int i = 0; i < 3; i++)
                {
                    g.FillEllipse(dot, cx - S(8) + i * S(6) - d / 2f, cy - S(2) - d / 2f, d, d);
                }
            }

            var titleRect = new Rectangle(0, cy + (int)r + S(14), ClientSize.Width, S(28));
            TextRenderer.DrawText(g, EmptyTitle ?? string.Empty, _emptyTitleFont, titleRect, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (!string.IsNullOrEmpty(EmptySubtitle))
            {
                Size subSize = TextRenderer.MeasureText(EmptySubtitle, _emptySubFont, new Size(S(380), S(240)),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                int subW = Math.Min(ClientSize.Width - S(32), S(400));
                var subRect = new Rectangle(cx - subW / 2, cy + (int)r + S(46), subW, subSize.Height + S(4));
                TextRenderer.DrawText(g, EmptySubtitle, _emptySubFont, subRect, Theme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }

        // ------------------------------------------------------------ custom scrollbar

        private RectangleF ScrollThumbRect()
        {
            if (MaxScroll <= 0 || ClientSize.Height <= 0 || _contentHeight <= 0) return RectangleF.Empty;
            int top = S(6), bottom = ClientSize.Height - S(6);
            float trackH = Math.Max(10, bottom - top);
            float thumbH = Math.Min(trackH, Math.Max(S(30), trackH * (ClientSize.Height / (float)_contentHeight)));
            float usable = Math.Max(1f, trackH - thumbH);
            float y = top + usable * (_scroll / (float)MaxScroll);
            return new RectangleF(ClientSize.Width - S(10), y, S(6), thumbH);
        }

        private void PaintScrollbar(Graphics g)
        {
            if (MaxScroll <= 0) return;
            int top = S(6), bottom = ClientSize.Height - S(6);
            var track = new RectangleF(ClientSize.Width - S(10), top, S(6), Math.Max(1, bottom - top));
            using (GraphicsPath tp = Theme.RoundRect(track, S(3)))
            using (var tb = new SolidBrush(Color.FromArgb(16, 25, 40))) g.FillPath(tb, tp);

            RectangleF thumb = ScrollThumbRect();
            using (GraphicsPath sp = Theme.RoundRect(thumb, S(3)))
            using (var sb = new SolidBrush(_draggingScroll || _hoverScroll ? Theme.AccentLight : Color.FromArgb(62, 84, 116)))
                g.FillPath(sb, sp);
        }

        // ------------------------------------------------------------ input

        private HitTarget HitAt(Point client)
        {
            if (_hits.Count == 0) return null;
            var p = new PointF(client.X, client.Y + _scroll);
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (_hits[i].Bounds.Contains(p)) return _hits[i];
            }
            return null;
        }

        private bool IsScrollbarArea(Point p)
        {
            return MaxScroll > 0 && p.X >= ClientSize.Width - S(15);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left && IsScrollbarArea(e.Location))
            {
                RectangleF thumb = ScrollThumbRect();
                int top = S(6), bottom = ClientSize.Height - S(6);
                float usable = Math.Max(1f, (bottom - top) - thumb.Height);
                if (thumb.Contains(e.Location))
                {
                    _scrollDragOffset = (int)(e.Y - thumb.Y);
                }
                else
                {
                    _scrollDragOffset = (int)(thumb.Height / 2f);
                    float pos = (e.Y - top - _scrollDragOffset) / usable;
                    _scroll = ClampScroll((int)Math.Round(Math.Max(0f, Math.Min(1f, pos)) * MaxScroll));
                    OnUserScrolled();
                }
                _draggingScroll = true;
                Capture = true;
                Invalidate();
                return;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_draggingScroll)
            {
                RectangleF thumb = ScrollThumbRect();
                int top = S(6), bottom = ClientSize.Height - S(6);
                float usable = Math.Max(1f, (bottom - top) - thumb.Height);
                float pos = (e.Y - top - _scrollDragOffset) / usable;
                _scroll = ClampScroll((int)Math.Round(Math.Max(0f, Math.Min(1f, pos)) * MaxScroll));
                OnUserScrolled();
                Invalidate();
                return;
            }

            bool overScroll = IsScrollbarArea(e.Location);
            if (overScroll != _hoverScroll)
            {
                _hoverScroll = overScroll;
                Invalidate();
            }

            HitTarget hit = HitAt(e.Location);
            Cursor = overScroll || hit != null ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_draggingScroll)
            {
                _draggingScroll = false;
                Capture = false;
                Invalidate();
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                HitTarget hit = HitAt(e.Location);
                if (hit != null) ActivateHit(hit);
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverScroll)
            {
                _hoverScroll = false;
                Invalidate();
            }
            if (!_draggingScroll) Cursor = Cursors.Default;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (MaxScroll > 0)
            {
                int step = Math.Max(S(48), (int)(ClientSize.Height * 0.12));
                int notches = e.Delta / 120;
                if (notches == 0) notches = Math.Sign(e.Delta);
                _scroll = ClampScroll(_scroll - notches * step);
                OnUserScrolled();
                Invalidate();
            }
            base.OnMouseWheel(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (MaxScroll > 0)
            {
                int page = Math.Max(S(40), ClientSize.Height - S(48));
                bool handled = true;
                switch (e.KeyCode)
                {
                    case Keys.PageUp: _scroll = ClampScroll(_scroll - page); break;
                    case Keys.PageDown: _scroll = ClampScroll(_scroll + page); break;
                    case Keys.Home: _scroll = 0; break;
                    case Keys.End: _scroll = MaxScroll; break;
                    case Keys.Up: _scroll = ClampScroll(_scroll - S(36)); break;
                    case Keys.Down: _scroll = ClampScroll(_scroll + S(36)); break;
                    default: handled = false; break;
                }
                if (handled)
                {
                    e.Handled = true;
                    OnUserScrolled();
                    Invalidate();
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        private void ActivateHit(HitTarget hit)
        {
            try
            {
                if (hit.Kind == HitKind.Link)
                {
                    Process.Start(new ProcessStartInfo(hit.Value) { UseShellExecute = true });
                    return;
                }

                string path = hit.Value;
                if (!File.Exists(path))
                {
                    RaiseNotice(Loc.FileNoLongerOnDisk(path));
                    return;
                }

                if (hit.Kind == HitKind.FileRetry)
                {
                    try { RetryRequested?.Invoke(hit.Message); } catch { }
                }
                else if (hit.Kind == HitKind.FileOpen)
                {
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                }
                else
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                RaiseNotice(Loc.CouldNotOpen(ex.Message));
            }
        }

        private void RaiseNotice(string text)
        {
            try { Notice?.Invoke(text); } catch { }
        }

        // ------------------------------------------------------------ resize / lifetime

        protected override void OnResize(EventArgs e)
        {
            int oldW = _lastWidth, oldH = _lastHeight;
            bool hadSize = oldW > 0 && oldH > 0;
            bool wasNear = !hadSize || _scroll >= Math.Max(0, _contentHeight - oldH) - S(24);

            base.OnResize(e);

            _lastWidth = ClientSize.Width;
            _lastHeight = ClientSize.Height;
            if (_messages == null || _textFont == null) return;
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
            if (oldW == ClientSize.Width && oldH == ClientSize.Height) return;

            if (_layout.Count == 0) { Invalidate(); return; }
            RebuildLayout(wasNear);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_messages != null && _textFont != null && ClientSize.Width > 0 && ClientSize.Height > 0)
            {
                _lastWidth = ClientSize.Width;
                _lastHeight = ClientSize.Height;
                RebuildLayout(_layout.Count == 0 || IsNearBottom());
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Image image in _thumbs.Values) { try { image.Dispose(); } catch { } }
                _thumbs.Clear();

                _textFont.Dispose();
                _boldFont.Dispose();
                _metaBoldFont.Dispose();
                _metaFont.Dispose();
                _smallFont.Dispose();
                _actionFont.Dispose();
                _extFont.Dispose();
                _avatarFont.Dispose();
                _emptyTitleFont.Dispose();
                _emptySubFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

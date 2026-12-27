using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>
    /// Hand-drawn station map, lobby, meeting and task view for the Sabotage game.
    /// Everything is painted with GDI+ shapes and text so it scales with DPI and needs no assets.
    /// </summary>
    public sealed class SabotageBoard : Control
    {
        // Eight distinct greyscale tones with adaptive black/white initials.
        public static readonly Color[] PlayerColors =
        {
            Color.FromArgb(244, 244, 244),  // white
            Color.FromArgb(176, 176, 176),  // light grey
            Color.FromArgb(84, 84, 84),     // charcoal
            Color.FromArgb(216, 216, 216),  // silver
            Color.FromArgb(132, 132, 132),  // mid grey
            Color.FromArgb(52, 52, 52),     // near black
            Color.FromArgb(200, 200, 200),  // ash
            Color.FromArgb(108, 108, 108)   // slate grey
        };

        // Task terminals: dark greyscale tiles; each also carries a distinct glyph shape.
        private static readonly Color[] TaskColors =
        {
            Color.FromArgb(48, 48, 48),
            Color.FromArgb(82, 82, 82),
            Color.FromArgb(62, 62, 62),
            Color.FromArgb(104, 104, 104)
        };

        private readonly Font _titleFont = Theme.Ui(11.5f, FontStyle.Bold);
        private readonly Font _subFont = Theme.Ui(9f);
        private readonly Font _roomFont = Theme.Ui(9.25f, FontStyle.Bold);
        private readonly Font _smallFont = Theme.Ui(8f);
        private readonly Font _smallBoldFont = Theme.Ui(8f, FontStyle.Bold);
        private readonly Font _tokenFont = Theme.Ui(8.5f, FontStyle.Bold);
        private readonly Font _resultFont = Theme.Ui(17f, FontStyle.Bold);
        private readonly Font _cardNameFont = Theme.Ui(10f, FontStyle.Bold);
        private readonly Font _taskTitleFont = Theme.Ui(13f, FontStyle.Bold);
        private readonly Random _rng = new Random();

        private SabotageSnapshot _snap;
        private long _snapSetTick;

        private string _selectedTarget;
        private string _hoverKey;

        private readonly RectangleF[] _roomRects = new RectangleF[SabotageRules.RoomCount];
        private readonly bool[] _roomClickable = new bool[SabotageRules.RoomCount];
        private readonly List<TokenHit> _tokenHits = new List<TokenHit>();
        private readonly Dictionary<string, RectangleF> _voteRects = new Dictionary<string, RectangleF>(StringComparer.OrdinalIgnoreCase);
        private RectangleF _skipRect;
        private bool _skipClickable;
        private readonly RectangleF[] _taskTiles = new RectangleF[4];
        private RectangleF _cancelRect;
        private bool _cancelClickable;

        private int _taskDefId = -1;
        private int[] _taskSeq;
        private int _taskStep;
        private bool _taskWrong;

        private sealed class TokenHit
        {
            public string PlayerId;
            public RectangleF Rect;
        }

        public event Action<int> RoomClicked;
        public event Action<string> PlayerClicked;
        public event Action<string> VoteClicked;
        public event Action<int> TaskSolved;
        public event Action TaskCancelled;

        public SabotageBoard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            TabStop = false;
            Font = Theme.Ui(9f);
        }

        public void SetSnapshot(SabotageSnapshot snapshot)
        {
            _snap = snapshot;
            _snapSetTick = Environment.TickCount64;
            if (_taskDefId >= 0 && (_snap == null || !_snap.IsPlay))
                CancelTaskInternal();
            Invalidate();
        }

        public string SelectedTarget
        {
            get { return _selectedTarget; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_selectedTarget, next, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedTarget = next;
                    Invalidate();
                }
            }
        }

        public bool TaskActive { get { return _taskDefId >= 0; } }

        public void BeginTask(int taskDefId)
        {
            _taskDefId = taskDefId;
            _taskSeq = new[] { _rng.Next(4), _rng.Next(4), _rng.Next(4) };
            _taskStep = 0;
            _taskWrong = false;
            Invalidate();
        }

        public void CancelTask()
        {
            if (_taskDefId < 0) return;
            CancelTaskInternal();
            Action handler = TaskCancelled;
            if (handler != null) handler();
        }

        private void CancelTaskInternal()
        {
            _taskDefId = -1;
            _taskSeq = null;
            _taskStep = 0;
            _taskWrong = false;
            Invalidate();
        }

        private long MeetingRemainingMs()
        {
            if (_snap == null || !_snap.IsMeeting) return 0;
            long elapsed = Math.Max(0L, Environment.TickCount64 - _snapSetTick);
            return Math.Max(0L, _snap.MeetingLeftMs - elapsed);
        }

        private float Sc()
        {
            return DeviceDpi > 0 ? DeviceDpi / 96f : 1f;
        }

        private int S(float value)
        {
            return (int)Math.Round(value * Sc());
        }

        private static Color ContrastText(Color color)
        {
            return Theme.ContrastText(color);
        }

        private static Color PlayerColor(int index)
        {
            if (index < 0 || index >= PlayerColors.Length) return PlayerColors[0];
            return PlayerColors[index];
        }

        // ---------------------------------------------------------------- input

        private string HitKeyAt(Point point)
        {
            if (_snap == null) return null;
            float scale = Sc();
            if (_taskDefId >= 0)
            {
                for (int i = 0; i < _taskTiles.Length; i++)
                    if (_taskTiles[i].Contains(point)) return "tile:" + i;
                if (_cancelClickable && _cancelRect.Contains(point)) return "cancel";
                return null;
            }
            if (_snap.IsMeeting)
            {
                foreach (KeyValuePair<string, RectangleF> kv in _voteRects)
                    if (kv.Value.Contains(point)) return "vote:" + kv.Key;
                if (_skipClickable && _skipRect.Contains(point)) return "skip";
                return null;
            }
            if (_snap.IsPlay)
            {
                foreach (TokenHit hit in _tokenHits)
                    if (hit.Rect.Contains(point)) return "token:" + hit.PlayerId;
                for (int r = 0; r < _roomRects.Length; r++)
                    if (_roomClickable[r] && _roomRects[r].Contains(point)) return "room:" + r;
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string key = HitKeyAt(e.Location);
            if (!string.Equals(key, _hoverKey, StringComparison.Ordinal))
            {
                _hoverKey = key;
                Invalidate();
            }
            Cursor = key != null ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverKey != null)
            {
                _hoverKey = null;
                Invalidate();
            }
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _snap == null) return;

            if (_taskDefId >= 0)
            {
                for (int i = 0; i < _taskTiles.Length; i++)
                {
                    if (!_taskTiles[i].Contains(e.Location)) continue;
                    HandleTaskTile(i);
                    return;
                }
                if (_cancelClickable && _cancelRect.Contains(e.Location)) CancelTask();
                return;
            }

            if (_snap.IsMeeting)
            {
                foreach (KeyValuePair<string, RectangleF> kv in _voteRects)
                {
                    if (!kv.Value.Contains(e.Location)) continue;
                    Action<string> vote = VoteClicked;
                    if (vote != null) vote(kv.Key);
                    return;
                }
                if (_skipClickable && _skipRect.Contains(e.Location))
                {
                    Action<string> vote = VoteClicked;
                    if (vote != null) vote("skip");
                }
                return;
            }

            if (_snap.IsPlay)
            {
                foreach (TokenHit hit in _tokenHits)
                {
                    if (!hit.Rect.Contains(e.Location)) continue;
                    Action<string> click = PlayerClicked;
                    if (click != null) click(hit.PlayerId);
                    return;
                }
                for (int r = 0; r < _roomRects.Length; r++)
                {
                    if (!_roomClickable[r] || !_roomRects[r].Contains(e.Location)) continue;
                    Action<int> click = RoomClicked;
                    if (click != null) click(r);
                    return;
                }
            }
        }

        private void HandleTaskTile(int tile)
        {
            if (_taskSeq == null) return;
            if (tile == _taskSeq[_taskStep])
            {
                _taskStep++;
                _taskWrong = false;
                if (_taskStep >= _taskSeq.Length)
                {
                    int solved = _taskDefId;
                    CancelTaskInternal();
                    Action<int> handler = TaskSolved;
                    if (handler != null) handler(solved);
                    return;
                }
                Invalidate();
            }
            else
            {
                _taskStep = 0;
                _taskWrong = true;
                Invalidate();
            }
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            _tokenHits.Clear();
            _voteRects.Clear();
            _skipClickable = false;
            _cancelClickable = false;
            for (int i = 0; i < _roomClickable.Length; i++) _roomClickable[i] = false;

            float scale = Sc();
            var card = new RectangleF(0.5f, 0.5f, Math.Max(0f, Width - 1f), Math.Max(0f, Height - 1f));
            using (GraphicsPath path = Theme.RoundRect(card, 20f * scale))
            {
                using (var brush = new SolidBrush(Theme.Surface)) g.FillPath(brush, path);
                using (var pen = new Pen(Theme.Border, 1f)) g.DrawPath(pen, path);
            }

            if (_snap == null)
            {
                TextRenderer.DrawText(g, Loc.SabBoardPlaceholder, _subFont, Rectangle.Round(card), Theme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
                    TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
                return;
            }

            if (_snap.IsLobby)
            {
                PaintLobby(g, card, scale);
                return;
            }

            if (_snap.IsMeeting)
            {
                PaintMeeting(g, card, scale);
                return;
            }

            PaintStation(g, card, scale);
            if (_snap.IsEnded) PaintEndedOverlay(g, card, scale);
            if (_taskDefId >= 0 && _snap.IsPlay) PaintTaskOverlay(g, card, scale);
        }

        private void PaintHeader(Graphics g, RectangleF card, float scale, bool showProgress)
        {
            int pad = S(14);
            var titleRect = new Rectangle((int)card.Left + pad, (int)card.Top + S(8), (int)card.Width - pad * 2, S(24));
            TextRenderer.DrawText(g, Loc.SabStationName, _titleFont, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            if (showProgress && _snap != null && !string.IsNullOrEmpty(_snap.Role))
            {
                string roleName = _snap.IsSaboteur ? Loc.SabRoleSaboteur : Loc.SabRoleCrew;
                string roleLabel = Loc.SabYouAre(roleName);
                // Monochrome hierarchy: the saboteur role is a solid white pill, crew is outlined.
                bool saboteur = _snap.IsSaboteur;
                Color roleFill = saboteur ? Theme.Accent : Theme.Surface2;
                Color roleEdge = saboteur ? Theme.Accent : Theme.Border;
                Color roleColor = saboteur ? Theme.TextOnAccent : Theme.Text;
                Size roleText = TextRenderer.MeasureText(g, roleLabel, _smallBoldFont,
                    new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                float pillW = roleText.Width + S(24);
                float pillH = S(22);
                var pill = new RectangleF(card.Left + (card.Width - pillW) / 2f, card.Top + S(8), pillW, pillH);
                using (GraphicsPath pillPath = Theme.RoundRect(pill, pillH / 2f))
                {
                    using (var b = new SolidBrush(roleFill)) g.FillPath(b, pillPath);
                    using (var pen = new Pen(roleEdge, 1f)) g.DrawPath(pen, pillPath);
                }
                TextRenderer.DrawText(g, roleLabel, _smallBoldFont, Rectangle.Round(pill), roleColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPrefix);
            }

            if (!showProgress || _snap == null || _snap.TotalTasks <= 0) return;

            int done = Math.Max(0, Math.Min(_snap.DoneTotal, _snap.TotalTasks));
            string label = Loc.SabTasksProgress(done, _snap.TotalTasks);
            var labelRect = new Rectangle((int)card.Left + pad, (int)card.Top + S(8), (int)card.Width - pad * 2, S(20));
            TextRenderer.DrawText(g, label, _smallBoldFont, labelRect, Theme.TextMuted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            int barW = S(150);
            var bar = new RectangleF(card.Right - pad - barW, card.Top + S(30), barW, Math.Max(3f, 4f * scale));
            using (GraphicsPath bg = Theme.RoundRect(bar, bar.Height / 2f))
            using (var b = new SolidBrush(Theme.Surface3)) g.FillPath(b, bg);
            float frac = _snap.TotalTasks > 0 ? (float)done / _snap.TotalTasks : 0f;
            frac = Math.Max(0f, Math.Min(1f, frac));
            if (frac > 0f)
            {
                var fill = new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * frac), bar.Height);
                using (GraphicsPath bg = Theme.RoundRect(fill, fill.Height / 2f))
                using (var b = new SolidBrush(Theme.Green)) g.FillPath(b, bg);
            }
        }

        private void PaintStation(Graphics g, RectangleF card, float scale)
        {
            PaintHeader(g, card, scale, true);

            int pad = S(14);
            float top = card.Top + S(44);
            float mapX = card.Left + pad;
            float mapY = top;
            float mapW = Math.Max(10f, card.Width - pad * 2);
            float mapH = Math.Max(10f, card.Bottom - pad - mapY);
            float gapX = Math.Max(10f, 18f * scale);
            float gapY = Math.Max(10f, 18f * scale);
            float roomW = (mapW - gapX * 2f) / 3f;
            float roomH = (mapH - gapY * 2f) / 3f;

            for (int r = 0; r < SabotageRules.RoomCount; r++)
            {
                int col = SabotageRules.RoomColumn(r);
                int row = SabotageRules.RoomRow(r);
                _roomRects[r] = new RectangleF(mapX + col * (roomW + gapX), mapY + row * (roomH + gapY), roomW, roomH);
            }

            // Corridors first, so the room cards sit on top of their ends.
            using (var corridor = new Pen(Theme.Border, Math.Max(2f, 5f * scale)))
            {
                corridor.StartCap = LineCap.Round;
                corridor.EndCap = LineCap.Round;
                for (int r = 0; r < SabotageRules.RoomCount; r++)
                {
                    foreach (int next in SabotageRules.Adjacency[r])
                    {
                        if (next <= r) continue;
                        PointF a = Center(_roomRects[r]);
                        PointF b = Center(_roomRects[next]);
                        g.DrawLine(corridor, a, b);
                    }
                }
            }
            using (var corridorLight = new Pen(Theme.Surface3, Math.Max(1f, 2f * scale)))
            {
                corridorLight.DashStyle = DashStyle.Dot;
                corridorLight.DashCap = DashCap.Round;
                for (int r = 0; r < SabotageRules.RoomCount; r++)
                {
                    foreach (int next in SabotageRules.Adjacency[r])
                    {
                        if (next <= r) continue;
                        PointF a = Center(_roomRects[r]);
                        PointF b = Center(_roomRects[next]);
                        g.DrawLine(corridorLight, a, b);
                    }
                }
            }

            SabPlayerView me = _snap.Me;
            int myRoom = me != null ? me.Room : -1;
            bool canMove = _snap.IsPlay && me != null && (me.Alive || !_snap.IsSaboteur);
            bool canSelect = _snap.IsPlay && me != null && me.Alive && _snap.IsSaboteur;

            // Pending task rooms for this player.
            var pendingInRoom = new int[SabotageRules.RoomCount];
            if (_snap.Tasks != null)
            {
                var done = new HashSet<int>(_snap.Done ?? new int[0]);
                foreach (int id in _snap.Tasks)
                {
                    if (done.Contains(id)) continue;
                    SabTaskDef def = SabotageRules.Task(id);
                    if (def != null && SabotageRules.IsValidRoom(def.Room)) pendingInRoom[def.Room]++;
                }
            }

            using (var bodyMark = new SolidBrush(Theme.Accent))
            using (var whitePen = new Pen(Theme.TextOnAccent, Math.Max(1.2f, 1.6f * scale)))
            {
                for (int r = 0; r < SabotageRules.RoomCount; r++)
                {
                    RectangleF rect = _roomRects[r];
                    bool myRoomHere = r == myRoom;
                    bool adjacent = canMove && myRoom >= 0 && SabotageRules.AreAdjacent(myRoom, r);
                    _roomClickable[r] = adjacent;
                    bool hoverRoom = adjacent && string.Equals(_hoverKey, "room:" + r, StringComparison.Ordinal);

                    Color fill = myRoomHere ? Theme.AccentSoft : (hoverRoom ? Theme.Surface3 : Theme.Surface2);
                    Color border = myRoomHere ? Theme.AccentLight : (hoverRoom ? Theme.Accent : Theme.Border);
                    using (GraphicsPath path = Theme.RoundRect(rect, 12f * scale))
                    {
                        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                        using (var pen = new Pen(border, myRoomHere || hoverRoom ? Math.Max(1.5f, 1.8f * scale) : 1f)) g.DrawPath(pen, path);
                    }

                    var nameRect = new Rectangle((int)rect.X + S(9), (int)rect.Y + S(6), (int)rect.Width - S(48), S(20));
                    TextRenderer.DrawText(g, Loc.SabRoomName(r), _roomFont, nameRect, myRoomHere ? Theme.Text : Theme.Text,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    if (myRoomHere)
                    {
                        var youRect = new Rectangle((int)rect.X + S(9), (int)rect.Y + S(25), (int)rect.Width - S(18), S(15));
                        TextRenderer.DrawText(g, Loc.SabYourRoomTag, _smallFont, youRect, Theme.AccentLight,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }

                    if (pendingInRoom[r] > 0)
                    {
                        float d = Math.Max(7f, 9f * scale);
                        var dot = new RectangleF(rect.Right - S(20), rect.Y + S(11), d, d);
                        using (var b = new SolidBrush(Theme.Amber)) g.FillEllipse(b, dot);
                        var countRect = new Rectangle((int)rect.Right - S(48), (int)rect.Y + S(7), S(24), S(18));
                        TextRenderer.DrawText(g, pendingInRoom[r].ToString(), _smallBoldFont, countRect, Theme.Amber,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }

                    // Bodies visible to this viewer in this room.
                    if (_snap.Bodies != null)
                    {
                        foreach (SabBody body in _snap.Bodies)
                        {
                            if (body.Room != r) continue;
                            float size = Math.Max(16f, 22f * scale);
                            var br = new RectangleF(rect.Right - size - S(8), rect.Bottom - size - S(8), size, size);
                            using (GraphicsPath bp = Theme.RoundRect(br, 5f * scale))
                                g.FillPath(bodyMark, bp);
                            g.DrawLine(whitePen, br.X + br.Width * 0.3f, br.Y + br.Height * 0.3f, br.Right - br.Width * 0.3f, br.Bottom - br.Height * 0.3f);
                            g.DrawLine(whitePen, br.Right - br.Width * 0.3f, br.Y + br.Height * 0.3f, br.X + br.Width * 0.3f, br.Bottom - br.Height * 0.3f);
                        }
                    }

                    // Tokens for connected players visible to this viewer in this room.
                    var here = new List<SabPlayerView>();
                    if (_snap.Players != null)
                    {
                        foreach (SabPlayerView p in _snap.Players)
                            if (!p.Hidden && p.Room == r) here.Add(p);
                    }
                    if (here.Count == 0) continue;

                    float tokenSize = Math.Min(24f * scale, Math.Max(14f, 26f * scale));
                    float spacing = tokenSize + Math.Max(3f, 4f * scale);
                    float maxWidth = rect.Width - 16f * scale;
                    if (here.Count * spacing - Math.Max(3f, 4f * scale) > maxWidth)
                        tokenSize = Math.Max(12f, (maxWidth - (here.Count - 1) * 3f * scale) / here.Count);
                    spacing = tokenSize + Math.Max(3f, 4f * scale);
                    float startX = rect.X + S(9);
                    float tokenY = rect.Bottom - tokenSize - S(8);

                    for (int i = 0; i < here.Count; i++)
                    {
                        SabPlayerView p = here[i];
                        var tr = new RectangleF(startX + i * spacing, tokenY, tokenSize, tokenSize);
                        if (p.Id != _snap.You) _tokenHits.Add(new TokenHit { PlayerId = p.Id, Rect = tr });
                        bool selected = !string.IsNullOrEmpty(_selectedTarget) &&
                                        string.Equals(_selectedTarget, p.Id, StringComparison.OrdinalIgnoreCase);
                        bool hoverToken = string.Equals(_hoverKey, "token:" + p.Id, StringComparison.Ordinal);
                        Color pcolor = PlayerColor(p.Color);

                        if (!p.Alive)
                        {
                            using (var deadFill = new SolidBrush(Theme.WithAlpha(Theme.Surface2, 200))) g.FillEllipse(deadFill, tr);
                            using (var pen = new Pen(Theme.WithAlpha(pcolor, 130), Math.Max(1.2f, 1.5f * scale)))
                            {
                                pen.DashStyle = DashStyle.Dash;
                                g.DrawEllipse(pen, tr);
                            }
                            using (var xpen = new Pen(Theme.WithAlpha(pcolor, 190), Math.Max(1.2f, 1.5f * scale)))
                            {
                                g.DrawLine(xpen, tr.X + tr.Width * 0.3f, tr.Y + tr.Height * 0.3f, tr.Right - tr.Width * 0.3f, tr.Bottom - tr.Height * 0.3f);
                                g.DrawLine(xpen, tr.Right - tr.Width * 0.3f, tr.Y + tr.Height * 0.3f, tr.X + tr.Width * 0.3f, tr.Bottom - tr.Height * 0.3f);
                            }
                        }
                        else
                        {
                            using (var tokenFill = new SolidBrush(pcolor)) g.FillEllipse(tokenFill, tr);
                            Color tokenBorder = p.Id == _snap.You ? Color.White : (selected || hoverToken ? Theme.Amber : Theme.Surface);
                            using (var pen = new Pen(tokenBorder, selected || p.Id == _snap.You ? Math.Max(2f, 2.2f * scale) : 1.5f * scale))
                                g.DrawEllipse(pen, tr);
                            string initial = string.IsNullOrEmpty(p.Name) ? "?" : p.Name.Substring(0, 1).ToUpperInvariant();
                            TextRenderer.DrawText(g, initial, _tokenFont, Rectangle.Round(tr), ContrastText(pcolor),
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                        }
                    }
                }
            }
        }

        private static PointF Center(RectangleF rect)
        {
            return new PointF(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
        }

        private void PaintLobby(Graphics g, RectangleF card, float scale)
        {
            int pad = S(18);
            var titleRect = new Rectangle((int)card.Left + pad, (int)card.Top + S(12), (int)card.Width - pad * 2, S(28));
            TextRenderer.DrawText(g, Loc.SabLobbyTitle, _titleFont, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            string sub = Loc.SabLobbySubtitle;
            var subRect = new Rectangle((int)card.Left + pad, (int)card.Top + S(40), (int)card.Width - pad * 2, S(20));
            TextRenderer.DrawText(g, sub, _subFont, subRect, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            int count = _snap.Players != null ? _snap.Players.Length : 0;
            int cols = 2, rows = 3;
            float gap = 12f * scale;
            float areaTop = card.Top + S(78);
            float areaBottom = card.Bottom - S(64);
            float areaLeft = card.Left + pad;
            float areaW = card.Width - pad * 2;
            float areaH = Math.Max(40f, areaBottom - areaTop);
            float cellW = (areaW - gap) / cols;
            float cellH = (areaH - gap * (rows - 1)) / rows;
            cellH = Math.Min(cellH, 105f * scale);
            float totalH = cellH * rows + gap * (rows - 1);
            float startY = areaTop + Math.Max(0f, (areaH - totalH) / 2f);

            using (var dash = new Pen(Theme.Border, Math.Max(1f, 1.2f * scale)))
            {
                dash.DashStyle = DashStyle.Dash;
                for (int i = 0; i < SabotageRules.MaxPlayers; i++)
                {
                    int col = i % cols, row = i / cols;
                    var cell = new RectangleF(areaLeft + col * (cellW + gap), startY + row * (cellH + gap), cellW, cellH);
                    if (i < count && _snap.Players != null)
                    {
                        SabPlayerView p = _snap.Players[i];
                        bool you = p.Id == _snap.You;
                        using (GraphicsPath path = Theme.RoundRect(cell, 14f * scale))
                        {
                            using (var b = new SolidBrush(you ? Theme.AccentSoft : Theme.Surface2)) g.FillPath(b, path);
                            using (var pen = new Pen(you ? Theme.AccentLight : Theme.Border, you ? Math.Max(1.4f, 1.6f * scale) : 1f)) g.DrawPath(pen, path);
                        }
                        float d = Math.Min(cellH - 22f * scale, 42f * scale);
                        d = Math.Max(20f, d);
                        var avatar = new RectangleF(cell.X + 14f * scale, cell.Y + (cell.Height - d) / 2f, d, d);
                        Color pc = PlayerColor(p.Color);
                        using (var b = new SolidBrush(pc)) g.FillEllipse(b, avatar);
                        string initial = string.IsNullOrEmpty(p.Name) ? "?" : p.Name.Substring(0, 1).ToUpperInvariant();
                        TextRenderer.DrawText(g, initial, _cardNameFont, Rectangle.Round(avatar), ContrastText(pc),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

                        int textLeft = (int)(avatar.Right + 12f * scale);
                        int textW = Math.Max(0, (int)cell.Right - textLeft - S(8));
                        var nameRect = new Rectangle(textLeft, (int)cell.Y + S(12), textW, S(22));
                        TextRenderer.DrawText(g, p.Name, _cardNameFont, nameRect, Theme.Text,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                        var tags = new List<string>();
                        if (p.Host) tags.Add(Loc.SabHostTag);
                        if (you) tags.Add(Loc.SabYouTag);
                        if (p.Bot) tags.Add(Loc.SabBotTag);
                        var tagRect = new Rectangle(textLeft, (int)cell.Y + S(36), textW, S(18));
                        TextRenderer.DrawText(g, string.Join("  ·  ", tags), _smallFont, tagRect, you ? Theme.AccentLight : Theme.TextMuted,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                    else
                    {
                        using (GraphicsPath path = Theme.RoundRect(cell, 14f * scale)) g.DrawPath(dash, path);
                        TextRenderer.DrawText(g, Loc.SabOpenSlot, _smallFont, Rectangle.Round(cell), Theme.TextFaint,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }
                }
            }

            string footer = count >= SabotageRules.MinPlayers ? Loc.SabLobbyReadyHint : Loc.SabLobbyHint(SabotageRules.MinPlayers - count);
            var footerRect = new Rectangle((int)card.Left + pad, (int)card.Bottom - S(50), (int)card.Width - pad * 2, S(36));
            TextRenderer.DrawText(g, footer, _subFont, footerRect, count >= SabotageRules.MinPlayers ? Theme.Green : Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        private void PaintMeeting(Graphics g, RectangleF card, float scale)
        {
            int pad = S(18);
            bool body = string.Equals(_snap.Meeting != null ? _snap.Meeting.Reason : string.Empty, "body", StringComparison.OrdinalIgnoreCase);
            string title = body ? Loc.SabMeetingBodyTitle : Loc.SabMeetingEmergencyTitle;

            var titleRect = new Rectangle((int)card.Left + pad, (int)card.Top + S(12), (int)card.Width - pad * 2 - S(80), S(26));
            TextRenderer.DrawText(g, title, _titleFont, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            long remaining = MeetingRemainingMs();
            int seconds = (int)Math.Ceiling(remaining / 1000.0);
            var timeRect = new Rectangle((int)card.Right - pad - S(78), (int)card.Top + S(12), S(78), S(26));
            TextRenderer.DrawText(g, Loc.SabMeetingTime(Math.Max(0, seconds)), _titleFont, timeRect,
                seconds <= 10 ? Theme.Accent : Theme.TextMuted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            SabMeetingView meeting = _snap.Meeting;
            string subtitle = meeting == null ? string.Empty
                : body ? Loc.SabMeetingReported(meeting.CalledByName, meeting.VictimName)
                       : Loc.SabMeetingCalled(meeting.CalledByName);
            var subRect = new Rectangle((int)card.Left + pad, (int)card.Top + S(39), (int)card.Width - pad * 2, S(20));
            TextRenderer.DrawText(g, subtitle, _subFont, subRect, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            SabPlayerView me = _snap.Me;
            bool canVote = me != null && me.Alive && meeting != null;
            string yourVote = meeting != null ? meeting.YourVote : null;
            var votedBy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (meeting != null && meeting.VotedBy != null)
                foreach (string id in meeting.VotedBy) votedBy.Add(id);

            int count = _snap.Players != null ? _snap.Players.Length : 0;
            int rows = Math.Max(1, (count + 1) / 2);
            float gap = Math.Max(8f, 10f * scale);
            float gridTop = card.Top + S(68);
            float gridBottom = card.Bottom - S(86);
            float gridLeft = card.Left + pad;
            float gridW = card.Width - pad * 2;
            float gridH = Math.Max(60f, gridBottom - gridTop);
            float cellW = (gridW - gap) / 2f;
            float cellH = (gridH - gap * (rows - 1)) / rows;
            cellH = Math.Min(cellH, 116f * scale);

            if (_snap.Players != null)
            {
                for (int i = 0; i < count; i++)
                {
                    SabPlayerView p = _snap.Players[i];
                    int col = i % 2, row = i / 2;
                    var cell = new RectangleF(gridLeft + col * (cellW + gap), gridTop + row * (cellH + gap), cellW, cellH);
                    bool alive = p.Alive;
                    bool you = p.Id == _snap.You;
                    bool selected = isVoteFor(yourVote, p.Id);
                    bool clickable = canVote && alive && !you;
                    string key = "vote:" + p.Id;
                    bool hover = clickable && string.Equals(_hoverKey, key, StringComparison.Ordinal);
                    if (clickable) _voteRects[p.Id] = cell;

                    using (GraphicsPath path = Theme.RoundRect(cell, 14f * scale))
                    {
                        Color fill = selected ? Theme.AccentSoft : (hover ? Theme.Surface3 : (alive ? Theme.Surface2 : Theme.Surface));
                        Color border = selected ? Theme.AccentLight : (hover ? Theme.Accent : (alive ? Theme.Border : Theme.BorderSoft));
                        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                        using (var pen = new Pen(border, selected ? Math.Max(1.6f, 2f * scale) : 1f))
                        {
                            if (!alive) pen.DashStyle = DashStyle.Dash;
                            g.DrawPath(pen, path);
                        }
                    }

                    float d = Math.Min(cellH - 24f * scale, 42f * scale);
                    d = Math.Max(22f, d);
                    var avatar = new RectangleF(cell.X + 14f * scale, cell.Y + (cell.Height - d) / 2f, d, d);
                    Color pc = PlayerColor(p.Color);
                    if (alive)
                    {
                        using (var b = new SolidBrush(pc)) g.FillEllipse(b, avatar);
                        string initial = string.IsNullOrEmpty(p.Name) ? "?" : p.Name.Substring(0, 1).ToUpperInvariant();
                        TextRenderer.DrawText(g, initial, _cardNameFont, Rectangle.Round(avatar), ContrastText(pc),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    }
                    else
                    {
                        using (var b = new SolidBrush(Theme.Surface3)) g.FillEllipse(b, avatar);
                        using (var pen = new Pen(Theme.TextFaint, Math.Max(1.2f, 1.4f * scale)))
                        {
                            g.DrawLine(pen, avatar.X + avatar.Width * 0.3f, avatar.Y + avatar.Height * 0.3f, avatar.Right - avatar.Width * 0.3f, avatar.Bottom - avatar.Height * 0.3f);
                            g.DrawLine(pen, avatar.Right - avatar.Width * 0.3f, avatar.Y + avatar.Height * 0.3f, avatar.X + avatar.Width * 0.3f, avatar.Bottom - avatar.Height * 0.3f);
                        }
                    }

                    int textLeft = (int)(avatar.Right + 12f * scale);
                    int textW = Math.Max(0, (int)cell.Right - textLeft - S(10));
                    var nameRect = new Rectangle(textLeft, (int)cell.Y + S(13), textW, S(22));
                    TextRenderer.DrawText(g, p.Name, _cardNameFont, nameRect, alive ? Theme.Text : Theme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    var tags = new List<string>();
                    if (you) tags.Add(Loc.SabYouTag);
                    if (!alive) tags.Add(Loc.SabDeadTag);
                    else if (votedBy.Contains(p.Id)) tags.Add(Loc.SabVotedTag);
                    var tagRect = new Rectangle(textLeft, (int)cell.Y + S(37), textW, S(18));
                    Color tagColor = !alive ? Theme.TextFaint : (votedBy.Contains(p.Id) ? Theme.Green : (you ? Theme.AccentLight : Theme.TextMuted));
                    TextRenderer.DrawText(g, string.Join("  ·  ", tags), _smallFont, tagRect, tagColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    if (selected)
                    {
                        var badge = new RectangleF(cell.Right - S(30), cell.Y + (cell.Height - S(20)) / 2f, S(20), S(20));
                        using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, badge);
                        TextRenderer.DrawText(g, "✓", _smallBoldFont, Rectangle.Round(badge), Theme.TextOnAccent,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    }
                }
            }

            bool skipSelected = string.Equals(yourVote, "skip", StringComparison.OrdinalIgnoreCase);
            float skipW = Math.Min(gridW, 220f * scale);
            _skipRect = new RectangleF(gridLeft + (gridW - skipW) / 2f, card.Bottom - S(74), skipW, S(34));
            _skipClickable = canVote;
            bool skipHover = canVote && string.Equals(_hoverKey, "skip", StringComparison.Ordinal);
            using (GraphicsPath path = Theme.RoundRect(_skipRect, 8f * scale))
            {
                Color fill = skipSelected ? Theme.AccentSoft : (skipHover ? Theme.Surface3 : Theme.Surface2);
                Color border = skipSelected ? Theme.AccentLight : (skipHover ? Theme.Accent : Theme.Border);
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var pen = new Pen(border, skipSelected ? Math.Max(1.5f, 1.8f * scale) : 1f)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Loc.SabSkipVote, _smallBoldFont, Rectangle.Round(_skipRect), canVote ? Theme.Text : Theme.TextFaint,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            string hint;
            Color hintColor = Theme.TextMuted;
            if (me == null || !me.Alive)
            {
                hint = Loc.SabGhostNoVote;
                hintColor = Theme.TextFaint;
            }
            else if (!string.IsNullOrEmpty(yourVote))
            {
                hint = Loc.SabVoteRecorded;
                hintColor = Theme.Green;
            }
            else
            {
                hint = Loc.SabVoteHint;
            }
            var hintRect = new Rectangle((int)card.Left + pad, (int)card.Bottom - S(36), (int)card.Width - pad * 2, S(22));
            TextRenderer.DrawText(g, hint, _smallFont, hintRect, hintColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static bool isVoteFor(string vote, string id)
        {
            return !string.IsNullOrEmpty(vote) && string.Equals(vote, id, StringComparison.OrdinalIgnoreCase);
        }

        private void PaintEndedOverlay(Graphics g, RectangleF card, float scale)
        {
            using (var shade = new SolidBrush(Color.FromArgb(185, Theme.Bg)))
                g.FillRectangle(shade, card);
            float w = Math.Min(card.Width - S(40), 400f * scale);
            float h = Math.Min(card.Height - S(40), 190f * scale);
            var panel = new RectangleF(card.X + (card.Width - w) / 2f, card.Y + (card.Height - h) / 2f, w, h);
            using (GraphicsPath path = Theme.RoundRect(panel, 18f * scale))
            {
                using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
                using (var pen = new Pen(Theme.Border, 1f)) g.DrawPath(pen, path);
            }

            bool crewWon = string.Equals(_snap.Winner, "crew", StringComparison.OrdinalIgnoreCase);
            bool sabWon = string.Equals(_snap.Winner, "saboteur", StringComparison.OrdinalIgnoreCase);
            string title = crewWon ? Loc.SabWinnerCrew : (sabWon ? Loc.SabWinnerSaboteur : Loc.SabMatchClosed);
            Color titleColor = crewWon ? Theme.Green : (sabWon ? Theme.Red : Theme.Text);
            var titleRect = new Rectangle((int)panel.X + S(16), (int)panel.Y + S(18), (int)panel.Width - S(32), S(34));
            TextRenderer.DrawText(g, title, _resultFont, titleRect, titleColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string reason = Loc.SabEndReason(_snap.Reason);
            var reasonRect = new Rectangle((int)panel.X + S(20), (int)panel.Y + S(58), (int)panel.Width - S(40), S(44));
            TextRenderer.DrawText(g, reason, _subFont, reasonRect, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak |
                TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);

            string body = string.Empty;
            Color bodyColor = Theme.TextMuted;
            if (crewWon || sabWon)
            {
                bool youSab = _snap.IsSaboteur;
                bool youWon = (crewWon && !youSab) || (sabWon && youSab);
                body = (youWon ? Loc.SabYouWon : Loc.SabYouLost) + "  " + Loc.SabYouWere(youSab ? Loc.SabRoleSaboteur : Loc.SabRoleCrew);
                bodyColor = youWon ? Theme.Green : Theme.TextMuted;
            }
            var bodyRect = new Rectangle((int)panel.X + S(20), (int)panel.Bottom - S(54), (int)panel.Width - S(40), S(38));
            TextRenderer.DrawText(g, body, _smallBoldFont, bodyRect, bodyColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        private void PaintTaskOverlay(Graphics g, RectangleF card, float scale)
        {
            using (var shade = new SolidBrush(Color.FromArgb(175, Theme.Bg)))
                g.FillRectangle(shade, card);

            float w = Math.Min(card.Width - S(36), 430f * scale);
            float h = Math.Min(card.Height - S(36), 270f * scale);
            var panel = new RectangleF(card.X + (card.Width - w) / 2f, card.Y + (card.Height - h) / 2f, w, h);
            using (GraphicsPath path = Theme.RoundRect(panel, 18f * scale))
            {
                using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);
                using (var pen = new Pen(Theme.Border, 1f)) g.DrawPath(pen, path);
            }

            string title = Loc.SabTaskTitle(_taskDefId);
            var titleRect = new Rectangle((int)panel.X + S(18), (int)panel.Y + S(14), (int)panel.Width - S(36), S(28));
            TextRenderer.DrawText(g, title, _taskTitleFont, titleRect, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            string instruction = Loc.SabTaskInstruction;
            var insRect = new Rectangle((int)panel.X + S(18), (int)panel.Y + S(43), (int)panel.Width - S(36), S(20));
            TextRenderer.DrawText(g, instruction, _subFont, insRect, Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            if (_taskSeq != null)
            {
                float dot = Math.Max(18f, 22f * scale);
                float seqGap = Math.Max(10f, 14f * scale);
                float total = _taskSeq.Length * dot + (_taskSeq.Length - 1) * seqGap;
                float seqX = panel.X + (panel.Width - total) / 2f;
                float seqY = panel.Y + S(76);
                for (int i = 0; i < _taskSeq.Length; i++)
                {
                    var dr = new RectangleF(seqX + i * (dot + seqGap), seqY, dot, dot);
                    int color = _taskSeq[i];
                    bool done = i < _taskStep;
                    using (var b = new SolidBrush(done ? Theme.WithAlpha(TaskColors[color], 70) : TaskColors[color]))
                        g.FillEllipse(b, dr);
                    using (var pen = new Pen(done ? Theme.Green : Theme.Border, done ? Math.Max(2f, 2.2f * scale) : 1f))
                        g.DrawEllipse(pen, dr);
                    DrawTaskGlyph(g, color, dr);
                }
            }

            float tile = Math.Max(44f, 56f * scale);
            float tileGap = Math.Max(8f, 12f * scale);
            float rowW = 4 * tile + 3 * tileGap;
            float tilesX = panel.X + (panel.Width - rowW) / 2f;
            float tilesY = panel.Y + S(116);
            for (int i = 0; i < 4; i++)
            {
                _taskTiles[i] = new RectangleF(tilesX + i * (tile + tileGap), tilesY, tile, tile);
                bool hover = string.Equals(_hoverKey, "tile:" + i, StringComparison.Ordinal);
                using (GraphicsPath tp = Theme.RoundRect(_taskTiles[i], 14f * scale))
                {
                    using (var b = new SolidBrush(hover ? Theme.Surface3 : TaskColors[i])) g.FillPath(b, tp);
                    using (var pen = new Pen(hover ? Theme.Accent : Color.FromArgb(70, 255, 255, 255), hover ? Math.Max(1.8f, 2f * scale) : 1f))
                        g.DrawPath(pen, tp);
                }
                DrawTaskGlyph(g, i, _taskTiles[i]);
            }

            if (_taskWrong)
            {
                var warnRect = new Rectangle((int)panel.X + S(18), (int)panel.Y + S(180), (int)panel.Width - S(36), S(20));
                TextRenderer.DrawText(g, Loc.SabTaskWrong, _smallBoldFont, warnRect, Theme.Red,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            float cw = Math.Max(84f, 96f * scale), ch = Math.Max(28f, 32f * scale);
            _cancelRect = new RectangleF(panel.Right - cw - S(16), panel.Bottom - ch - S(14), cw, ch);
            _cancelClickable = true;
            bool cancelHover = string.Equals(_hoverKey, "cancel", StringComparison.Ordinal);
            using (GraphicsPath cp = Theme.RoundRect(_cancelRect, 8f * scale))
            {
                using (var b = new SolidBrush(cancelHover ? Theme.Surface3 : Theme.Surface2)) g.FillPath(b, cp);
                using (var pen = new Pen(cancelHover ? Theme.Border : Theme.BorderSoft, 1f)) g.DrawPath(pen, cp);
            }
            TextRenderer.DrawText(g, Loc.SabCancel, _smallBoldFont, Rectangle.Round(_cancelRect), Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        private void DrawTaskGlyph(Graphics g, int kind, RectangleF rect)
        {
            float size = Math.Min(rect.Width, rect.Height);
            float cx = rect.X + rect.Width / 2f;
            float cy = rect.Y + rect.Height / 2f;
            float r = size * 0.22f;
            using (var pen = new Pen(Color.White, Math.Max(1.4f, 2f * Sc())))
            {
                pen.LineJoin = LineJoin.Round;
                switch (kind & 3)
                {
                    case 0:
                        g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
                        break;
                    case 1:
                        g.DrawRectangle(pen, cx - r, cy - r, r * 2f, r * 2f);
                        break;
                    case 2:
                        g.DrawPolygon(pen, new[]
                        {
                            new PointF(cx, cy - r * 1.15f),
                            new PointF(cx + r * 1.15f, cy + r * 0.9f),
                            new PointF(cx - r * 1.15f, cy + r * 0.9f)
                        });
                        break;
                    default:
                        g.DrawPolygon(pen, new[]
                        {
                            new PointF(cx, cy - r * 1.2f),
                            new PointF(cx + r * 1.2f, cy),
                            new PointF(cx, cy + r * 1.2f),
                            new PointF(cx - r * 1.2f, cy)
                        });
                        break;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _subFont.Dispose();
                _roomFont.Dispose();
                _smallFont.Dispose();
                _smallBoldFont.Dispose();
                _tokenFont.Dispose();
                _resultFont.Dispose();
                _cardNameFont.Dispose();
                _taskTitleFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BluetoothChat.Controls
{
    /// <summary>
    /// Hand-drawn board for Chess, Caro and Tag. All pieces, stones and tokens are drawn
    /// with GDI+ shapes, so the board never depends on emoji or special fonts.
    /// </summary>
    public sealed class GameBoard : Control
    {
        private BoardGame _game;
        private int _myPlayer = BoardGame.PlayerHost;
        private int _selRow = -1, _selCol = -1;
        private readonly List<GameCell> _targets = new List<GameCell>();
        private int _preFromRow = -1, _preFromCol = -1, _preToRow = -1, _preToCol = -1;
        private int _hoverRow = -1, _hoverCol = -1;
        private RectangleF _boardRect;
        private float _cell;
        private readonly Font _placeholderFont = Theme.Ui(10.5f);
        private string _placeholder = string.Empty;

        public event Action<int, int> CellClicked;
        public event Action CancelClicked;

        public GameBoard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            TabStop = false;
            Font = Theme.Ui(9.5f);
        }

        public string Placeholder
        {
            get { return _placeholder; }
            set
            {
                _placeholder = value ?? string.Empty;
                Invalidate();
            }
        }

        public BoardGame Game { get { return _game; } }

        private float Sc()
        {
            return DeviceDpi > 0 ? DeviceDpi / 96f : 1f;
        }

        public void SetGame(BoardGame game, int myPlayer)
        {
            _game = game;
            _myPlayer = myPlayer;
            ClearSelection();
            ClearPreMove();
            _hoverRow = _hoverCol = -1;
            Invalidate();
        }

        public void ClearSelection()
        {
            _selRow = _selCol = -1;
            _targets.Clear();
        }

        public void SetSelection(int row, int col, IEnumerable<GameCell> targets)
        {
            _selRow = row;
            _selCol = col;
            _targets.Clear();
            if (targets != null) _targets.AddRange(targets);
            Invalidate();
        }

        public int SelectedRow { get { return _selRow; } }
        public int SelectedCol { get { return _selCol; } }

        public void SetPreMove(int fromRow, int fromCol, int toRow, int toCol)
        {
            _preFromRow = fromRow;
            _preFromCol = fromCol;
            _preToRow = toRow;
            _preToCol = toCol;
            Invalidate();
        }

        public void ClearPreMove()
        {
            if (_preFromRow < 0 && _preFromCol < 0 && _preToRow < 0 && _preToCol < 0) return;
            _preFromRow = _preFromCol = _preToRow = _preToCol = -1;
            Invalidate();
        }

        public bool HasPreMove
        {
            get { return _preFromRow >= 0 && _preFromCol >= 0 && _preToRow >= 0 && _preToCol >= 0; }
        }

        // ---------------------------------------------------------------- geometry + input

        private void ComputeGeometry()
        {
            float margin = 8f * Sc();
            float side = Math.Max(0f, Math.Min(ClientSize.Width, ClientSize.Height) - margin * 2f);
            _boardRect = new RectangleF((ClientSize.Width - side) / 2f, (ClientSize.Height - side) / 2f, side, side);
            int count = 8;
            if (_game != null)
            {
                if (_game.Kind == GameKind.Caro) count = CaroGame.Size;
                else if (_game.Kind == GameKind.Tag) count = TagGame.Size;
            }
            _cell = side > 0 ? side / count : 0f;
        }

        private bool TryCellAt(Point point, out int row, out int col)
        {
            row = col = -1;
            if (_game == null || _cell <= 0f) return false;
            if (point.X < _boardRect.Left || point.X >= _boardRect.Right ||
                point.Y < _boardRect.Top || point.Y >= _boardRect.Bottom) return false;

            int count = _game.Kind == GameKind.Caro ? CaroGame.Size : _game.Kind == GameKind.Tag ? TagGame.Size : 8;
            int dc = (int)((point.X - _boardRect.Left) / _cell);
            int dr = (int)((point.Y - _boardRect.Top) / _cell);
            if (dr < 0 || dr >= count || dc < 0 || dc >= count) return false;

            if (_game.Kind == GameKind.Chess && _myPlayer == BoardGame.PlayerGuest)
            {
                row = 7 - dr;
                col = 7 - dc;
            }
            else
            {
                row = dr;
                col = dc;
            }
            return true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int row, col;
            if (TryCellAt(e.Location, out row, out col))
            {
                if (row != _hoverRow || col != _hoverCol)
                {
                    _hoverRow = row;
                    _hoverCol = col;
                    Invalidate();
                }
                Cursor = Cursors.Hand;
            }
            else
            {
                if (_hoverRow != -1 || _hoverCol != -1)
                {
                    _hoverRow = _hoverCol = -1;
                    Invalidate();
                }
                Cursor = Cursors.Default;
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverRow != -1 || _hoverCol != -1)
            {
                _hoverRow = _hoverCol = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                Action cancel = CancelClicked;
                if (cancel != null) cancel();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            int row, col;
            if (!TryCellAt(e.Location, out row, out col)) return;
            Action<int, int> handler = CellClicked;
            if (handler != null) handler(row, col);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _placeholderFont.Dispose();
            base.Dispose(disposing);
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            ComputeGeometry();
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_game == null || _boardRect.Width <= 2f)
            {
                PaintPlaceholder(g);
                return;
            }

            // Rounded card behind the board.
            float grow = 6f * Sc();
            var card = RectangleF.Inflate(_boardRect, grow, grow);
            using (GraphicsPath path = Theme.RoundRect(card, 20f * Sc()))
            using (var fill = new SolidBrush(Theme.ChatBg))
            using (var border = new Pen(Theme.Border, Math.Max(1f, 1.2f * Sc())))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            switch (_game.Kind)
            {
                case GameKind.Chess: PaintChess(g); break;
                case GameKind.Caro: PaintCaro(g); break;
                default: PaintTag(g); break;
            }
        }

        private void PaintPlaceholder(Graphics g)
        {
            using (var card = new SolidBrush(Theme.ChatBg))
            using (var pen = new Pen(Theme.BorderSoft, Math.Max(1f, 1.2f * Sc())))
            {
                using (GraphicsPath path = Theme.RoundRect(_boardRect, 20f * Sc()))
                {
                    g.FillPath(card, path);
                    g.DrawPath(pen, path);
                }
            }
            Rectangle rect = Rectangle.Round(RectangleF.Inflate(_boardRect, -20f * Sc(), -20f * Sc()));
            if (rect.Width <= 0 || rect.Height <= 0) return;
            TextRenderer.DrawText(g, _placeholder, _placeholderFont, rect, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        // ---------------------------------------------------------------- chess

        private void PaintChess(Graphics g)
        {
            var chess = (ChessGame)_game;
            float x0 = _boardRect.X, y0 = _boardRect.Y, cell = _cell;
            bool flip = _myPlayer == BoardGame.PlayerGuest;

            Color light = Color.FromArgb(230, 230, 230);
            Color dark = Color.FromArgb(112, 112, 112);

            using (var lightBrush = new SolidBrush(light))
            using (var darkBrush = new SolidBrush(dark))
            {
                for (int dr = 0; dr < 8; dr++)
                {
                    for (int dc = 0; dc < 8; dc++)
                    {
                        var r = new RectangleF(x0 + dc * cell, y0 + dr * cell, cell + 0.5f, cell + 0.5f);
                        g.FillRectangle((dr + dc) % 2 == 0 ? lightBrush : darkBrush, r);
                    }
                }
            }

            // Last move + selection highlights.
            if (chess.LastToRow >= 0)
            {
                using (var brush = new SolidBrush(Color.FromArgb(88, 255, 255, 255)))
                {
                    FillChessCell(g, brush, chess.LastFromRow, chess.LastFromCol, flip, x0, y0, cell);
                    FillChessCell(g, brush, chess.LastToRow, chess.LastToCol, flip, x0, y0, cell);
                }
            }
            if (_selRow >= 0)
            {
                using (var brush = new SolidBrush(Color.FromArgb(128, 255, 255, 255)))
                    FillChessCell(g, brush, _selRow, _selCol, flip, x0, y0, cell);
            }
            if (HasPreMove)
            {
                using (var brush = new SolidBrush(Color.FromArgb(96, 255, 255, 255)))
                {
                    FillChessCell(g, brush, _preFromRow, _preFromCol, flip, x0, y0, cell);
                    FillChessCell(g, brush, _preToRow, _preToCol, flip, x0, y0, cell);
                }
            }

            // Check highlight on the king in check.
            if (chess.InCheck(chess.CurrentPlayer))
            {
                int king = chess.CurrentPlayer == ChessGame.White ? ChessGame.King : -ChessGame.King;
                for (int r = 0; r < 8; r++)
                {
                    for (int c = 0; c < 8; c++)
                    {
                        if (chess.PieceAt(r, c) != king) continue;
                        using (var brush = new SolidBrush(Color.FromArgb(140, 28, 28, 28)))
                            FillChessCell(g, brush, r, c, flip, x0, y0, cell);
                    }
                }
            }

            // Legal target hints.
            foreach (GameCell target in _targets)
            {
                PointF center = ChessCenter(target.Row, target.Col, flip, x0, y0, cell);
                bool capture = chess.PieceAt(target.Row, target.Col) != 0;
                if (capture)
                {
                    float radius = cell * 0.44f;
                    using (var pen = new Pen(Color.FromArgb(180, 42, 42, 42), Math.Max(2f, cell * 0.07f)))
                        g.DrawEllipse(pen, center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
                }
                else
                {
                    float radius = cell * 0.14f;
                    using (var brush = new SolidBrush(Color.FromArgb(150, 42, 42, 42)))
                        g.FillEllipse(brush, center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
                }
            }

            // Pieces: drawing of each chessman (not letters) with a contrasting outline so
            // both sides stay readable on light and dark squares.
            for (int r = 0; r < 8; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    int piece = chess.PieceAt(r, c);
                    if (piece == 0) continue;
                    PointF center = ChessCenter(r, c, flip, x0, y0, cell);
                    PaintChessPiece(g, piece, center, cell);
                }
            }

            // Queued premove: an arrow over the pieces shows where the move will go.
            if (HasPreMove)
                PaintChessPreMoveArrow(g, flip, x0, y0, cell);
        }

        private void PaintChessPreMoveArrow(Graphics g, bool flip, float x0, float y0, float cell)
        {
            PointF from = ChessCenter(_preFromRow, _preFromCol, flip, x0, y0, cell);
            PointF to = ChessCenter(_preToRow, _preToCol, flip, x0, y0, cell);
            float dx = to.X - from.X, dy = to.Y - from.Y;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length < 1f) return;

            float ux = dx / length, uy = dy / length;
            float startInset = cell * 0.30f;
            float endInset = cell * 0.18f;
            float head = Math.Max(7f * Sc(), cell * 0.26f);
            float wing = head * 0.62f;

            var start = new PointF(from.X + ux * startInset, from.Y + uy * startInset);
            var end = new PointF(to.X - ux * endInset, to.Y - uy * endInset);
            var left = new PointF(end.X - ux * head - uy * wing, end.Y - uy * head + ux * wing);
            var right = new PointF(end.X - ux * head + uy * wing, end.Y - uy * head - ux * wing);

            using (var halo = new Pen(Color.FromArgb(150, 0, 0, 0), Math.Max(5f * Sc(), cell * 0.17f)))
            using (var line = new Pen(Color.FromArgb(235, 255, 255, 255), Math.Max(2.5f * Sc(), cell * 0.075f)))
            {
                halo.StartCap = halo.EndCap = LineCap.Round;
                halo.LineJoin = LineJoin.Round;
                line.StartCap = line.EndCap = LineCap.Round;
                line.LineJoin = LineJoin.Round;

                g.DrawLine(halo, start, end);
                g.DrawLine(halo, end, left);
                g.DrawLine(halo, end, right);

                g.DrawLine(line, start, end);
                g.DrawLine(line, end, left);
                g.DrawLine(line, end, right);
            }
        }

        // Hand-built vector silhouettes in a 0..100 design box. Every piece is a small set of
        // overlapping shapes (head, collar, body, base...) filled as one silhouette and outlined,
        // so a pawn, rook, knight, bishop, queen and king are instantly recognisable.
        private static readonly Dictionary<int, GraphicsPath> PieceShapes = CreatePieceShapes();

        private static Dictionary<int, GraphicsPath> CreatePieceShapes()
        {
            var shapes = new Dictionary<int, GraphicsPath>();
            shapes[ChessGame.Pawn] = BuildPawn();
            shapes[ChessGame.Rook] = BuildRook();
            shapes[ChessGame.Knight] = BuildKnight();
            shapes[ChessGame.Bishop] = BuildBishop();
            shapes[ChessGame.Queen] = BuildQueen();
            shapes[ChessGame.King] = BuildKing();
            return shapes;
        }

        private static GraphicsPath NewShape()
        {
            return new GraphicsPath(FillMode.Winding);
        }

        private static void AddRoundedRect(GraphicsPath path, float x, float y, float w, float h, float r)
        {
            float d = Math.Min(r * 2f, Math.Min(w, h));
            if (d <= 0f)
            {
                path.AddRectangle(new RectangleF(x, y, w, h));
                return;
            }
            path.AddArc(x, y, d, d, 180f, 90f);
            path.AddArc(x + w - d, y, d, d, 270f, 90f);
            path.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
            path.AddArc(x, y + h - d, d, d, 90f, 90f);
            path.CloseFigure();
        }

        private static GraphicsPath BuildPawn()
        {
            GraphicsPath p = NewShape();
            p.AddEllipse(36f, 12f, 28f, 28f);
            AddRoundedRect(p, 39f, 38f, 22f, 9f, 4f);
            p.StartFigure();
            p.AddBezier(43f, 46f, 38f, 55f, 32f, 65f, 31f, 76f);
            p.AddLine(31f, 76f, 69f, 76f);
            p.AddBezier(69f, 76f, 68f, 65f, 62f, 55f, 57f, 46f);
            p.CloseFigure();
            AddRoundedRect(p, 26f, 74f, 48f, 10f, 4f);
            AddRoundedRect(p, 21f, 83f, 58f, 11f, 4f);
            return p;
        }

        private static GraphicsPath BuildRook()
        {
            GraphicsPath p = NewShape();
            p.AddPolygon(new[]
            {
                new PointF(24f, 10f), new PointF(37f, 10f), new PointF(37f, 19f),
                new PointF(44f, 19f), new PointF(44f, 10f), new PointF(56f, 10f),
                new PointF(56f, 19f), new PointF(63f, 19f), new PointF(63f, 10f),
                new PointF(76f, 10f), new PointF(76f, 29f), new PointF(70f, 34f),
                new PointF(70f, 67f), new PointF(75f, 73f), new PointF(75f, 79f),
                new PointF(25f, 79f), new PointF(25f, 73f), new PointF(30f, 67f),
                new PointF(30f, 34f), new PointF(24f, 29f)
            });
            AddRoundedRect(p, 23f, 77f, 54f, 9f, 3f);
            AddRoundedRect(p, 18f, 85f, 64f, 9f, 4f);
            return p;
        }

        private static GraphicsPath BuildKnight()
        {
            GraphicsPath p = NewShape();
            p.StartFigure();
            p.AddLine(34f, 84f, 68f, 84f);
            p.AddLine(68f, 84f, 68f, 78f);
            p.AddBezier(68f, 78f, 76f, 72f, 80f, 62f, 78f, 52f);
            p.AddBezier(78f, 52f, 76f, 44f, 70f, 37f, 62f, 33f);
            p.AddBezier(62f, 33f, 66f, 27f, 68f, 19f, 66f, 11f);
            p.AddLine(66f, 11f, 58f, 21f);
            p.AddLine(58f, 21f, 52f, 13f);
            p.AddLine(52f, 13f, 48f, 27f);
            p.AddBezier(48f, 27f, 40f, 33f, 34f, 43f, 32f, 55f);
            p.AddBezier(32f, 55f, 30f, 65f, 31f, 73f, 34f, 78f);
            p.CloseFigure();
            AddRoundedRect(p, 24f, 80f, 52f, 9f, 3f);
            AddRoundedRect(p, 18f, 88f, 64f, 8f, 3f);
            return p;
        }

        private static GraphicsPath BuildBishop()
        {
            GraphicsPath p = NewShape();
            p.AddEllipse(45f, 6f, 10f, 10f);
            p.StartFigure();
            p.AddBezier(50f, 16f, 64f, 22f, 70f, 38f, 68f, 52f);
            p.AddBezier(68f, 52f, 66f, 64f, 60f, 70f, 56f, 74f);
            p.AddLine(56f, 74f, 44f, 74f);
            p.AddBezier(44f, 74f, 40f, 70f, 34f, 64f, 32f, 52f);
            p.AddBezier(32f, 52f, 30f, 38f, 36f, 22f, 50f, 16f);
            p.CloseFigure();
            AddRoundedRect(p, 35f, 71f, 30f, 8f, 3f);
            AddRoundedRect(p, 27f, 77f, 46f, 9f, 4f);
            AddRoundedRect(p, 20f, 85f, 60f, 9f, 4f);
            return p;
        }

        private static GraphicsPath BuildQueen()
        {
            GraphicsPath p = NewShape();
            p.AddPolygon(new[]
            {
                new PointF(28f, 64f), new PointF(18f, 28f), new PointF(36f, 44f),
                new PointF(38f, 18f), new PointF(47f, 40f), new PointF(50f, 12f),
                new PointF(53f, 40f), new PointF(62f, 18f), new PointF(64f, 44f),
                new PointF(82f, 28f), new PointF(72f, 64f)
            });
            float[] ballX = { 18f, 38f, 50f, 62f, 82f };
            float[] ballY = { 25f, 15f, 9f, 15f, 25f };
            for (int i = 0; i < ballX.Length; i++)
                p.AddEllipse(ballX[i] - 4.5f, ballY[i] - 4.5f, 9f, 9f);
            AddRoundedRect(p, 25f, 62f, 50f, 9f, 3f);
            AddRoundedRect(p, 21f, 72f, 58f, 10f, 4f);
            AddRoundedRect(p, 16f, 82f, 68f, 11f, 4f);
            return p;
        }

        private static GraphicsPath BuildKing()
        {
            GraphicsPath p = NewShape();
            AddRoundedRect(p, 45f, 5f, 10f, 24f, 2f);
            AddRoundedRect(p, 37f, 11f, 26f, 8f, 2f);
            p.StartFigure();
            p.AddBezier(27f, 68f, 27f, 54f, 36f, 42f, 50f, 30f);
            p.AddBezier(50f, 30f, 64f, 42f, 73f, 54f, 73f, 68f);
            p.AddLine(73f, 68f, 27f, 68f);
            p.CloseFigure();
            AddRoundedRect(p, 24f, 66f, 52f, 9f, 3f);
            AddRoundedRect(p, 20f, 74f, 60f, 10f, 4f);
            AddRoundedRect(p, 15f, 84f, 70f, 10f, 4f);
            return p;
        }

        private static void PaintChessPiece(Graphics g, int piece, PointF center, float cell)
        {
            bool white = piece > 0;
            int value = Math.Abs(piece);
            GraphicsPath unit;
            if (!PieceShapes.TryGetValue(value, out unit)) return;

            Color fill = white ? Color.FromArgb(252, 252, 252) : Color.FromArgb(24, 24, 24);
            Color rim = white ? Color.FromArgb(24, 24, 24) : Color.FromArgb(238, 238, 238);
            float s = cell * 0.86f / 100f;
            float dx = center.X - 50f * s;
            float dy = center.Y - 50f * s;

            using (var path = (GraphicsPath)unit.Clone())
            using (var shadow = (GraphicsPath)unit.Clone())
            {
                var map = new Matrix();
                map.Translate(dx, dy);
                map.Scale(s, s);
                path.Transform(map);
                shadow.Transform(map);
                using (var offset = new Matrix())
                {
                    offset.Translate(cell * 0.025f, cell * 0.04f);
                    shadow.Transform(offset);
                }
                map.Dispose();

                using (var shadowBrush = new SolidBrush(Color.FromArgb(85, 0, 0, 0)))
                    g.FillPath(shadowBrush, shadow);
                using (var fillBrush = new SolidBrush(fill))
                    g.FillPath(fillBrush, path);
                using (var pen = new Pen(rim, Math.Max(1.4f, cell * 0.036f)))
                {
                    pen.LineJoin = LineJoin.Round;
                    g.DrawPath(pen, path);
                }

                // Small carved details: the knight's eye and the bishop's mitre slit.
                if (value == ChessGame.Knight)
                {
                    using (var eye = new SolidBrush(rim))
                        g.FillEllipse(eye, dx + 59f * s, dy + 36f * s, 5f * s, 5f * s);
                }
                else if (value == ChessGame.Bishop)
                {
                    using (var slit = new Pen(rim, Math.Max(1.2f, cell * 0.024f)))
                    {
                        slit.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                        slit.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                        g.DrawLine(slit, dx + 59f * s, dy + 31f * s, dx + 48f * s, dy + 46f * s);
                    }
                }
            }
        }

        private static PointF ChessCenter(int engineRow, int engineCol, bool flip, float x0, float y0, float cell)
        {
            int dr = flip ? 7 - engineRow : engineRow;
            int dc = flip ? 7 - engineCol : engineCol;
            return new PointF(x0 + (dc + 0.5f) * cell, y0 + (dr + 0.5f) * cell);
        }

        private static void FillChessCell(Graphics g, Brush brush, int engineRow, int engineCol, bool flip,
                                          float x0, float y0, float cell)
        {
            if (engineRow < 0 || engineCol < 0) return;
            int dr = flip ? 7 - engineRow : engineRow;
            int dc = flip ? 7 - engineCol : engineCol;
            g.FillRectangle(brush, x0 + dc * cell, y0 + dr * cell, cell, cell);
        }

        // ---------------------------------------------------------------- caro

        private void PaintCaro(Graphics g)
        {
            var caro = (CaroGame)_game;
            float x0 = _boardRect.X, y0 = _boardRect.Y, cell = _cell;
            int n = CaroGame.Size;

            using (var boardBrush = new SolidBrush(Color.FromArgb(16, 16, 16)))
            using (var borderPen = new Pen(Theme.Border, Math.Max(1f, 1.2f * Sc())))
            {
                g.FillRectangle(boardBrush, _boardRect);
                g.DrawRectangle(borderPen, x0, y0, cell * n, cell * n);
            }

            // Winning line glow.
            if (caro.WinningLine.Count >= 2)
            {
                GameCell first = caro.WinningLine[0];
                GameCell last = caro.WinningLine[caro.WinningLine.Count - 1];
                var p1 = new PointF(x0 + (first.Col + 0.5f) * cell, y0 + (first.Row + 0.5f) * cell);
                var p2 = new PointF(x0 + (last.Col + 0.5f) * cell, y0 + (last.Row + 0.5f) * cell);
                using (var glow = new Pen(Color.FromArgb(88, 255, 255, 255), cell * 0.86f))
                {
                    glow.StartCap = LineCap.Round;
                    glow.EndCap = LineCap.Round;
                    g.DrawLine(glow, p1, p2);
                }
            }

            // Last move + hover cell tint.
            if (caro.LastToRow >= 0)
            {
                using (var brush = new SolidBrush(Color.FromArgb(64, 255, 255, 255)))
                    g.FillRectangle(brush, x0 + caro.LastToCol * cell + 1, y0 + caro.LastToRow * cell + 1, cell - 2, cell - 2);
            }
            if (_hoverRow >= 0 && _hoverRow < n && _hoverCol >= 0 && _hoverCol < n &&
                caro.CellAt(_hoverRow, _hoverCol) == 0)
            {
                using (var brush = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                    g.FillRectangle(brush, x0 + _hoverCol * cell + 1, y0 + _hoverRow * cell + 1, cell - 2, cell - 2);
            }

            // Grid lines.
            using (var gridPen = new Pen(Color.FromArgb(68, 68, 68), Math.Max(1f, cell * 0.035f)))
            {
                for (int i = 0; i <= n; i++)
                {
                    g.DrawLine(gridPen, x0 + i * cell, y0, x0 + i * cell, y0 + n * cell);
                    g.DrawLine(gridPen, x0, y0 + i * cell, x0 + n * cell, y0 + i * cell);
                }
            }

            // Star points.
            int[] stars = { 3, 7, 11 };
            using (var starBrush = new SolidBrush(Color.FromArgb(126, 126, 126)))
            {
                foreach (int sr in stars)
                {
                    foreach (int sc in stars)
                    {
                        if ((sr == 3 || sr == 11) && (sc == 3 || sc == 11) || (sr == 7 && sc == 7))
                        {
                            float cx = x0 + (sc + 0.5f) * cell, cy = y0 + (sr + 0.5f) * cell;
                            float rr = cell * 0.09f;
                            g.FillEllipse(starBrush, cx - rr, cy - rr, rr * 2f, rr * 2f);
                        }
                    }
                }
            }

            // Stones.
            float stonePen = Math.Max(2f, cell * 0.14f);
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    int player = caro.CellAt(r, c);
                    if (player == 0) continue;
                    float cx = x0 + (c + 0.5f) * cell, cy = y0 + (r + 0.5f) * cell;
                    float inset = cell * 0.24f;
                    if (player == 1)
                    {
                        using (var pen = new Pen(Color.FromArgb(246, 246, 246), stonePen))
                        {
                            pen.StartCap = LineCap.Round;
                            pen.EndCap = LineCap.Round;
                            g.DrawLine(pen, cx - cell * 0.5f + inset, cy - cell * 0.5f + inset, cx + cell * 0.5f - inset, cy + cell * 0.5f - inset);
                            g.DrawLine(pen, cx + cell * 0.5f - inset, cy - cell * 0.5f + inset, cx - cell * 0.5f + inset, cy + cell * 0.5f - inset);
                        }
                    }
                    else
                    {
                        float radius = cell * 0.5f - inset;
                        using (var pen = new Pen(Color.FromArgb(170, 170, 170), stonePen))
                            g.DrawEllipse(pen, cx - radius, cy - radius, radius * 2f, radius * 2f);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- tag

        private void PaintTag(Graphics g)
        {
            var tag = (TagGame)_game;
            float x0 = _boardRect.X, y0 = _boardRect.Y, cell = _cell;
            int n = TagGame.Size;
            float gap = Math.Max(1f, cell * 0.055f);
            float radius = cell * 0.18f;

            bool showHints = !tag.IsOver && tag.CurrentPlayer == _myPlayer;
            List<GameCell> legal = showHints ? tag.LegalDestinations(tag.CurrentPlayer) : new List<GameCell>();

            using (var floorBrush = new SolidBrush(Color.FromArgb(10, 10, 10)))
            using (var cellBrush = new SolidBrush(Color.FromArgb(34, 34, 34)))
            using (var wallBrush = new SolidBrush(Color.FromArgb(92, 92, 92)))
            using (var hintBrush = new SolidBrush(Color.FromArgb(190, 190, 190)))
            using (var cellBorder = new Pen(Color.FromArgb(54, 54, 54), Math.Max(1f, cell * 0.02f)))
            using (var wallPen = new Pen(Color.FromArgb(148, 148, 148), Math.Max(1f, cell * 0.04f)))
            using (var lastPen = new Pen(Color.FromArgb(245, 245, 245), Math.Max(2f, cell * 0.055f)))
            using (var hoverPen = new Pen(Color.FromArgb(220, 220, 220), Math.Max(2f, cell * 0.055f)))
            {
                g.FillRectangle(floorBrush, _boardRect);

                for (int r = 0; r < n; r++)
                {
                    for (int c = 0; c < n; c++)
                    {
                        var rect = new RectangleF(x0 + c * cell + gap, y0 + r * cell + gap, cell - gap * 2f, cell - gap * 2f);
                        using (GraphicsPath path = Theme.RoundRect(rect, radius))
                        {
                            if (tag.IsWall(r, c))
                            {
                                g.FillPath(wallBrush, path);
                                g.DrawLine(wallPen, rect.Left + rect.Width * 0.28f, rect.Bottom - rect.Height * 0.28f,
                                           rect.Right - rect.Width * 0.28f, rect.Top + rect.Height * 0.28f);
                            }
                            else
                            {
                                g.FillPath(cellBrush, path);
                                g.DrawPath(cellBorder, path);
                            }
                        }

                        if (r == tag.LastToRow && c == tag.LastToCol)
                            g.DrawRectangle(lastPen, x0 + c * cell + gap * 1.6f, y0 + r * cell + gap * 1.6f,
                                cell - gap * 3.2f, cell - gap * 3.2f);

                        if (_hoverRow == r && _hoverCol == c && !tag.IsWall(r, c))
                            g.DrawRectangle(hoverPen, x0 + c * cell + gap * 1.2f, y0 + r * cell + gap * 1.2f,
                                cell - gap * 2.4f, cell - gap * 2.4f);
                    }
                }

                foreach (GameCell d in legal)
                {
                    float cx = x0 + (d.Col + 0.5f) * cell, cy = y0 + (d.Row + 0.5f) * cell;
                    float rr = cell * 0.11f;
                    g.FillEllipse(hintBrush, cx - rr, cy - rr, rr * 2f, rr * 2f);
                }

                // Runner: green disc with a light ring.
                float rcx = x0 + (tag.RunnerCol + 0.5f) * cell, rcy = y0 + (tag.RunnerRow + 0.5f) * cell;
                float rrad = cell * 0.33f;
                using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                    g.FillEllipse(shadow, rcx - rrad, rcy - rrad + cell * 0.04f, rrad * 2f, rrad * 2f);
                using (var runnerBrush = new SolidBrush(Color.FromArgb(242, 242, 242)))
                using (var runnerPen = new Pen(Color.FromArgb(24, 24, 24), Math.Max(2f, cell * 0.055f)))
                using (var dotBrush = new SolidBrush(Color.FromArgb(24, 24, 24)))
                {
                    g.FillEllipse(runnerBrush, rcx - rrad, rcy - rrad, rrad * 2f, rrad * 2f);
                    g.DrawEllipse(runnerPen, rcx - rrad * 0.72f, rcy - rrad * 0.72f, rrad * 1.44f, rrad * 1.44f);
                    g.FillEllipse(dotBrush, rcx - rrad * 0.28f, rcy - rrad * 0.28f, rrad * 0.56f, rrad * 0.56f);
                }

                // Chaser: red bullseye disc.
                float icx = x0 + (tag.ItCol + 0.5f) * cell, icy = y0 + (tag.ItRow + 0.5f) * cell;
                float irad = cell * 0.35f;
                using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                    g.FillEllipse(shadow, icx - irad, icy - irad + cell * 0.04f, irad * 2f, irad * 2f);
                using (var itBrush = new SolidBrush(Color.FromArgb(40, 40, 40)))
                using (var itPen = new Pen(Color.FromArgb(245, 245, 245), Math.Max(2f, cell * 0.055f)))
                using (var coreBrush = new SolidBrush(Color.FromArgb(245, 245, 245)))
                {
                    g.FillEllipse(itBrush, icx - irad, icy - irad, irad * 2f, irad * 2f);
                    g.DrawEllipse(itPen, icx - irad * 0.70f, icy - irad * 0.70f, irad * 1.40f, irad * 1.40f);
                    g.FillEllipse(coreBrush, icx - irad * 0.25f, icy - irad * 0.25f, irad * 0.50f, irad * 0.50f);
                }
            }
        }
    }
}

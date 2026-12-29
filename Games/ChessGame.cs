using System;
using System.Collections.Generic;

namespace BluetoothChat
{
    public struct ChessMove
    {
        public int FromRow;
        public int FromCol;
        public int ToRow;
        public int ToCol;
        /// <summary>'\0' for a normal move, otherwise q/r/b/n.</summary>
        public char Promotion;

        public string Text
        {
            get
            {
                string text = string.Empty + (char)('a' + FromCol) + (char)('1' + (7 - FromRow))
                              + (char)('a' + ToCol) + (char)('1' + (7 - ToRow));
                return Promotion == '\0' ? text : text + Promotion;
            }
        }

        public static bool TryParse(string text, out ChessMove move)
        {
            move = new ChessMove();
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim().ToLowerInvariant();
            if (text.Length != 4 && text.Length != 5) return false;

            int fromCol = text[0] - 'a', toCol = text[2] - 'a';
            int fromRank = text[1] - '1', toRank = text[3] - '1';
            if (fromCol < 0 || fromCol > 7 || toCol < 0 || toCol > 7) return false;
            if (fromRank < 0 || fromRank > 7 || toRank < 0 || toRank > 7) return false;
            char promo = '\0';
            if (text.Length == 5)
            {
                char p = text[4];
                if (p != 'q' && p != 'r' && p != 'b' && p != 'n') return false;
                promo = p;
            }
            move.FromRow = 7 - fromRank;
            move.FromCol = fromCol;
            move.ToRow = 7 - toRank;
            move.ToCol = toCol;
            move.Promotion = promo;
            return true;
        }
    }

    /// <summary>
    /// Complete two-player chess rules: legal move generation, castling, en passant,
    /// automatic queen promotion, check, checkmate, stalemate and basic draws.
    /// Player 1 (host) is White and moves first; player 2 (guest) is Black.
    /// </summary>
    public sealed class ChessGame : BoardGame
    {
        public const int White = 1;
        public const int Black = 2;

        public const int Pawn = 1;
        public const int Knight = 2;
        public const int Bishop = 3;
        public const int Rook = 4;
        public const int Queen = 5;
        public const int King = 6;

        private int[,] _board = new int[8, 8];
        private bool _wK, _wQ, _bK, _bQ;
        private int _epRow = -1, _epCol = -1;
        private int _currentPlayer = White;

        private struct Undo
        {
            public int[,] Board;
            public bool WK, WQ, BK, BQ;
            public int EpRow, EpCol;
            public int CurrentPlayer;
        }

        public ChessGame()
        {
            Setup();
        }

        private ChessGame(ChessGame other)
        {
            _board = (int[,])other._board.Clone();
            _wK = other._wK; _wQ = other._wQ; _bK = other._bK; _bQ = other._bQ;
            _epRow = other._epRow; _epCol = other._epCol;
            _currentPlayer = other._currentPlayer;
            IsOver = other.IsOver;
            Winner = other.Winner;
            EndReason = other.EndReason;
            LastFromRow = other.LastFromRow; LastFromCol = other.LastFromCol;
            LastToRow = other.LastToRow; LastToCol = other.LastToCol;
        }

        public override GameKind Kind { get { return GameKind.Chess; } }
        public override int CurrentPlayer { get { return _currentPlayer; } }
        public override BoardGame Clone() { return new ChessGame(this); }

        private void Setup()
        {
            _board = new int[8, 8];
            int[] back = { Rook, Knight, Bishop, Queen, King, Bishop, Knight, Rook };
            for (int c = 0; c < 8; c++)
            {
                _board[0, c] = -back[c];
                _board[1, c] = -Pawn;
                _board[6, c] = Pawn;
                _board[7, c] = back[c];
            }
            _wK = _wQ = _bK = _bQ = true;
            _epRow = _epCol = -1;
            _currentPlayer = White;
            IsOver = false;
            Winner = 0;
            EndReason = string.Empty;
            LastFromRow = LastFromCol = LastToRow = LastToCol = -1;
        }

        public int PieceAt(int row, int col)
        {
            if (row < 0 || row > 7 || col < 0 || col > 7) return 0;
            return _board[row, col];
        }

        public static int SideOf(int piece)
        {
            if (piece > 0) return White;
            if (piece < 0) return Black;
            return 0;
        }

        public static string PieceLetter(int piece)
        {
            switch (Math.Abs(piece))
            {
                case King: return "K";
                case Queen: return "Q";
                case Rook: return "R";
                case Bishop: return "B";
                case Knight: return "N";
                case Pawn: return "P";
            }
            return string.Empty;
        }

        public static int PieceValue(int piece)
        {
            switch (Math.Abs(piece))
            {
                case Pawn: return 100;
                case Knight: return 300;
                case Bishop: return 320;
                case Rook: return 500;
                case Queen: return 900;
            }
            return 0;
        }

        private static bool OnBoard(int row, int col)
        {
            return row >= 0 && row < 8 && col >= 0 && col < 8;
        }

        // ---------------------------------------------------------------- check detection

        private bool IsSquareAttacked(int row, int col, int bySide)
        {
            // Pawns
            int pawnRow = bySide == White ? row + 1 : row - 1;
            int pawnPiece = bySide == White ? Pawn : -Pawn;
            if (OnBoard(pawnRow, col - 1) && _board[pawnRow, col - 1] == pawnPiece) return true;
            if (OnBoard(pawnRow, col + 1) && _board[pawnRow, col + 1] == pawnPiece) return true;

            // Knights
            int knight = bySide == White ? Knight : -Knight;
            int[] knr = { -2, -2, -1, -1, 1, 1, 2, 2 };
            int[] knc = { -1, 1, -2, 2, -2, 2, -1, 1 };
            for (int i = 0; i < 8; i++)
            {
                int r = row + knr[i], c = col + knc[i];
                if (OnBoard(r, c) && _board[r, c] == knight) return true;
            }

            // King
            int king = bySide == White ? King : -King;
            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    int r = row + dr, c = col + dc;
                    if (OnBoard(r, c) && _board[r, c] == king) return true;
                }
            }

            // Sliding pieces
            int rook = bySide == White ? Rook : -Rook;
            int queen = bySide == White ? Queen : -Queen;
            int bishop = bySide == White ? Bishop : -Bishop;

            int[] drs = { -1, 1, 0, 0, -1, -1, 1, 1 };
            int[] dcs = { 0, 0, -1, 1, -1, 1, -1, 1 };
            for (int d = 0; d < 8; d++)
            {
                int r = row + drs[d], c = col + dcs[d];
                while (OnBoard(r, c))
                {
                    int p = _board[r, c];
                    if (p != 0)
                    {
                        if (d < 4 && (p == rook || p == queen)) return true;
                        if (d >= 4 && (p == bishop || p == queen)) return true;
                        break;
                    }
                    r += drs[d];
                    c += dcs[d];
                }
            }
            return false;
        }

        private int KingRow(int side)
        {
            int king = side == White ? King : -King;
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 8; c++)
                    if (_board[r, c] == king) return r;
            return -1;
        }

        private int KingCol(int side)
        {
            int king = side == White ? King : -King;
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 8; c++)
                    if (_board[r, c] == king) return c;
            return -1;
        }

        public bool InCheck(int side)
        {
            int kr = KingRow(side), kc = KingCol(side);
            if (kr < 0 || kc < 0) return false;
            return IsSquareAttacked(kr, kc, side == White ? Black : White);
        }

        // ---------------------------------------------------------------- move generation

        private static ChessMove MakeMove(int fr, int fc, int tr, int tc, char promo = '\0')
        {
            return new ChessMove { FromRow = fr, FromCol = fc, ToRow = tr, ToCol = tc, Promotion = promo };
        }

        private static void AddPromotions(List<ChessMove> list, int fr, int fc, int tr, int tc)
        {
            list.Add(MakeMove(fr, fc, tr, tc, 'q'));
            list.Add(MakeMove(fr, fc, tr, tc, 'r'));
            list.Add(MakeMove(fr, fc, tr, tc, 'b'));
            list.Add(MakeMove(fr, fc, tr, tc, 'n'));
        }

        private void AddPawnMove(List<ChessMove> list, int r, int c, int dir, int promoRow)
        {
            int forward = r + dir;
            if (!OnBoard(forward, c)) return;
            if (_board[forward, c] == 0)
            {
                if (forward == promoRow) AddPromotions(list, r, c, forward, c);
                else
                {
                    list.Add(MakeMove(r, c, forward, c));
                    int startRow = dir == -1 ? 6 : 1;
                    if (r == startRow && _board[r + 2 * dir, c] == 0)
                        list.Add(MakeMove(r, c, r + 2 * dir, c));
                }
            }
            for (int dc = -1; dc <= 1; dc += 2)
            {
                int nc = c + dc;
                if (!OnBoard(forward, nc)) continue;
                int target = _board[forward, nc];
                if (target != 0 && SideOf(target) != SideOf(_board[r, c]))
                {
                    if (forward == promoRow) AddPromotions(list, r, c, forward, nc);
                    else list.Add(MakeMove(r, c, forward, nc));
                }
                else if (target == 0 && forward == _epRow && nc == _epCol)
                {
                    list.Add(MakeMove(r, c, forward, nc));
                }
            }
        }

        private void AddStepMoves(List<ChessMove> list, int r, int c, int side, int[] drs, int[] dcs)
        {
            for (int i = 0; i < drs.Length; i++)
            {
                int nr = r + drs[i], nc = c + dcs[i];
                if (!OnBoard(nr, nc)) continue;
                int target = _board[nr, nc];
                if (target == 0 || SideOf(target) != side) list.Add(MakeMove(r, c, nr, nc));
            }
        }

        private void AddSlideMoves(List<ChessMove> list, int r, int c, int side, int[] drs, int[] dcs)
        {
            for (int i = 0; i < drs.Length; i++)
            {
                int nr = r + drs[i], nc = c + dcs[i];
                while (OnBoard(nr, nc))
                {
                    int target = _board[nr, nc];
                    if (target == 0)
                    {
                        list.Add(MakeMove(r, c, nr, nc));
                    }
                    else
                    {
                        if (SideOf(target) != side) list.Add(MakeMove(r, c, nr, nc));
                        break;
                    }
                    nr += drs[i];
                    nc += dcs[i];
                }
            }
        }

        private List<ChessMove> PseudoMoves(int side)
        {
            var list = new List<ChessMove>();
            int[] rookDr = { -1, 1, 0, 0 }, rookDc = { 0, 0, -1, 1 };
            int[] bishopDr = { -1, -1, 1, 1 }, bishopDc = { -1, 1, -1, 1 };
            int[] allDr = { -1, -1, -1, 0, 0, 1, 1, 1 }, allDc = { -1, 0, 1, -1, 1, -1, 0, 1 };
            int[] knightDr = { -2, -2, -1, -1, 1, 1, 2, 2 }, knightDc = { -1, 1, -2, 2, -2, 2, -1, 1 };
            int pawnDir = side == White ? -1 : 1;
            int promoRow = side == White ? 0 : 7;

            for (int r = 0; r < 8; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    int piece = _board[r, c];
                    if (piece == 0 || SideOf(piece) != side) continue;
                    switch (Math.Abs(piece))
                    {
                        case Pawn:
                            AddPawnMove(list, r, c, pawnDir, promoRow);
                            break;
                        case Knight:
                            AddStepMoves(list, r, c, side, knightDr, knightDc);
                            break;
                        case Bishop:
                            AddSlideMoves(list, r, c, side, bishopDr, bishopDc);
                            break;
                        case Rook:
                            AddSlideMoves(list, r, c, side, rookDr, rookDc);
                            break;
                        case Queen:
                            AddSlideMoves(list, r, c, side, allDr, allDc);
                            break;
                        case King:
                            AddStepMoves(list, r, c, side, allDr, allDc);
                            break;
                    }
                }
            }

            int opponent = side == White ? Black : White;
            if (side == White)
            {
                if (_wK && _board[7, 4] == King && _board[7, 7] == Rook &&
                    _board[7, 5] == 0 && _board[7, 6] == 0 &&
                    !IsSquareAttacked(7, 4, opponent) && !IsSquareAttacked(7, 5, opponent) && !IsSquareAttacked(7, 6, opponent))
                    list.Add(MakeMove(7, 4, 7, 6));
                if (_wQ && _board[7, 4] == King && _board[7, 0] == Rook &&
                    _board[7, 1] == 0 && _board[7, 2] == 0 && _board[7, 3] == 0 &&
                    !IsSquareAttacked(7, 4, opponent) && !IsSquareAttacked(7, 3, opponent) && !IsSquareAttacked(7, 2, opponent))
                    list.Add(MakeMove(7, 4, 7, 2));
            }
            else
            {
                if (_bK && _board[0, 4] == -King && _board[0, 7] == -Rook &&
                    _board[0, 5] == 0 && _board[0, 6] == 0 &&
                    !IsSquareAttacked(0, 4, opponent) && !IsSquareAttacked(0, 5, opponent) && !IsSquareAttacked(0, 6, opponent))
                    list.Add(MakeMove(0, 4, 0, 6));
                if (_bQ && _board[0, 4] == -King && _board[0, 0] == -Rook &&
                    _board[0, 1] == 0 && _board[0, 2] == 0 && _board[0, 3] == 0 &&
                    !IsSquareAttacked(0, 4, opponent) && !IsSquareAttacked(0, 3, opponent) && !IsSquareAttacked(0, 2, opponent))
                    list.Add(MakeMove(0, 4, 0, 2));
            }
            return list;
        }

        private static int PromotionPiece(char promo)
        {
            switch (char.ToLowerInvariant(promo))
            {
                case 'r': return Rook;
                case 'b': return Bishop;
                case 'n': return Knight;
                default: return Queen;
            }
        }

        private Undo ApplyInternal(ChessMove m)
        {
            var undo = new Undo
            {
                Board = (int[,])_board.Clone(),
                WK = _wK, WQ = _wQ, BK = _bK, BQ = _bQ,
                EpRow = _epRow, EpCol = _epCol,
                CurrentPlayer = _currentPlayer
            };

            int piece = _board[m.FromRow, m.FromCol];
            int side = SideOf(piece);
            bool isPawn = Math.Abs(piece) == Pawn;
            bool isKing = Math.Abs(piece) == King;
            int target = _board[m.ToRow, m.ToCol];

            bool epCapture = isPawn && m.FromCol != m.ToCol && target == 0 &&
                             m.ToRow == _epRow && m.ToCol == _epCol;
            if (epCapture) _board[m.FromRow, m.ToCol] = 0;

            _board[m.FromRow, m.FromCol] = 0;
            int placed = piece;
            if (isPawn && (m.ToRow == 0 || m.ToRow == 7))
            {
                int promo = PromotionPiece(m.Promotion == '\0' ? 'q' : m.Promotion);
                placed = side == White ? promo : -promo;
            }
            _board[m.ToRow, m.ToCol] = placed;

            // Castling moves the rook too.
            if (isKing && Math.Abs(m.ToCol - m.FromCol) == 2)
            {
                int row = m.FromRow;
                if (m.ToCol == 6)
                {
                    _board[row, 5] = _board[row, 7];
                    _board[row, 7] = 0;
                }
                else if (m.ToCol == 2)
                {
                    _board[row, 3] = _board[row, 0];
                    _board[row, 0] = 0;
                }
            }

            // Castling rights change when a king/rook moves or a rook is captured on its home square.
            if (isKing)
            {
                if (side == White) { _wK = _wQ = false; }
                else { _bK = _bQ = false; }
            }
            if ((m.FromRow == 7 && m.FromCol == 0) || (m.ToRow == 7 && m.ToCol == 0)) _wQ = false;
            if ((m.FromRow == 7 && m.FromCol == 7) || (m.ToRow == 7 && m.ToCol == 7)) _wK = false;
            if ((m.FromRow == 0 && m.FromCol == 0) || (m.ToRow == 0 && m.ToCol == 0)) _bQ = false;
            if ((m.FromRow == 0 && m.FromCol == 7) || (m.ToRow == 0 && m.ToCol == 7)) _bK = false;

            if (isPawn && Math.Abs(m.ToRow - m.FromRow) == 2)
            {
                _epRow = (m.FromRow + m.ToRow) / 2;
                _epCol = m.FromCol;
            }
            else
            {
                _epRow = _epCol = -1;
            }

            _currentPlayer = 3 - side;
            return undo;
        }

        private void UndoMove(Undo undo)
        {
            _board = undo.Board;
            _wK = undo.WK; _wQ = undo.WQ; _bK = undo.BK; _bQ = undo.BQ;
            _epRow = undo.EpRow; _epCol = undo.EpCol;
            _currentPlayer = undo.CurrentPlayer;
        }

        private bool LeavesKingSafe(ChessMove move, int side)
        {
            Undo undo = ApplyInternal(move);
            bool safe = !InCheck(side);
            UndoMove(undo);
            return safe;
        }

        public List<ChessMove> LegalMoves(int side)
        {
            var result = new List<ChessMove>();
            foreach (ChessMove move in PseudoMoves(side))
            {
                if (LeavesKingSafe(move, side)) result.Add(move);
            }
            return result;
        }

        public List<ChessMove> LegalMovesForCurrent()
        {
            return LegalMoves(_currentPlayer);
        }

        /// <summary>Legal moves originating from one square (for highlighting and clicks).</summary>
        public List<ChessMove> LegalMovesFrom(int row, int col)
        {
            var result = new List<ChessMove>();
            if (IsOver) return result;
            foreach (ChessMove move in LegalMoves(_currentPlayer))
            {
                if (move.FromRow == row && move.FromCol == col) result.Add(move);
            }
            return result;
        }

        public List<GameCell> LegalTargetsFrom(int row, int col)
        {
            var targets = new List<GameCell>();
            foreach (ChessMove move in LegalMovesFrom(row, col))
            {
                bool exists = false;
                foreach (GameCell cell in targets)
                {
                    if (cell.Row == move.ToRow && cell.Col == move.ToCol) { exists = true; break; }
                }
                if (!exists) targets.Add(new GameCell(move.ToRow, move.ToCol));
            }
            return targets;
        }

        /// <summary>Returns the legal move for the click, auto-promoting to a queen when needed.</summary>
        public ChessMove? FindLegalMove(int fromRow, int fromCol, int toRow, int toCol)
        {
            if (IsOver) return null;
            foreach (ChessMove move in LegalMoves(_currentPlayer))
            {
                if (move.FromRow != fromRow || move.FromCol != fromCol) continue;
                if (move.ToRow != toRow || move.ToCol != toCol) continue;
                if (move.Promotion == '\0' || move.Promotion == 'q') return move;
            }
            return null;
        }

        /// <summary>
        /// Pseudo-legal moves for one of <paramref name="side"/>'s pieces while planning a premove
        /// during the opponent's turn. Turn order and check safety are deliberately ignored here:
        /// the queued move is validated against the real position once the opponent has moved.
        /// </summary>
        public List<ChessMove> PreMoveMovesFrom(int row, int col, int side)
        {
            var result = new List<ChessMove>();
            if (IsOver) return result;
            int piece = _board[row, col];
            if (piece == 0 || SideOf(piece) != side) return result;

            foreach (ChessMove move in PseudoMoves(side))
            {
                if (move.FromRow != row || move.FromCol != col) continue;
                int target = _board[move.ToRow, move.ToCol];
                if (target != 0 && Math.Abs(target) == King) continue; // never queue capturing a king
                result.Add(move);
            }
            return result;
        }

        /// <summary>Distinct destination squares for a premove piece (for board hints).</summary>
        public List<GameCell> PreMoveTargetsFrom(int row, int col, int side)
        {
            var targets = new List<GameCell>();
            foreach (ChessMove move in PreMoveMovesFrom(row, col, side))
            {
                bool exists = false;
                foreach (GameCell cell in targets)
                {
                    if (cell.Row == move.ToRow && cell.Col == move.ToCol) { exists = true; break; }
                }
                if (!exists) targets.Add(new GameCell(move.ToRow, move.ToCol));
            }
            return targets;
        }

        /// <summary>Returns the premove for the click, auto-promoting to a queen when needed.</summary>
        public ChessMove? FindPreMove(int fromRow, int fromCol, int toRow, int toCol, int side)
        {
            foreach (ChessMove move in PreMoveMovesFrom(fromRow, fromCol, side))
            {
                if (move.ToRow != toRow || move.ToCol != toCol) continue;
                if (move.Promotion == '\0' || move.Promotion == 'q') return move;
            }
            return null;
        }

        private bool IsInsufficientMaterial()
        {
            int minors = 0;
            for (int r = 0; r < 8; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    int p = Math.Abs(_board[r, c]);
                    if (p == Pawn || p == Rook || p == Queen) return false;
                    if (p == Knight || p == Bishop) minors++;
                }
            }
            return minors <= 1;
        }

        private void UpdateGameState()
        {
            int side = _currentPlayer;
            bool hasMoves = LegalMoves(side).Count > 0;
            if (!hasMoves)
            {
                IsOver = true;
                if (InCheck(side))
                {
                    Winner = 3 - side;
                    EndReason = "checkmate";
                }
                else
                {
                    Winner = 0;
                    EndReason = "stalemate";
                }
            }
            else if (IsInsufficientMaterial())
            {
                IsOver = true;
                Winner = 0;
                EndReason = "insufficient";
            }
        }

        public override bool TryApplyMove(string move)
        {
            if (IsOver) return false;
            ChessMove parsed;
            if (!ChessMove.TryParse(move, out parsed)) return false;
            if (SideOf(_board[parsed.FromRow, parsed.FromCol]) != _currentPlayer) return false;

            ChessMove? chosen = null;
            foreach (ChessMove legal in LegalMoves(_currentPlayer))
            {
                if (legal.FromRow != parsed.FromRow || legal.FromCol != parsed.FromCol) continue;
                if (legal.ToRow != parsed.ToRow || legal.ToCol != parsed.ToCol) continue;
                if (legal.Promotion == '\0')
                {
                    if (parsed.Promotion == '\0')
                    {
                        chosen = legal;
                        break;
                    }
                }
                else if (parsed.Promotion == '\0')
                {
                    if (legal.Promotion == 'q') { chosen = legal; break; }
                }
                else if (legal.Promotion == parsed.Promotion)
                {
                    chosen = legal;
                    break;
                }
            }
            if (chosen == null) return false;

            ChessMove moveToApply = chosen.Value;
            ApplyInternal(moveToApply);
            LastFromRow = moveToApply.FromRow;
            LastFromCol = moveToApply.FromCol;
            LastToRow = moveToApply.ToRow;
            LastToCol = moveToApply.ToCol;
            UpdateGameState();
            return true;
        }

        /// <summary>
        /// Applies a move that was already produced by <see cref="LegalMovesForCurrent"/>.
        /// Used by the chess search so each node does not regenerate all legal moves twice.
        /// </summary>
        internal bool ApplyKnownLegal(ChessMove moveToApply)
        {
            if (IsOver) return false;
            ApplyInternal(moveToApply);
            LastFromRow = moveToApply.FromRow;
            LastFromCol = moveToApply.FromCol;
            LastToRow = moveToApply.ToRow;
            LastToCol = moveToApply.ToCol;
            UpdateGameState();
            return true;
        }
    }
}

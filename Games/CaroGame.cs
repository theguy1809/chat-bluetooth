using System;
using System.Collections.Generic;

namespace BluetoothChat
{
    /// <summary>
    /// Caro / Gomoku on a 15x15 board. Player 1 (host) places X and moves first;
    /// player 2 (guest) places O. Five or more in a row wins.
    /// </summary>
    public sealed class CaroGame : BoardGame
    {
        public const int Size = 15;
        public const int WinLength = 5;

        private int[,] _cells = new int[Size, Size];
        private int _currentPlayer = PlayerHost;
        private List<GameCell> _winningLine = new List<GameCell>();

        public CaroGame()
        {
            Reset();
        }

        private CaroGame(CaroGame other)
        {
            _cells = (int[,])other._cells.Clone();
            _currentPlayer = other._currentPlayer;
            _winningLine = new List<GameCell>(other._winningLine);
            IsOver = other.IsOver;
            Winner = other.Winner;
            EndReason = other.EndReason;
            LastFromRow = other.LastFromRow; LastFromCol = other.LastFromCol;
            LastToRow = other.LastToRow; LastToCol = other.LastToCol;
        }

        private void Reset()
        {
            _cells = new int[Size, Size];
            _currentPlayer = PlayerHost;
            _winningLine = new List<GameCell>();
            IsOver = false;
            Winner = 0;
            EndReason = string.Empty;
            LastFromRow = LastFromCol = LastToRow = LastToCol = -1;
        }

        public override GameKind Kind { get { return GameKind.Caro; } }
        public override int CurrentPlayer { get { return _currentPlayer; } }
        public override BoardGame Clone() { return new CaroGame(this); }

        public IReadOnlyList<GameCell> WinningLine { get { return _winningLine; } }

        public int CellAt(int row, int col)
        {
            if (row < 0 || row >= Size || col < 0 || col >= Size) return -1;
            return _cells[row, col];
        }

        public bool IsEmptyBoard()
        {
            for (int r = 0; r < Size; r++)
                for (int c = 0; c < Size; c++)
                    if (_cells[r, c] != 0) return false;
            return true;
        }

        public static string CellText(int row, int col)
        {
            return row + "," + col;
        }

        public static bool TryParseCell(string text, out int row, out int col)
        {
            row = col = -1;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Trim().Split(',');
            if (parts.Length != 2) return false;
            if (!int.TryParse(parts[0], out row) || !int.TryParse(parts[1], out col)) return false;
            return row >= 0 && row < Size && col >= 0 && col < Size;
        }

        private static readonly int[] Dr = { 0, 1, 1, 1 };
        private static readonly int[] Dc = { 1, 0, 1, -1 };

        private int CountDirection(int row, int col, int dr, int dc, int player)
        {
            int count = 0;
            int r = row + dr, c = col + dc;
            while (r >= 0 && r < Size && c >= 0 && c < Size && _cells[r, c] == player)
            {
                count++;
                r += dr;
                c += dc;
            }
            return count;
        }

        private List<GameCell> FindWinLine(int row, int col, int player)
        {
            var best = new List<GameCell>();
            for (int d = 0; d < 4; d++)
            {
                var line = new List<GameCell>();
                int r = row - Dr[d], c = col - Dc[d];
                while (r >= 0 && r < Size && c >= 0 && c < Size && _cells[r, c] == player)
                {
                    line.Insert(0, new GameCell(r, c));
                    r -= Dr[d];
                    c -= Dc[d];
                }
                line.Add(new GameCell(row, col));
                r = row + Dr[d]; c = col + Dc[d];
                while (r >= 0 && r < Size && c >= 0 && c < Size && _cells[r, c] == player)
                {
                    line.Add(new GameCell(r, c));
                    r += Dr[d];
                    c += Dc[d];
                }
                if (line.Count >= WinLength && line.Count > best.Count) best = line;
            }
            if (best.Count < WinLength) best.Clear();
            return best;
        }

        /// <summary>True when placing a stone for <paramref name="player"/> at an empty cell would win immediately.</summary>
        public bool WouldWinAt(int row, int col, int player)
        {
            if (row < 0 || row >= Size || col < 0 || col >= Size) return false;
            if (_cells[row, col] != 0) return false;
            for (int d = 0; d < 4; d++)
            {
                int count = 1 + CountDirection(row, col, Dr[d], Dc[d], player)
                              + CountDirection(row, col, -Dr[d], -Dc[d], player);
                if (count >= WinLength) return true;
            }
            return false;
        }

        public override bool TryApplyMove(string move)
        {
            if (IsOver) return false;
            int row, col;
            if (!TryParseCell(move, out row, out col)) return false;
            if (_cells[row, col] != 0) return false;

            int player = _currentPlayer;
            _cells[row, col] = player;
            LastFromRow = LastFromCol = -1;
            LastToRow = row;
            LastToCol = col;

            List<GameCell> line = FindWinLine(row, col, player);
            if (line.Count >= WinLength)
            {
                _winningLine = line;
                IsOver = true;
                Winner = player;
                EndReason = "five";
                return true;
            }

            bool full = true;
            for (int r = 0; r < Size && full; r++)
                for (int c = 0; c < Size; c++)
                    if (_cells[r, c] == 0) { full = false; break; }

            if (full)
            {
                IsOver = true;
                Winner = 0;
                EndReason = "full";
                return true;
            }

            _currentPlayer = 3 - player;
            return true;
        }
    }
}

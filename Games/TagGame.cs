using System;
using System.Collections.Generic;

namespace BluetoothChat
{
    /// <summary>
    /// Turn-based chase game on a 9x9 grid. Player 1 (host) is the red chaser ("It")
    /// and moves first; player 2 (guest) is the green runner. The chaser wins by landing
    /// on the runner; the runner wins by surviving <see cref="MaxRunnerMoves"/> moves.
    /// </summary>
    public sealed class TagGame : BoardGame
    {
        public const int Size = 9;
        public const int MaxRunnerMoves = 15;

        private static readonly GameCell[] WallList =
        {
            new GameCell(2, 2), new GameCell(2, 6), new GameCell(6, 2), new GameCell(6, 6)
        };

        private readonly bool[,] _walls = new bool[Size, Size];
        private int _itRow, _itCol;
        private int _runnerRow, _runnerCol;
        private int _runnerMoves;
        private int _currentPlayer = PlayerHost;

        public TagGame()
        {
            Reset();
        }

        private TagGame(TagGame other)
        {
            Array.Copy(other._walls, _walls, other._walls.Length);
            _itRow = other._itRow; _itCol = other._itCol;
            _runnerRow = other._runnerRow; _runnerCol = other._runnerCol;
            _runnerMoves = other._runnerMoves;
            _currentPlayer = other._currentPlayer;
            IsOver = other.IsOver;
            Winner = other.Winner;
            EndReason = other.EndReason;
            LastFromRow = other.LastFromRow; LastFromCol = other.LastFromCol;
            LastToRow = other.LastToRow; LastToCol = other.LastToCol;
        }

        private void Reset()
        {
            for (int r = 0; r < Size; r++)
                for (int c = 0; c < Size; c++)
                    _walls[r, c] = false;
            foreach (GameCell wall in WallList) _walls[wall.Row, wall.Col] = true;

            _itRow = 4; _itCol = 0;
            _runnerRow = 4; _runnerCol = 8;
            _runnerMoves = 0;
            _currentPlayer = PlayerHost;
            IsOver = false;
            Winner = 0;
            EndReason = string.Empty;
            LastFromRow = LastFromCol = LastToRow = LastToCol = -1;
        }

        public override GameKind Kind { get { return GameKind.Tag; } }
        public override int CurrentPlayer { get { return _currentPlayer; } }
        public override BoardGame Clone() { return new TagGame(this); }

        public int ItRow { get { return _itRow; } }
        public int ItCol { get { return _itCol; } }
        public int RunnerRow { get { return _runnerRow; } }
        public int RunnerCol { get { return _runnerCol; } }
        public int RunnerMoves { get { return _runnerMoves; } }
        public int RunnerMovesLeft { get { return Math.Max(0, MaxRunnerMoves - _runnerMoves); } }

        public bool IsWall(int row, int col)
        {
            if (row < 0 || row >= Size || col < 0 || col >= Size) return true;
            return _walls[row, col];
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

        private static readonly int[] Dr = { -1, 1, 0, 0 };
        private static readonly int[] Dc = { 0, 0, -1, 1 };

        public List<GameCell> LegalDestinations(int player)
        {
            var list = new List<GameCell>();
            if (IsOver || player != _currentPlayer) return list;

            int row = player == PlayerHost ? _itRow : _runnerRow;
            int col = player == PlayerHost ? _itCol : _runnerCol;
            for (int d = 0; d < 4; d++)
            {
                int r = row + Dr[d], c = col + Dc[d];
                if (r < 0 || r >= Size || c < 0 || c >= Size) continue;
                if (_walls[r, c]) continue;
                if (player == PlayerGuest && r == _itRow && c == _itCol) continue;
                list.Add(new GameCell(r, c));
            }
            return list;
        }

        public bool IsLegalDestination(int player, int row, int col)
        {
            foreach (GameCell cell in LegalDestinations(player))
                if (cell.Row == row && cell.Col == col) return true;
            return false;
        }

        public override bool TryApplyMove(string move)
        {
            if (IsOver) return false;
            int row, col;
            if (!TryParseCell(move, out row, out col)) return false;
            if (!IsLegalDestination(_currentPlayer, row, col)) return false;

            int fromRow = _currentPlayer == PlayerHost ? _itRow : _runnerRow;
            int fromCol = _currentPlayer == PlayerHost ? _itCol : _runnerCol;
            LastFromRow = fromRow;
            LastFromCol = fromCol;
            LastToRow = row;
            LastToCol = col;

            if (_currentPlayer == PlayerHost)
            {
                _itRow = row;
                _itCol = col;
                if (row == _runnerRow && col == _runnerCol)
                {
                    IsOver = true;
                    Winner = PlayerHost;
                    EndReason = "caught";
                    return true;
                }
                _currentPlayer = PlayerGuest;
                if (LegalDestinations(PlayerGuest).Count == 0)
                {
                    // The runner is boxed in with nowhere to go.
                    IsOver = true;
                    Winner = PlayerHost;
                    EndReason = "caught";
                }
                return true;
            }

            _runnerRow = row;
            _runnerCol = col;
            _runnerMoves++;
            if (_runnerMoves >= MaxRunnerMoves)
            {
                IsOver = true;
                Winner = PlayerGuest;
                EndReason = "escaped";
                return true;
            }
            _currentPlayer = PlayerHost;
            return true;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace BluetoothChat
{
    /// <summary>Simple computer opponent used by the built-in Demo Peer.</summary>
    public static class GameBot
    {
        private static readonly Random Rng = new Random();

        public const int MinChessDifficulty = 0;
        public const int MaxChessDifficulty = 4;
        public const int DefaultChessDifficulty = 2;

        private static int _chessDifficulty = DefaultChessDifficulty;

        /// <summary>
        /// Demo Peer chess strength: 0 = Very easy, 1 = Easy, 2 = Normal, 3 = Hard, 4 = Boss.
        /// Written by the game-room slider and read by the background Demo Peer thread.
        /// </summary>
        public static int ChessDifficulty
        {
            get { return Volatile.Read(ref _chessDifficulty); }
            set { Volatile.Write(ref _chessDifficulty, ClampChessDifficulty(value)); }
        }

        public static int ClampChessDifficulty(int value)
        {
            return Math.Max(MinChessDifficulty, Math.Min(MaxChessDifficulty, value));
        }

        public static string ChooseMove(BoardGame game, int player)
        {
            if (game == null || game.IsOver || game.CurrentPlayer != player) return null;
            switch (game.Kind)
            {
                case GameKind.Caro: return ChooseCaro((CaroGame)game, player);
                case GameKind.Chess: return ChooseChess((ChessGame)game, player);
                default: return ChooseTag((TagGame)game, player);
            }
        }

        // ---------------------------------------------------------------- Caro

        private static string ChooseCaro(CaroGame game, int player)
        {
            int size = CaroGame.Size;
            if (game.IsEmptyBoard()) return CaroGame.CellText(size / 2, size / 2);

            var candidates = new List<GameCell>();
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (game.CellAt(r, c) != 0) continue;
                    bool near = false;
                    for (int dr = -2; dr <= 2 && !near; dr++)
                    {
                        for (int dc = -2; dc <= 2; dc++)
                        {
                            int rr = r + dr, cc = c + dc;
                            if (rr < 0 || rr >= size || cc < 0 || cc >= size) continue;
                            if (game.CellAt(rr, cc) != 0) { near = true; break; }
                        }
                    }
                    if (near) candidates.Add(new GameCell(r, c));
                }
            }
            if (candidates.Count == 0)
            {
                for (int r = 0; r < size; r++)
                    for (int c = 0; c < size; c++)
                        if (game.CellAt(r, c) == 0) candidates.Add(new GameCell(r, c));
            }
            if (candidates.Count == 0) return null;

            int opponent = 3 - player;

            // 1. Win immediately when possible.
            foreach (GameCell cell in candidates)
                if (game.WouldWinAt(cell.Row, cell.Col, player)) return CaroGame.CellText(cell.Row, cell.Col);

            // 2. Block the opponent's immediate win.
            foreach (GameCell cell in candidates)
                if (game.WouldWinAt(cell.Row, cell.Col, opponent)) return CaroGame.CellText(cell.Row, cell.Col);

            // 3. Otherwise build our own lines and block theirs, preferring the centre.
            GameCell best = candidates[0];
            double bestScore = double.NegativeInfinity;
            foreach (GameCell cell in candidates)
            {
                double score = EvaluateCaro(game, cell.Row, cell.Col, player) * 1.15
                               + EvaluateCaro(game, cell.Row, cell.Col, opponent);
                double center = size / 2.0;
                score -= (Math.Abs(cell.Row - center) + Math.Abs(cell.Col - center)) * 0.6;
                score += Rng.NextDouble() * 0.5;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cell;
                }
            }
            return CaroGame.CellText(best.Row, best.Col);
        }

        private static readonly int[] Cdr = { 0, 1, 1, 1 };
        private static readonly int[] Cdc = { 1, 0, 1, -1 };

        private static int OpenSide(CaroGame game, int row, int col, int dr, int dc, int player)
        {
            int r = row + dr, c = col + dc;
            if (r < 0 || r >= CaroGame.Size || c < 0 || c >= CaroGame.Size) return 0;
            if (game.CellAt(r, c) != 0) return 0;
            // A slightly open side is worth more than one blocked right next to the stone.
            int r2 = r + dr, c2 = c + dc;
            if (r2 < 0 || r2 >= CaroGame.Size || c2 < 0 || c2 >= CaroGame.Size) return 1;
            return game.CellAt(r2, c2) == 0 ? 2 : 1;
        }

        private static double EvaluateCaro(CaroGame game, int row, int col, int player)
        {
            double total = 0;
            for (int d = 0; d < 4; d++)
            {
                int count = 1;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int r = row + sign * Cdr[d], c = col + sign * Cdc[d];
                    while (r >= 0 && r < CaroGame.Size && c >= 0 && c < CaroGame.Size && game.CellAt(r, c) == player)
                    {
                        count++;
                        r += sign * Cdr[d];
                        c += sign * Cdc[d];
                    }
                }
                int open = OpenSide(game, row, col, Cdr[d], Cdc[d], player)
                           + OpenSide(game, row, col, -Cdr[d], -Cdc[d], player);
                double value;
                if (count >= 5) value = 100000;
                else if (count == 4) value = open >= 1 ? 12000 : 700;
                else if (count == 3) value = open == 2 ? 900 : open == 1 ? 160 : 40;
                else if (count == 2) value = open == 2 ? 70 : open == 1 ? 18 : 6;
                else value = open == 2 ? 8 : 2;
                total += value;
            }
            return total;
        }

        // ---------------------------------------------------------------- Chess

        private const double ChessInfinity = 1000000000.0;
        private const double ChessMateScore = 1000000.0;

        private sealed class ChessSearchContext
        {
            public Stopwatch Clock;
            public int BudgetMs;
            public long Nodes;
            public bool Aborted;
        }

        private static string ChooseChess(ChessGame game, int player)
        {
            List<ChessMove> moves = game.LegalMovesForCurrent();
            if (moves.Count == 0) return null;

            switch (ChessDifficulty)
            {
                case 0:
                    // Very easy: mostly random, sometimes takes a free piece.
                    if (moves.Count > 1 && Rng.NextDouble() < 0.45) return moves[Rng.Next(moves.Count)].Text;
                    return ChooseChessOnePly(game, moves, player, 0.0, 350.0, 0.0, 0.25, 6.0);
                case 1:
                    // Easy: sees captures but often misses threats against its own pieces.
                    if (moves.Count > 1 && Rng.NextDouble() < 0.10) return moves[Rng.Next(moves.Count)].Text;
                    return ChooseChessOnePly(game, moves, player, 1.2, 55.0, 15.0, 0.7, 10.0);
                case 2:
                    // Normal: the classic one-ply opponent with hanging-piece caution.
                    return ChooseChessOnePly(game, moves, player, 6.0, 4.0, 60.0, 1.0, 10.0);
                case 3:
                    return ChooseChessSearch(game, moves, 2, 400);
                default:
                    return ChooseChessSearch(game, moves, 3, 900);
            }
        }

        private static string ChooseChessOnePly(ChessGame game, List<ChessMove> moves, int player,
            double hangingWeight, double noise, double checkBonus, double centerWeight, double captureWeight)
        {
            ChessMove best = moves[0];
            double bestScore = double.NegativeInfinity;
            foreach (ChessMove move in moves)
            {
                int captured = game.PieceAt(move.ToRow, move.ToCol);
                var clone = (ChessGame)game.Clone();
                if (!clone.ApplyKnownLegal(move)) continue;

                double score = 0;
                if (clone.IsOver)
                {
                    if (clone.Winner == player) score += ChessMateScore;
                    else if (clone.Winner == 0) score += 200;
                    else score -= 5000;
                }
                if (!clone.IsOver && clone.InCheck(3 - player)) score += checkBonus;

                int capturedValue = ChessGame.PieceValue(captured);
                if (capturedValue == 0 && Math.Abs(clone.PieceAt(move.ToRow, move.ToCol)) == ChessGame.Pawn &&
                    move.FromCol != move.ToCol)
                {
                    capturedValue = 100; // en passant
                }
                score += capturedValue * captureWeight;
                if (move.Promotion == 'q') score += captureWeight * 80;

                // Prefer central squares slightly.
                score += ((3.5 - Math.Abs(move.ToRow - 3.5)) + (3.5 - Math.Abs(move.ToCol - 3.5))) * centerWeight;

                // Penalise pieces left hanging to the opponent's next capture.
                if (hangingWeight > 0 && !clone.IsOver)
                {
                    int worstLoss = 0;
                    foreach (ChessMove reply in clone.LegalMovesForCurrent())
                    {
                        int v = ChessGame.PieceValue(clone.PieceAt(reply.ToRow, reply.ToCol));
                        if (v > worstLoss) worstLoss = v;
                    }
                    score -= worstLoss * hangingWeight;
                }

                score += Rng.NextDouble() * noise;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = move;
                }
            }
            return best.Text;
        }

        private static string ChooseChessSearch(ChessGame game, List<ChessMove> moves, int maxDepth, int budgetMs)
        {
            OrderChessMoves(game, moves);
            string bestMove = moves[0].Text;
            var clock = Stopwatch.StartNew();

            for (int depth = 1; depth <= maxDepth; depth++)
            {
                var ctx = new ChessSearchContext { Clock = clock, BudgetMs = budgetMs };
                double alpha = -ChessInfinity;
                double bestScore = -ChessInfinity;
                string iterationBest = null;
                bool completed = true;

                foreach (ChessMove move in moves)
                {
                    if (ctx.Aborted)
                    {
                        completed = false;
                        break;
                    }

                    var next = (ChessGame)game.Clone();
                    if (!next.ApplyKnownLegal(move)) continue;
                    double score = -NegamaxChess(next, depth - 1, -ChessInfinity, -alpha, ctx);
                    if (ctx.Aborted)
                    {
                        completed = false;
                        break;
                    }
                    if (score > bestScore)
                    {
                        bestScore = score;
                        iterationBest = move.Text;
                    }
                    if (score > alpha) alpha = score;
                }

                if (!completed || iterationBest == null) break;
                bestMove = iterationBest;

                if (bestScore >= ChessMateScore - 1000) break;
                if (clock.ElapsedMilliseconds >= budgetMs) break;
            }

            return bestMove;
        }

        private static double NegamaxChess(ChessGame game, int depth, double alpha, double beta,
                                           ChessSearchContext ctx)
        {
            int side = game.CurrentPlayer;
            if (game.IsOver)
            {
                if (game.Winner == 0) return 0;
                double mate = ChessMateScore + depth;
                return game.Winner == side ? mate : -mate;
            }
            if (depth <= 0) return EvaluateChess(game, side);

            ctx.Nodes++;
            if ((ctx.Nodes & 127) == 0 && ctx.Clock.ElapsedMilliseconds >= ctx.BudgetMs)
            {
                ctx.Aborted = true;
                return EvaluateChess(game, side);
            }

            List<ChessMove> moves = game.LegalMovesForCurrent();
            if (moves.Count == 0) return EvaluateChess(game, side);
            OrderChessMoves(game, moves);

            double best = -ChessInfinity;
            foreach (ChessMove move in moves)
            {
                var next = (ChessGame)game.Clone();
                if (!next.ApplyKnownLegal(move)) continue;
                double score = -NegamaxChess(next, depth - 1, -beta, -alpha, ctx);
                if (ctx.Aborted) return best > -ChessInfinity ? best : EvaluateChess(game, side);
                if (score > best) best = score;
                if (best > alpha) alpha = best;
                if (alpha >= beta) break;
            }

            return best > -ChessInfinity ? best : EvaluateChess(game, side);
        }

        private static void OrderChessMoves(ChessGame game, List<ChessMove> moves)
        {
            if (moves.Count < 2) return;
            var scored = new List<KeyValuePair<ChessMove, double>>(moves.Count);
            foreach (ChessMove move in moves)
                scored.Add(new KeyValuePair<ChessMove, double>(move, ChessMoveOrderScore(game, move)));
            scored.Sort((a, b) => b.Value.CompareTo(a.Value));
            for (int i = 0; i < scored.Count; i++) moves[i] = scored[i].Key;
        }

        private static double ChessMoveOrderScore(ChessGame game, ChessMove move)
        {
            double score = 0;
            int moving = game.PieceAt(move.FromRow, move.FromCol);
            int victim = game.PieceAt(move.ToRow, move.ToCol);
            if (victim != 0) score += 1000 + ChessGame.PieceValue(victim);
            if (move.Promotion == 'q') score += 900;
            if (Math.Abs(moving) == ChessGame.Pawn && move.FromCol != move.ToCol && victim == 0)
                score += 1100; // en passant
            if (Math.Abs(moving) == ChessGame.King && Math.Abs(move.ToCol - move.FromCol) == 2)
                score += 60; // castling
            score += 2.0 * ((3.5 - Math.Abs(move.ToRow - 3.5)) + (3.5 - Math.Abs(move.ToCol - 3.5)));
            return score;
        }

        private static double EvaluateChess(ChessGame game, int perspective)
        {
            double total = 0;
            for (int r = 0; r < 8; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    int piece = game.PieceAt(r, c);
                    if (piece == 0) continue;
                    int owner = ChessGame.SideOf(piece);
                    int type = Math.Abs(piece);
                    double value = ChessGame.PieceValue(piece);
                    double center = (3.5 - Math.Abs(r - 3.5)) + (3.5 - Math.Abs(c - 3.5));

                    switch (type)
                    {
                        case ChessGame.Pawn:
                        {
                            int advance = owner == ChessGame.White ? 6 - r : r - 1;
                            if (advance < 0) advance = 0;
                            if (advance > 5) advance = 5;
                            value += advance * 9 + center * 1.5;
                            break;
                        }
                        case ChessGame.Knight:
                            value += center * 14;
                            break;
                        case ChessGame.Bishop:
                            value += center * 9;
                            break;
                        case ChessGame.Rook:
                            value += (c == 3 || c == 4 ? 8 : 0) + center * 1.5;
                            break;
                        case ChessGame.Queen:
                            value += center * 4;
                            break;
                        case ChessGame.King:
                        {
                            int homeRow = owner == ChessGame.White ? 7 : 0;
                            value += r == homeRow ? 14 : -Math.Abs(r - homeRow) * 10;
                            break;
                        }
                    }

                    total += owner == perspective ? value : -value;
                }
            }
            return total;
        }

        // ---------------------------------------------------------------- Tag

        private static string ChooseTag(TagGame game, int player)
        {
            List<GameCell> dests = game.LegalDestinations(player);
            if (dests.Count == 0) return null;

            GameCell best = dests[0];
            double bestScore = double.NegativeInfinity;
            foreach (GameCell cell in dests)
            {
                // Stay away from the edges, where the chaser can corner the runner.
                int edge = Math.Min(Math.Min(cell.Row, TagGame.Size - 1 - cell.Row),
                                    Math.Min(cell.Col, TagGame.Size - 1 - cell.Col));
                double score;
                if (player == BoardGame.PlayerHost)
                {
                    int distance = Math.Abs(cell.Row - game.RunnerRow) + Math.Abs(cell.Col - game.RunnerCol);
                    bool catches = cell.Row == game.RunnerRow && cell.Col == game.RunnerCol;
                    score = catches ? 100000 : -distance * 10 + edge * 0.5 + Rng.NextDouble() * 0.4;
                }
                else
                {
                    int distance = Math.Abs(cell.Row - game.ItRow) + Math.Abs(cell.Col - game.ItCol);
                    score = distance * 10 + edge * 1.2 + Rng.NextDouble() * 0.4;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cell;
                }
            }
            return TagGame.CellText(best.Row, best.Col);
        }
    }
}

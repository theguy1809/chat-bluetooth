using System;
using System.Collections.Generic;

namespace BluetoothChat
{
    /// <summary>Simple computer opponent used by the built-in Demo Peer.</summary>
    public static class GameBot
    {
        private static readonly Random Rng = new Random();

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

        private static string ChooseChess(ChessGame game, int player)
        {
            List<ChessMove> moves = game.LegalMovesForCurrent();
            if (moves.Count == 0) return null;

            ChessMove best = moves[0];
            double bestScore = double.NegativeInfinity;
            foreach (ChessMove move in moves)
            {
                int captured = game.PieceAt(move.ToRow, move.ToCol);
                var clone = (ChessGame)game.Clone();
                if (!clone.TryApplyMove(move.Text)) continue;

                double score = 0;
                if (clone.IsOver)
                {
                    if (clone.Winner == player) score += 1000000;
                    else if (clone.Winner == 0) score += 200;
                    else score -= 5000;
                }
                if (!clone.IsOver && clone.InCheck(3 - player)) score += 60;

                int capturedValue = ChessGame.PieceValue(captured);
                if (capturedValue == 0 && Math.Abs(clone.PieceAt(move.ToRow, move.ToCol)) == ChessGame.Pawn &&
                    move.FromCol != move.ToCol)
                {
                    capturedValue = 100; // en passant
                }
                score += capturedValue * 10;
                if (move.Promotion == 'q') score += 800;

                // Prefer central squares slightly.
                score += (3.5 - Math.Abs(move.ToRow - 3.5)) + (3.5 - Math.Abs(move.ToCol - 3.5));

                // Penalise pieces left hanging to the opponent's next capture.
                if (!clone.IsOver)
                {
                    int worstLoss = 0;
                    foreach (ChessMove reply in clone.LegalMovesForCurrent())
                    {
                        int v = ChessGame.PieceValue(clone.PieceAt(reply.ToRow, reply.ToCol));
                        if (v > worstLoss) worstLoss = v;
                    }
                    score -= worstLoss * 6;
                }

                score += Rng.NextDouble() * 4;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = move;
                }
            }
            return best.Text;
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

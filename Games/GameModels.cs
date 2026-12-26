using System;
using Newtonsoft.Json;

namespace BluetoothChat
{
    public enum GameKind
    {
        Chess,
        Caro,
        Tag,
        Sabotage
    }

    public static class GameKinds
    {
        public static string ToWire(GameKind kind)
        {
            switch (kind)
            {
                case GameKind.Chess: return "chess";
                case GameKind.Caro: return "caro";
                case GameKind.Tag: return "tag";
                case GameKind.Sabotage: return "sabotage";
            }
            return "chess";
        }

        public static bool TryParse(string value, out GameKind kind)
        {
            kind = GameKind.Chess;
            if (string.IsNullOrWhiteSpace(value)) return false;
            switch (value.Trim().ToLowerInvariant())
            {
                case "chess": kind = GameKind.Chess; return true;
                case "caro": kind = GameKind.Caro; return true;
                case "tag": kind = GameKind.Tag; return true;
                case "sabotage": kind = GameKind.Sabotage; return true;
            }
            return false;
        }

        public static BoardGame Create(GameKind kind)
        {
            switch (kind)
            {
                case GameKind.Chess: return new ChessGame();
                case GameKind.Caro: return new CaroGame();
                case GameKind.Tag: return new TagGame();
                default: return null;
            }
        }
    }

    public struct GameCell
    {
        public int Row;
        public int Col;

        public GameCell(int row, int col)
        {
            Row = row;
            Col = col;
        }
    }

    public static class GameActions
    {
        public const string Invite = "invite";
        public const string Accept = "accept";
        public const string Decline = "decline";
        public const string Move = "move";
        public const string Resign = "resign";
        public const string Rematch = "rematch";
        public const string RematchRequest = "rematch-req";
        public const string Cancel = "cancel";
        public const string SabState = "sab-state";
        public const string SabAction = "sab-act";
        public const string SabEnd = "sab-end";
    }

    /// <summary>
    /// One lightweight game message carried inside a GAME protocol frame.
    /// The whole payload is a single JSON string, so older peers simply ignore the frame.
    /// </summary>
    public sealed class GameMessage
    {
        private const int MaxJsonLength = 4096;

        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        [JsonProperty("action")]
        public string Action { get; set; }

        [JsonProperty("game")]
        public string Game { get; set; }

        [JsonProperty("from")]
        public string From { get; set; }

        [JsonProperty("move")]
        public string Move { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }

        [JsonProperty("data")]
        public string Data { get; set; }

        public string ToJson()
        {
            return JsonConvert.SerializeObject(this, SerializerSettings);
        }

        public static GameMessage TryParse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaxJsonLength) return null;
            try
            {
                GameMessage message = JsonConvert.DeserializeObject<GameMessage>(json, SerializerSettings);
                if (message == null || string.IsNullOrWhiteSpace(message.Action)) return null;
                message.Action = message.Action.Trim().ToLowerInvariant();
                if (message.Game != null) message.Game = message.Game.Trim().ToLowerInvariant();
                if (message.Move != null) message.Move = message.Move.Trim();
                if (message.From != null && message.From.Length > 80) message.From = message.From.Substring(0, 80);
                if (message.Note != null && message.Note.Length > 120) message.Note = message.Note.Substring(0, 120);
                if (message.Data != null && message.Data.Length > 3900) message.Data = null;
                return message;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>Base class for the three turn-based board games. Player 1 is always the host.</summary>
    public abstract class BoardGame
    {
        public const int PlayerHost = 1;
        public const int PlayerGuest = 2;

        public bool IsOver { get; protected set; }
        public int Winner { get; protected set; }
        public bool IsDraw { get { return IsOver && Winner == 0; } }
        /// <summary>"checkmate", "stalemate", "insufficient", "five", "full", "caught", "escaped", "resign", "disconnect".</summary>
        public string EndReason { get; protected set; } = string.Empty;

        public int LastFromRow { get; protected set; } = -1;
        public int LastFromCol { get; protected set; } = -1;
        public int LastToRow { get; protected set; } = -1;
        public int LastToCol { get; protected set; } = -1;

        public abstract GameKind Kind { get; }
        public abstract int CurrentPlayer { get; }

        /// <summary>Applies a move only when it is legal for the side to move.</summary>
        public abstract bool TryApplyMove(string move);

        /// <summary>Ends the game early (resignation, disconnect).</summary>
        public void EndEarly(int winner)
        {
            EndEarly(winner, "resign");
        }

        public virtual void EndEarly(int winner, string reason)
        {
            if (IsOver) return;
            IsOver = true;
            Winner = winner;
            EndReason = string.IsNullOrEmpty(reason) ? "resign" : reason;
        }

        public abstract BoardGame Clone();
    }
}

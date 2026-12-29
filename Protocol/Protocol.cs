using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace BluetoothChat
{
    /// <summary>Frame construction and JSON codec. Headers are always exactly one line.</summary>
    public static class Protocol
    {
        public const string PublicScope = "PUBLIC";
        public const string PrivateScope = "PRIVATE";
        public const string TargetPublic = "PUBLIC";

        public const string TypeText = "TEXT";
        public const string TypeFile = "FILE";
        public const string TypeHistory = "HISTORY";
        public const string TypeHello = "HELLO";
        public const string TypeNick = "NICK";
        public const string TypePing = "PING";
        public const string TypePong = "PONG";
        public const string TypeTyping = "TYPING";
        public const string TypeGame = "GAME";

        /// <summary>Advertised in HELLO/NICK; older peers safely ignore extra fields and unknown frames.</summary>
        public const string AppVersion = "1.11";
        public const string CapTyping = "typing";
        public const string CapGames = "games";
        public const string CapSabotage = "sabotage";
        public const string HelloCapabilities = CapTyping + "," + CapGames + "," + CapSabotage;

        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            DateParseHandling = DateParseHandling.None
        };

        public static long NowUnixMs()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        public static string NewMessageId()
        {
            return Guid.NewGuid().ToString("N");
        }

        public static byte[] Encode(Frame frame)
        {
            string json = JsonConvert.SerializeObject(frame, SerializerSettings);
            if (json.IndexOf('\n') >= 0 || json.IndexOf('\r') >= 0)
                throw new InvalidOperationException(Loc.ErrFrameLineBreak);
            return Encoding.UTF8.GetBytes(json + "\n");
        }

        public static Frame Parse(string json)
        {
            Frame frame = JsonConvert.DeserializeObject<Frame>(json, SerializerSettings);
            if (frame == null || string.IsNullOrWhiteSpace(frame.PayloadType))
                throw new InvalidDataException(Loc.ErrMalformedMissingType);
            frame.PayloadType = frame.PayloadType.Trim().ToUpperInvariant();
            return frame;
        }

        public static Frame Hello(string senderId, string nickname)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypeHello,
                SenderId = senderId,
                SenderNickname = nickname,
                TimestampUtc = NowUnixMs(),
                AppVersion = AppVersion,
                Capabilities = HelloCapabilities
            };
        }

        public static Frame Nick(string senderId, string nickname)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypeNick,
                SenderId = senderId,
                SenderNickname = nickname,
                TimestampUtc = NowUnixMs(),
                AppVersion = AppVersion,
                Capabilities = HelloCapabilities
            };
        }

        /// <summary>
        /// Ephemeral typing signal. 1.4 peers advertise "typing" in HELLO before any
        /// TYPING frame is sent to them; 1.3 peers never see this frame type at all.
        /// </summary>
        public static Frame Typing(string senderId, string nickname, string scope, string targetId, bool isTyping)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypeTyping,
                Scope = scope,
                SenderId = senderId,
                SenderNickname = nickname,
                TargetId = targetId,
                TimestampUtc = NowUnixMs(),
                IsTyping = isTyping
            };
        }

        public static Frame Game(string senderId, string nickname, string targetId, string gameData)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypeGame,
                Scope = PrivateScope,
                SenderId = senderId,
                SenderNickname = nickname,
                TargetId = targetId,
                TimestampUtc = NowUnixMs(),
                GameData = gameData
            };
        }

        public static Frame Ping(string senderId, string nickname)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypePing,
                SenderId = senderId,
                SenderNickname = nickname,
                TimestampUtc = NowUnixMs()
            };
        }

        public static Frame Pong(string senderId, string nickname)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypePong,
                SenderId = senderId,
                SenderNickname = nickname,
                TimestampUtc = NowUnixMs()
            };
        }

        public static Frame Text(string senderId, string nickname, string scope, string targetId, string text)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypeText,
                Scope = scope,
                SenderId = senderId,
                SenderNickname = nickname,
                TargetId = targetId,
                TimestampUtc = NowUnixMs(),
                Text = text
            };
        }

        public static Frame History(string senderId, string nickname, string messageId, long timestampUtc, string text)
        {
            return new Frame
            {
                MessageId = messageId,
                PayloadType = TypeHistory,
                Scope = PublicScope,
                SenderId = senderId,
                SenderNickname = nickname,
                TargetId = TargetPublic,
                TimestampUtc = timestampUtc,
                Text = text
            };
        }

        public static Frame File(string senderId, string nickname, string scope, string targetId, string fileName, long fileSize)
        {
            return new Frame
            {
                MessageId = NewMessageId(),
                PayloadType = TypeFile,
                Scope = scope,
                SenderId = senderId,
                SenderNickname = nickname,
                TargetId = targetId,
                TimestampUtc = NowUnixMs(),
                FileName = fileName,
                FileSize = fileSize
            };
        }
    }
}

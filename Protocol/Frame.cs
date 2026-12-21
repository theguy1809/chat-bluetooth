using System;
using Newtonsoft.Json;

namespace BluetoothChat
{
    /// <summary>
    /// One protocol frame. The wire format is a single UTF-8 JSON line terminated by '\n'.
    /// For payloadType == "FILE", exactly <see cref="FileSize"/> raw bytes follow the header.
    /// </summary>
    public sealed class Frame
    {
        [JsonProperty("messageId")]
        public string MessageId { get; set; }

        /// <summary>TEXT, FILE, HELLO, NICK, PING, PONG.</summary>
        [JsonProperty("payloadType")]
        public string PayloadType { get; set; }

        /// <summary>PUBLIC or PRIVATE (data frames only).</summary>
        [JsonProperty("scope")]
        public string Scope { get; set; }

        [JsonProperty("senderId")]
        public string SenderId { get; set; }

        [JsonProperty("senderNickname")]
        public string SenderNickname { get; set; }

        /// <summary>"PUBLIC" or the target peer id (normalized MAC).</summary>
        [JsonProperty("targetId")]
        public string TargetId { get; set; }

        /// <summary>Unix time in milliseconds.</summary>
        [JsonProperty("timestampUtc")]
        public long TimestampUtc { get; set; }

        [JsonProperty("text")]
        public string Text { get; set; }

        [JsonProperty("fileName")]
        public string FileName { get; set; }

        [JsonProperty("fileSize")]
        public long FileSize { get; set; }

        // ---- 1.4 optional fields. 1.3 ignores unknown JSON members and unknown
        // payload types, so every addition here is backward compatible. ----

        /// <summary>App version advertised in HELLO/NICK (e.g. "1.4").</summary>
        [JsonProperty("appVersion")]
        public string AppVersion { get; set; }

        /// <summary>Comma-separated optional capabilities, e.g. "typing".</summary>
        [JsonProperty("capabilities")]
        public string Capabilities { get; set; }

        /// <summary>TYPING frames: true when the sender started typing, false when stopped.</summary>
        [JsonProperty("isTyping")]
        public bool? IsTyping { get; set; }

        /// <summary>GAME frames (1.5): JSON game message for Chess / Caro / Tag.</summary>
        [JsonProperty("gameData")]
        public string GameData { get; set; }
    }
}

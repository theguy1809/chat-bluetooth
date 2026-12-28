using System;

namespace BluetoothChat
{
    /// <summary>Single place for tunable protocol / transfer limits.</summary>
    internal static class AppSettings
    {
        public const int MaxPeers = 8;
        public const long MaxFileBytes = 10L * 1024 * 1024;   // 10 MB
        public const int FileChunkSize = 32 * 1024;           // 32 KB
        public const int MaxHeaderBytes = 8 * 1024;           // one JSON line

        public const int PingIntervalSeconds = 12;
        public const int PeerTimeoutSeconds = 36;
        public const int MaintenanceIntervalMs = 5000;
        public const int ConnectTimeoutMs = 25000;

        public const int DedupCacheSize = 1000;
        public static readonly TimeSpan DedupTtl = TimeSpan.FromMinutes(10);

        /// <summary>How many recent public text lines are replayed to a newly connected peer.</summary>
        public const int HistoryReplayCount = 30;

        /// <summary>Public FILE frames are relayed in the mesh. Disable to save radio bandwidth.</summary>
        public const bool RelayPublicFiles = true;

        // ---- typing indicator (client-side timing, no wire contract changes) ----
        public const int TypingRepeatMs = 2500;      // resend "still typing" while composing
        public const int TypingIdleMs = 1800;        // stop typing after this much keyboard silence
        public const int TypingExpiryMs = 5500;      // remote indicator disappears after this

        // ---- automatic reconnection of dropped outbound peers ----
        public static readonly int[] ReconnectDelaysMs = { 1500, 3500, 7000, 12000, 18000 };
        public const int ReconnectAttemptTimeoutMs = 15000;

        public static string AppDataDir { get; } =
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BluetoothChat");

        public static string ReceivedFilesDir { get; } =
            System.IO.Path.Combine(AppDataDir, "ReceivedFiles");

        public static string PreferencesFile { get; } =
            System.IO.Path.Combine(AppDataDir, "settings.json");

        public static string UpdatesDir { get; } =
            System.IO.Path.Combine(AppDataDir, "updates");

        public static void EnsureFolders()
        {
            System.IO.Directory.CreateDirectory(AppDataDir);
            System.IO.Directory.CreateDirectory(ReceivedFilesDir);
        }
    }
}

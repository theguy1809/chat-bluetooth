using System;
using System.IO;
using System.Text;

namespace BluetoothChat
{
    /// <summary>
    /// Small best-effort diagnostics log for Bluetooth setup and connection problems.
    /// Stored at %LocalAppData%\BluetoothChat\diagnostics.log and capped on size.
    /// </summary>
    internal static class DiagLog
    {
        private const long MaxBytes = 256 * 1024;
        private static readonly object Sync = new object();
        private static readonly string LogPath = Path.Combine(AppSettings.AppDataDir, "diagnostics.log");

        public static void Write(string area, string message)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(AppSettings.AppDataDir);
                    if (File.Exists(LogPath))
                    {
                        var info = new FileInfo(LogPath);
                        if (info.Length > MaxBytes)
                        {
                            string old = LogPath + ".old";
                            try { File.Delete(old); } catch { }
                            try { File.Move(LogPath, old); } catch { }
                        }
                    }

                    string line = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") + "Z [" + area + "] " + message + "\r\n";
                    File.AppendAllText(LogPath, line, new UTF8Encoding(false));
                }
            }
            catch
            {
                // Diagnostics must never affect the app.
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BluetoothChat
{
    /// <summary>Filename sanitising and collision-free allocation inside ReceivedFiles.</summary>
    internal static class FileNames
    {
        private static readonly object Sync = new object();

        private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        public static string Sanitize(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "file";

            name = Path.GetFileName(name.Trim());

            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                sb.Append(Array.IndexOf(invalid, c) >= 0 || char.IsControl(c) ? '_' : c);
            }

            name = sb.ToString().Trim().TrimEnd('.');

            if (name.Length == 0 || name == "." || name == "..") name = "file";

            string stem = Path.GetFileNameWithoutExtension(name);
            if (Reserved.Contains(stem)) name = "_" + name;

            if (name.Length > 100)
            {
                string ext = Path.GetExtension(name);
                if (ext.Length > 20) ext = string.Empty;
                int stemLen = Math.Max(1, 100 - ext.Length);
                name = name.Substring(0, Math.Min(stemLen, name.Length)) + ext;
            }

            return name;
        }

        /// <summary>
        /// Creates "name.ext", then "name (1).ext", "name (2).ext"... and returns the open stream.
        /// CreateNew is used so two concurrent receives can never write the same file.
        /// </summary>
        public static FileStream CreateNewFile(string directory, string requestedName, out string path)
        {
            Directory.CreateDirectory(directory);
            string fileName = Sanitize(requestedName);
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);

            lock (Sync)
            {
                for (int i = 0; i < 1000; i++)
                {
                    string candidate = Path.Combine(directory, i == 0 ? fileName : stem + " (" + i + ")" + ext);
                    try
                    {
                        var stream = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write,
                            FileShare.None, AppSettings.FileChunkSize, FileOptions.Asynchronous);
                        path = candidate;
                        return stream;
                    }
                    catch (IOException)
                    {
                        if (!File.Exists(candidate)) throw;
                    }
                }
            }

            throw new IOException(Loc.ErrNoUniqueFileName(directory));
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }
    }
}

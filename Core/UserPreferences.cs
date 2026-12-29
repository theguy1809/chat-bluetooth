using System;
using System.IO;
using Newtonsoft.Json;

namespace BluetoothChat
{
    /// <summary>
    /// Small JSON preferences file in %LOCALAPPDATA%\BluetoothChat\settings.json.
    /// All reads/writes are best effort: a missing or corrupt file falls back to defaults.
    /// </summary>
    public sealed class UserPreferences
    {
        [JsonProperty("nickname")]
        public string Nickname { get; set; } = string.Empty;

        [JsonProperty("autoListen")]
        public bool AutoListen { get; set; } = true;

        [JsonProperty("soundEnabled")]
        public bool SoundEnabled { get; set; } = true;

        [JsonProperty("notificationsEnabled")]
        public bool NotificationsEnabled { get; set; } = true;

        [JsonProperty("language")]
        public string Language { get; set; } = string.Empty;

        [JsonProperty("windowWidth")]
        public int WindowWidth { get; set; }

        [JsonProperty("windowHeight")]
        public int WindowHeight { get; set; }

        [JsonProperty("chessDifficulty")]
        public int ChessDifficulty { get; set; } = GameBot.DefaultChessDifficulty;

        public static UserPreferences Load()
        {
            return LoadFrom(AppSettings.PreferencesFile);
        }

        public static UserPreferences LoadFrom(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    UserPreferences prefs = JsonConvert.DeserializeObject<UserPreferences>(json);
                    if (prefs != null)
                    {
                        prefs.Nickname = prefs.Nickname ?? string.Empty;
                        prefs.Language = Loc.Normalize(prefs.Language);
                        prefs.ChessDifficulty = GameBot.ClampChessDifficulty(prefs.ChessDifficulty);
                        return prefs;
                    }
                }
            }
            catch
            {
                // Corrupt or unreadable settings must never stop the app from starting.
            }
            return new UserPreferences();
        }

        public void Save()
        {
            SaveTo(AppSettings.PreferencesFile);
        }

        public void SaveTo(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch
            {
                // Preferences are a convenience; disk errors are non-fatal.
            }
        }
    }
}

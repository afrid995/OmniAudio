using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace OmniAudio
{
    internal sealed class SavedOutput
    {
        public string Id { get; set; }
        public bool Selected { get; set; }
        public int Volume { get; set; } = 50;
        public bool Muted { get; set; }
        public int Delay { get; set; }
        public int EqLow { get; set; }
        public int EqMid { get; set; }
        public int EqHigh { get; set; }
    }
    internal sealed class Profile
    {
        public string Name { get; set; } = "My outputs";
        public string Source { get; set; }
        public int Master { get; set; } = 50;
        public bool Adaptive { get; set; } = true;
        // Never persist a PID: process identity is session-specific and may be reused.
        [System.Text.Json.Serialization.JsonIgnore]
        public int ProcessId { get; set; }
        public List<SavedOutput> Outputs { get; set; } = new List<SavedOutput>();
        internal void Validate()
        {
            if (String.IsNullOrWhiteSpace(Name) || Name.Length > 60 || Master < 0 || Master > 100 || Outputs == null || Outputs.Count > 256)
                throw new InvalidDataException("Invalid profile fields");
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SavedOutput output in Outputs)
            {
                if (output == null || String.IsNullOrEmpty(output.Id) || output.Id.Length > 2048 || !ids.Add(output.Id) || output.Volume < 0 || output.Volume > 100 || output.Delay < 0 || output.Delay > 2000 ||
                    output.EqLow < -12 || output.EqLow > 12 || output.EqMid < -12 || output.EqMid > 12 || output.EqHigh < -12 || output.EqHigh > 12)
                    throw new InvalidDataException("Invalid output profile");
            }
        }
    }
    internal static class ProfileStore
    {
        internal static readonly string DirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniAudio");
        internal static readonly string FilePath = Path.Combine(DirectoryPath, "profiles.json");
        internal static List<Profile> Read(string path)
        {
            if (!File.Exists(path)) return new List<Profile>();
            if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException("Profile file exceeds 1 MiB");
            List<Profile> profiles = JsonSerializer.Deserialize<List<Profile>>(File.ReadAllText(path));
            if (profiles == null || profiles.Count > 32) throw new InvalidDataException("Too many profiles");
            foreach (Profile profile in profiles) { if (profile == null) throw new InvalidDataException("Null profile"); profile.Validate(); }
            return profiles;
        }
        internal static void Save(string path, List<Profile> profiles)
        {
            if (profiles.Count > 32) throw new InvalidDataException("Maximum 32 profiles");
            foreach (Profile profile in profiles) profile.Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(profiles, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, true);
        }
    }

    internal enum ThemePreference
    {
        System = 0,
        Light = 1,
        Dark = 2
    }

    internal sealed class HotkeySetting
    {
        public string Action { get; set; }
        public string Gesture { get; set; }
    }

    internal sealed class AppPreferences
    {
        public ThemePreference Theme { get; set; } = ThemePreference.System;
        public bool MinimizeToTrayOnClose { get; set; }
        public bool GlobalHotkeysEnabled { get; set; } = true;
        public List<HotkeySetting> Hotkeys { get; set; } = DefaultHotkeys();
        public bool MiniPlayerAlwaysOnTop { get; set; }
        public double? MiniPlayerLeft { get; set; }
        public double? MiniPlayerTop { get; set; }
        public bool AutoCheckUpdates { get; set; }
        public bool IncludePrereleaseUpdates { get; set; }
        public int UpdateTimeoutSeconds { get; set; } = 8;

        internal static List<HotkeySetting> DefaultHotkeys()
        {
            return new List<HotkeySetting>
            {
                new HotkeySetting { Action = "ToggleRouting", Gesture = "Ctrl+Alt+R" },
                new HotkeySetting { Action = "ToggleMute", Gesture = "Ctrl+Alt+M" },
                new HotkeySetting { Action = "MasterUp", Gesture = "Ctrl+Alt+Up" },
                new HotkeySetting { Action = "MasterDown", Gesture = "Ctrl+Alt+Down" },
                new HotkeySetting { Action = "TogglePause", Gesture = "Ctrl+Alt+P" },
                new HotkeySetting { Action = "OpenMain", Gesture = "Ctrl+Alt+O" },
                new HotkeySetting { Action = "ToggleMiniPlayer", Gesture = "Ctrl+Alt+I" }
            };
        }
    }

    internal static class PreferencesStore
    {
        internal static readonly string FilePath = Path.Combine(ProfileStore.DirectoryPath, "settings.json");
        internal static AppPreferences Read(string path)
        {
            if (!File.Exists(path)) return new AppPreferences();
            if (new FileInfo(path).Length > 64 * 1024) throw new InvalidDataException("Settings file too large");
            AppPreferences prefs = JsonSerializer.Deserialize<AppPreferences>(File.ReadAllText(path));
            if (prefs == null || !Enum.IsDefined(typeof(ThemePreference), prefs.Theme))
                throw new InvalidDataException("Invalid settings");
            if (prefs.Hotkeys == null || prefs.Hotkeys.Count == 0) prefs.Hotkeys = AppPreferences.DefaultHotkeys();
            prefs.UpdateTimeoutSeconds = Math.Max(2, Math.Min(30, prefs.UpdateTimeoutSeconds));
            return prefs;
        }
        internal static void Save(string path, AppPreferences prefs)
        {
            if (prefs == null || !Enum.IsDefined(typeof(ThemePreference), prefs.Theme))
                throw new InvalidDataException("Invalid settings");
            if (prefs.Hotkeys == null || prefs.Hotkeys.Count > 32) throw new InvalidDataException("Invalid hotkeys");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(prefs, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, true);
        }
    }
}

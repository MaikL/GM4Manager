using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace GM4ManagerWPF.Services
{
    public static class AppSettingsManager
    {
        private const string SettingsFileName = "appsettings.json";

        private static AppSettings? _settings;

        public static AppSettings Settings
        {
            get
            {
                if (_settings is null)
                {
                    if (IsInDesignMode)
                    {
                        _settings = GetDefaults();
                    }
                    else
                    {
                        Load();
                    }
                }
                return _settings!;
            }
        }

        // Detect if the app is running in design mode (e.g., Visual Studio Designer)
        public static bool IsInDesignMode =>
            LicenseManager.UsageMode == LicenseUsageMode.Designtime ||
            AppDomain.CurrentDomain.FriendlyName.Contains("devenv", StringComparison.OrdinalIgnoreCase) ||
            Environment.CommandLine.Contains("VisualStudio", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Loads the settings from the JSON file next to the executable, creating it with defaults if it is missing.
        /// </summary>
        public static void Load()
        {
            string path = GetSettingsFilePath();

            if (!File.Exists(path))
            {
                _settings = GetDefaults();
                Save();
                return;
            }

            string json = File.ReadAllText(path);
            _settings = JsonSerializer.Deserialize<AppSettings>(json)
                        ?? throw new InvalidOperationException("Failed to deserialize appsettings.json.");
        }

        public static void Save()
        {
            string path = GetSettingsFilePath();
            Debug.WriteLine($"saving file: {path}");
            File.WriteAllText(path, JsonSerializer.Serialize(_settings));
        }

        public static void SetLanguage(string languageCode)
        {
            Settings.UserLanguage = languageCode;
            Save();
        }

        public static void SetTheme(string theme)
        {
            if (Settings.Theme == theme)
            {
                return;
            }
            Settings.Theme = theme;
            Save();
        }

        /// <summary>
        /// Applies the saved language. Call once at startup, before the first window is created.
        /// </summary>
        public static void ApplyUserCulture()
        {
            CultureInfo culture;
            try
            {
                culture = string.IsNullOrWhiteSpace(Settings.UserLanguage)
                    ? CultureInfo.CurrentUICulture
                    : new CultureInfo(Settings.UserLanguage);
            }
            catch (CultureNotFoundException)
            {
                culture = new CultureInfo("en");
            }

            LanguageService.ApplyCulture(culture);
        }

        private static string GetSettingsFilePath()
        {
            string baseDir = IsInDesignMode
                ? Environment.CurrentDirectory
                : AppDomain.CurrentDomain.BaseDirectory;

            return Path.Combine(baseDir, SettingsFileName);
        }

        private static AppSettings GetDefaults() => new()
        {
            Domain = "example.local",
            OverwriteCurrentDomain = false,
            StartShare = @"C:\Windows",
            UserLanguage = string.Empty, // empty = language of the operating system
            Theme = "Light"
        };
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Central theme engine for StreamTools. Manages registered <see cref="IThemeProvider"/>s,
    /// persists theme preference, auto-detects Streamer.bot / Windows Dark vs Light mode, and
    /// dynamically updates attached WPF windows and dialogs in real time.
    /// </summary>
    public sealed class ThemeEngine
    {
        private const string EmbeddedStylesResourceName = "StreamTools.Core.Theming.FluentStyles.xaml";
        private const string PreferenceFileName = "streamtools_theme.json";

        private sealed class ThemePreferenceFile
        {
            [JsonProperty("themeId")]
            public string ThemeId { get; set; }
        }

        private sealed class AttachedWindowEntry
        {
            public WeakReference WindowRef;
            public Dispatcher Dispatcher;
            public ResourceDictionary PaletteDictionary;
        }

        private static readonly ThemeEngine DefaultInstance = new ThemeEngine();

        private readonly object syncLock = new object();
        private readonly List<IThemeProvider> providers = new List<IThemeProvider>();
        private readonly List<AttachedWindowEntry> attachedWindows = new List<AttachedWindowEntry>();

        private string selectedThemeId = BuiltInThemes.AutoId;
        private string preferenceDataFolder;
        private IThemeProvider activeTheme;

        public static ThemeEngine Instance => DefaultInstance;

        public event EventHandler<IThemeProvider> ThemeChanged;

        private ThemeEngine()
        {
            providers.Add(BuiltInThemes.StreamerBotDark);
            providers.Add(BuiltInThemes.StreamerBotLight);
            activeTheme = ResolveTheme(BuiltInThemes.AutoId);
        }

        /// <summary>Currently active resolved theme provider.</summary>
        public IThemeProvider ActiveTheme
        {
            get
            {
                lock (syncLock)
                    return activeTheme;
            }
        }

        /// <summary>Selected theme ID ("auto", "dark", "light", or a custom provider ID).</summary>
        public string SelectedThemeId
        {
            get
            {
                lock (syncLock)
                    return selectedThemeId;
            }
        }

        /// <summary>Snapshot of all registered <see cref="IThemeProvider"/>s.</summary>
        public IReadOnlyList<IThemeProvider> AvailableThemes
        {
            get
            {
                lock (syncLock)
                    return providers.ToList();
            }
        }

        /// <summary>
        /// Registers a custom <see cref="IThemeProvider"/> (or replaces one with the same Id).
        /// </summary>
        public void RegisterTheme(IThemeProvider provider)
        {
            if (provider == null)
                throw new ArgumentNullException(nameof(provider));

            IThemeProvider notifyTheme = null;
            lock (syncLock)
            {
                int existingIndex = providers.FindIndex(p =>
                    string.Equals(p.Id, provider.Id, StringComparison.OrdinalIgnoreCase));
                if (existingIndex >= 0)
                    providers[existingIndex] = provider;
                else
                    providers.Add(provider);

                if (string.Equals(selectedThemeId, provider.Id, StringComparison.OrdinalIgnoreCase))
                {
                    activeTheme = provider;
                    notifyTheme = provider;
                }
            }

            if (notifyTheme != null)
                BroadcastThemeChange(notifyTheme);
        }

        /// <summary>
        /// Loads the persisted theme preference from <paramref name="dataFolder"/> (if present)
        /// and resolves the active theme.
        /// </summary>
        public void Initialize(string dataFolder)
        {
            string savedId = BuiltInThemes.AutoId;
            if (!string.IsNullOrWhiteSpace(dataFolder))
            {
                lock (syncLock)
                    preferenceDataFolder = dataFolder;

                string path = Path.Combine(dataFolder, PreferenceFileName);
                try
                {
                    if (File.Exists(path))
                    {
                        var pref = JsonConvert.DeserializeObject<ThemePreferenceFile>(File.ReadAllText(path));
                        if (pref != null && !string.IsNullOrWhiteSpace(pref.ThemeId))
                            savedId = pref.ThemeId.Trim();
                    }
                }
                catch
                {
                    // Ignore malformed preference files and fall back to Auto.
                }
            }

            SetTheme(savedId, false);
        }

        /// <summary>
        /// Switches the active theme immediately across all attached StreamTools windows.
        /// Pass <see cref="BuiltInThemes.AutoId"/> to match Streamer.bot / Windows automatically.
        /// </summary>
        public void SetTheme(string themeId, bool persist = true)
        {
            string normalized = string.IsNullOrWhiteSpace(themeId) ? BuiltInThemes.AutoId : themeId.Trim();
            IThemeProvider resolved;
            string folderToSave;

            lock (syncLock)
            {
                selectedThemeId = normalized;
                resolved = ResolveTheme(normalized);
                activeTheme = resolved;
                folderToSave = preferenceDataFolder;
            }

            if (persist && !string.IsNullOrWhiteSpace(folderToSave))
            {
                SavePreference(folderToSave, normalized);
            }

            BroadcastThemeChange(resolved);
        }

        /// <summary>
        /// Attaches the live Fluent styles and current theme palette to a WPF <see cref="Window"/>.
        /// Automatically applies Windows 10/11 DWM title bar theming and unsubscribes when closed.
        /// </summary>
        public void Attach(Window window)
        {
            if (window == null)
                throw new ArgumentNullException(nameof(window));

            IThemeProvider current = ActiveTheme;

            var paletteDictionary = new ResourceDictionary();
            current.Palette.PopulateResources(paletteDictionary);

            var stylesDictionary = LoadEmbeddedStyles();

            window.Resources.MergedDictionaries.Add(paletteDictionary);
            window.Resources.MergedDictionaries.Add(stylesDictionary);

            window.SetResourceReference(Window.BackgroundProperty, ThemeKeys.WindowBackgroundBrush);
            window.SetResourceReference(Window.ForegroundProperty, ThemeKeys.TextPrimaryBrush);
            window.FontFamily = new FontFamily("Segoe UI");
            window.FontSize = 12.5;
            window.UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);

            var entry = new AttachedWindowEntry
            {
                WindowRef = new WeakReference(window),
                Dispatcher = window.Dispatcher,
                PaletteDictionary = paletteDictionary
            };

            lock (syncLock)
                attachedWindows.Add(entry);

            window.SourceInitialized += (sender, e) =>
            {
                WindowChromeHelper.ApplyToWindow(window, ActiveTheme);
            };

            if (window.IsLoaded)
            {
                WindowChromeHelper.ApplyToWindow(window, current);
            }

            window.Closed += (sender, e) =>
            {
                lock (syncLock)
                    attachedWindows.Remove(entry);
            };
        }

        /// <summary>
        /// Attempts to detect whether the hosting Streamer.bot 1.0+ instance (or Windows) is currently in Dark Mode.
        /// Defaults to <c>true</c> (Dark) to match Streamer.bot 1.0's default theme.
        /// </summary>
        public static bool DetectHostIsDark()
        {
            // 1. Inspect host WPF Application.Current (Streamer.bot 1.0+) background luminance safely.
            try
            {
                var app = Application.Current;
                if (app != null && app.Resources != null)
                {
                    bool? detected = TryDetectDarkFromResources(app.Resources);
                    if (detected.HasValue)
                        return detected.Value;
                }
            }
            catch
            {
                // Cross-thread or host resource access failed; fall back cleanly.
            }

            // 2. Inspect Windows Personalize AppsUseLightTheme registry setting.
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        var val = key.GetValue("AppsUseLightTheme");
                        if (val is int)
                            return ((int)val) == 0;
                    }
                }
            }
            catch
            {
                // Registry unavailable; fall back to Streamer.bot 1.0 default (Dark).
            }

            return true;
        }

        private static bool? TryDetectDarkFromResources(ResourceDictionary resources)
        {
            // Common WPF-UI / Fluent / MahApps / generic background resource keys
            string[] probeKeys =
            {
                "ApplicationBackgroundBrush",
                "ApplicationBackgroundColor",
                "SolidBackgroundFillColorBaseBrush",
                "SolidBackgroundFillColorBase",
                "WindowBackgroundBrush",
                "ControlFillColorDefaultBrush"
            };

            foreach (string key in probeKeys)
            {
                if (!resources.Contains(key))
                    continue;

                object value = resources[key];
                Color? color = null;
                if (value is SolidColorBrush)
                    color = ((SolidColorBrush)value).Color;
                else if (value is Color)
                    color = (Color)value;

                if (color.HasValue && color.Value.A > 0)
                {
                    double luminance = (0.299 * color.Value.R + 0.587 * color.Value.G + 0.114 * color.Value.B) / 255.0;
                    return luminance < 0.5;
                }
            }

            return null;
        }

        private IThemeProvider ResolveTheme(string themeId)
        {
            if (string.Equals(themeId, BuiltInThemes.AutoId, StringComparison.OrdinalIgnoreCase))
            {
                bool hostIsDark = DetectHostIsDark();
                return hostIsDark ? BuiltInThemes.StreamerBotDark : BuiltInThemes.StreamerBotLight;
            }

            var match = providers.FirstOrDefault(p =>
                string.Equals(p.Id, themeId, StringComparison.OrdinalIgnoreCase));
            return match ?? BuiltInThemes.StreamerBotDark;
        }

        private void BroadcastThemeChange(IThemeProvider theme)
        {
            List<AttachedWindowEntry> snapshot;
            lock (syncLock)
            {
                attachedWindows.RemoveAll(e => !e.WindowRef.IsAlive);
                snapshot = attachedWindows.ToList();
            }

            foreach (var entry in snapshot)
            {
                var win = entry.WindowRef.Target as Window;
                if (win == null || entry.Dispatcher == null || entry.Dispatcher.HasShutdownStarted)
                    continue;

                var localEntry = entry;
                entry.Dispatcher.BeginInvoke((Action)(() =>
                {
                    var targetWin = localEntry.WindowRef.Target as Window;
                    if (targetWin == null)
                        return;

                    theme.Palette.PopulateResources(localEntry.PaletteDictionary);
                    WindowChromeHelper.ApplyToWindow(targetWin, theme);
                }));
            }

            var handler = ThemeChanged;
            if (handler != null)
                handler(this, theme);
        }

        private static ResourceDictionary LoadEmbeddedStyles()
        {
            var asm = typeof(ThemeEngine).Assembly;
            using (var stream = asm.GetManifestResourceStream(EmbeddedStylesResourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("Embedded theme resource not found: " + EmbeddedStylesResourceName);

                var loaded = XamlReader.Load(stream) as ResourceDictionary;
                if (loaded == null)
                    throw new InvalidOperationException("Embedded theme resource did not produce a ResourceDictionary.");

                return loaded;
            }
        }

        private static void SavePreference(string dataFolder, string themeId)
        {
            try
            {
                Directory.CreateDirectory(dataFolder);
                string path = Path.Combine(dataFolder, PreferenceFileName);
                string json = JsonConvert.SerializeObject(new ThemePreferenceFile { ThemeId = themeId }, Formatting.Indented);
                File.WriteAllText(path, json);
            }
            catch
            {
                // Preference persistence is best-effort.
            }
        }
    }
}

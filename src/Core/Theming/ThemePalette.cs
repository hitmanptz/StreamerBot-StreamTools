using System;
using System.Windows;
using System.Windows.Media;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Complete semantic color palette for a StreamTools theme.
    /// All brushes generated from this palette are frozen for cross-thread WPF safety.
    /// </summary>
    public sealed class ThemePalette
    {
        // Window & layout surfaces
        public Color WindowBackground { get; set; }
        public Color SidebarBackground { get; set; }
        public Color ContentBackground { get; set; }
        public Color CardBackground { get; set; }
        public Color CardAltBackground { get; set; }

        // Interactive controls
        public Color ControlBackground { get; set; }
        public Color ControlHover { get; set; }
        public Color ControlPressed { get; set; }
        public Color ControlDisabled { get; set; }
        public Color InputBackground { get; set; }
        public Color InputFocusBackground { get; set; }

        // Borders
        public Color Border { get; set; }
        public Color SubtleBorder { get; set; }
        public Color ControlBorder { get; set; }
        public Color ControlHoverBorder { get; set; }

        // Accent
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color AccentPressed { get; set; }
        public Color AccentSubtle { get; set; }
        public Color AccentForeground { get; set; }

        // Typography
        public Color TextPrimary { get; set; }
        public Color TextSecondary { get; set; }
        public Color TextMuted { get; set; }
        public Color TextDisabled { get; set; }

        // Semantic status
        public Color Success { get; set; }
        public Color SuccessBackground { get; set; }
        public Color Warning { get; set; }
        public Color WarningBackground { get; set; }
        public Color Danger { get; set; }
        public Color DangerHover { get; set; }
        public Color DangerPressed { get; set; }
        public Color DangerBackground { get; set; }
        public Color DangerForeground { get; set; }

        // Navigation
        public Color NavItemHover { get; set; }
        public Color NavItemSelected { get; set; }
        public Color NavIndicator { get; set; }

        // DataGrid & lists
        public Color GridHeaderBackground { get; set; }
        public Color GridRowBackground { get; set; }
        public Color GridAltRowBackground { get; set; }
        public Color GridRowHover { get; set; }
        public Color GridRowSelected { get; set; }
        public Color GridLine { get; set; }

        // Scrollbars
        public Color ScrollTrack { get; set; }
        public Color ScrollThumb { get; set; }
        public Color ScrollThumbHover { get; set; }

        /// <summary>
        /// Parses a hex color string (#RRGGBB or #AARRGGBB) into a WPF <see cref="Color"/>.
        /// </summary>
        public static Color Parse(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
                throw new ArgumentException("Hex color cannot be empty.", nameof(hex));

            var parsed = ColorConverter.ConvertFromString(hex.Trim());
            if (!(parsed is Color))
                throw new FormatException("Invalid color value: " + hex);

            return (Color)parsed;
        }

        /// <summary>
        /// Applies all palette tokens into the target <see cref="ResourceDictionary"/> using frozen brushes.
        /// </summary>
        public void PopulateResources(ResourceDictionary target)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));

            SetBrush(target, ThemeKeys.WindowBackgroundBrush, WindowBackground);
            SetBrush(target, ThemeKeys.SidebarBackgroundBrush, SidebarBackground);
            SetBrush(target, ThemeKeys.ContentBackgroundBrush, ContentBackground);
            SetBrush(target, ThemeKeys.CardBackgroundBrush, CardBackground);
            SetBrush(target, ThemeKeys.CardAltBackgroundBrush, CardAltBackground);

            SetBrush(target, ThemeKeys.ControlBackgroundBrush, ControlBackground);
            SetBrush(target, ThemeKeys.ControlHoverBrush, ControlHover);
            SetBrush(target, ThemeKeys.ControlPressedBrush, ControlPressed);
            SetBrush(target, ThemeKeys.ControlDisabledBrush, ControlDisabled);
            SetBrush(target, ThemeKeys.InputBackgroundBrush, InputBackground);
            SetBrush(target, ThemeKeys.InputFocusBackgroundBrush, InputFocusBackground);

            SetBrush(target, ThemeKeys.BorderBrush, Border);
            SetBrush(target, ThemeKeys.SubtleBorderBrush, SubtleBorder);
            SetBrush(target, ThemeKeys.ControlBorderBrush, ControlBorder);
            SetBrush(target, ThemeKeys.ControlHoverBorderBrush, ControlHoverBorder);

            SetBrush(target, ThemeKeys.AccentBrush, Accent);
            SetBrush(target, ThemeKeys.AccentHoverBrush, AccentHover);
            SetBrush(target, ThemeKeys.AccentPressedBrush, AccentPressed);
            SetBrush(target, ThemeKeys.AccentSubtleBrush, AccentSubtle);
            SetBrush(target, ThemeKeys.AccentForegroundBrush, AccentForeground);

            SetBrush(target, ThemeKeys.TextPrimaryBrush, TextPrimary);
            SetBrush(target, ThemeKeys.TextSecondaryBrush, TextSecondary);
            SetBrush(target, ThemeKeys.TextMutedBrush, TextMuted);
            SetBrush(target, ThemeKeys.TextDisabledBrush, TextDisabled);

            SetBrush(target, ThemeKeys.SuccessBrush, Success);
            SetBrush(target, ThemeKeys.SuccessBackgroundBrush, SuccessBackground);
            SetBrush(target, ThemeKeys.WarningBrush, Warning);
            SetBrush(target, ThemeKeys.WarningBackgroundBrush, WarningBackground);
            SetBrush(target, ThemeKeys.DangerBrush, Danger);
            SetBrush(target, ThemeKeys.DangerHoverBrush, DangerHover);
            SetBrush(target, ThemeKeys.DangerPressedBrush, DangerPressed);
            SetBrush(target, ThemeKeys.DangerBackgroundBrush, DangerBackground);
            SetBrush(target, ThemeKeys.DangerForegroundBrush, DangerForeground);

            SetBrush(target, ThemeKeys.NavItemHoverBrush, NavItemHover);
            SetBrush(target, ThemeKeys.NavItemSelectedBrush, NavItemSelected);
            SetBrush(target, ThemeKeys.NavIndicatorBrush, NavIndicator);

            SetBrush(target, ThemeKeys.GridHeaderBackgroundBrush, GridHeaderBackground);
            SetBrush(target, ThemeKeys.GridRowBackgroundBrush, GridRowBackground);
            SetBrush(target, ThemeKeys.GridAltRowBackgroundBrush, GridAltRowBackground);
            SetBrush(target, ThemeKeys.GridRowHoverBrush, GridRowHover);
            SetBrush(target, ThemeKeys.GridRowSelectedBrush, GridRowSelected);
            SetBrush(target, ThemeKeys.GridLineBrush, GridLine);

            SetBrush(target, ThemeKeys.ScrollTrackBrush, ScrollTrack);
            SetBrush(target, ThemeKeys.ScrollThumbBrush, ScrollThumb);
            SetBrush(target, ThemeKeys.ScrollThumbHoverBrush, ScrollThumbHover);
        }

        private static void SetBrush(ResourceDictionary target, string key, Color color)
        {
            var brush = new SolidColorBrush(color);
            if (brush.CanFreeze)
                brush.Freeze();
            target[key] = brush;
        }
    }
}

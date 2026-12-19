namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Built-in Fluent themes modeled after Streamer.bot 1.0+ (WPF-UI Dark and Light).
    /// </summary>
    public static class BuiltInThemes
    {
        public const string AutoId = "auto";
        public const string DarkId = "dark";
        public const string LightId = "light";

        public static readonly IThemeProvider StreamerBotDark = new CustomThemeProvider(
            DarkId,
            "Streamer.bot Dark",
            true,
            new ThemePalette
            {
                WindowBackground = ThemePalette.Parse("#1B1B1F"),
                SidebarBackground = ThemePalette.Parse("#202025"),
                ContentBackground = ThemePalette.Parse("#1C1C21"),
                CardBackground = ThemePalette.Parse("#26262C"),
                CardAltBackground = ThemePalette.Parse("#2B2B32"),

                ControlBackground = ThemePalette.Parse("#2E2E36"),
                ControlHover = ThemePalette.Parse("#373741"),
                ControlPressed = ThemePalette.Parse("#27272E"),
                ControlDisabled = ThemePalette.Parse("#24242A"),
                InputBackground = ThemePalette.Parse("#1E1E24"),
                InputFocusBackground = ThemePalette.Parse("#19191F"),

                Border = ThemePalette.Parse("#383842"),
                SubtleBorder = ThemePalette.Parse("#2D2D35"),
                ControlBorder = ThemePalette.Parse("#41414D"),
                ControlHoverBorder = ThemePalette.Parse("#545464"),

                Accent = ThemePalette.Parse("#4C8BF5"),
                AccentHover = ThemePalette.Parse("#5E99F8"),
                AccentPressed = ThemePalette.Parse("#3B78E0"),
                AccentSubtle = ThemePalette.Parse("#243450"),
                AccentForeground = ThemePalette.Parse("#FFFFFF"),

                TextPrimary = ThemePalette.Parse("#F3F3F6"),
                TextSecondary = ThemePalette.Parse("#B2B2BE"),
                TextMuted = ThemePalette.Parse("#848494"),
                TextDisabled = ThemePalette.Parse("#5F5F6E"),

                Success = ThemePalette.Parse("#4ADE80"),
                SuccessBackground = ThemePalette.Parse("#173324"),
                Warning = ThemePalette.Parse("#FBBF24"),
                WarningBackground = ThemePalette.Parse("#382C14"),
                Danger = ThemePalette.Parse("#E5484D"),
                DangerHover = ThemePalette.Parse("#F25C61"),
                DangerPressed = ThemePalette.Parse("#C9363B"),
                DangerBackground = ThemePalette.Parse("#3B1B20"),
                DangerForeground = ThemePalette.Parse("#FFFFFF"),

                NavItemHover = ThemePalette.Parse("#2A2A32"),
                NavItemSelected = ThemePalette.Parse("#2E313D"),
                NavIndicator = ThemePalette.Parse("#60A5FA"),

                GridHeaderBackground = ThemePalette.Parse("#24242B"),
                GridRowBackground = ThemePalette.Parse("#202026"),
                GridAltRowBackground = ThemePalette.Parse("#24242B"),
                GridRowHover = ThemePalette.Parse("#2D2F3A"),
                GridRowSelected = ThemePalette.Parse("#253957"),
                GridLine = ThemePalette.Parse("#2F2F38"),

                ScrollTrack = ThemePalette.Parse("#1C1C21"),
                ScrollThumb = ThemePalette.Parse("#464654"),
                ScrollThumbHover = ThemePalette.Parse("#5C5C6E")
            });

        public static readonly IThemeProvider StreamerBotLight = new CustomThemeProvider(
            LightId,
            "Streamer.bot Light",
            false,
            new ThemePalette
            {
                WindowBackground = ThemePalette.Parse("#F3F3F7"),
                SidebarBackground = ThemePalette.Parse("#ECECF1"),
                ContentBackground = ThemePalette.Parse("#F7F7FA"),
                CardBackground = ThemePalette.Parse("#FFFFFF"),
                CardAltBackground = ThemePalette.Parse("#F4F4F8"),

                ControlBackground = ThemePalette.Parse("#FFFFFF"),
                ControlHover = ThemePalette.Parse("#F0F1F6"),
                ControlPressed = ThemePalette.Parse("#E4E6EE"),
                ControlDisabled = ThemePalette.Parse("#F1F1F5"),
                InputBackground = ThemePalette.Parse("#FFFFFF"),
                InputFocusBackground = ThemePalette.Parse("#FFFFFF"),

                Border = ThemePalette.Parse("#DCDCE4"),
                SubtleBorder = ThemePalette.Parse("#E8E8EE"),
                ControlBorder = ThemePalette.Parse("#CFCFD9"),
                ControlHoverBorder = ThemePalette.Parse("#B4B4C4"),

                Accent = ThemePalette.Parse("#2563EB"),
                AccentHover = ThemePalette.Parse("#1D4ED8"),
                AccentPressed = ThemePalette.Parse("#1E40AF"),
                AccentSubtle = ThemePalette.Parse("#DBEAFE"),
                AccentForeground = ThemePalette.Parse("#FFFFFF"),

                TextPrimary = ThemePalette.Parse("#18181D"),
                TextSecondary = ThemePalette.Parse("#4E4E5A"),
                TextMuted = ThemePalette.Parse("#71717F"),
                TextDisabled = ThemePalette.Parse("#A1A1AE"),

                Success = ThemePalette.Parse("#15803D"),
                SuccessBackground = ThemePalette.Parse("#DCFCE7"),
                Warning = ThemePalette.Parse("#B45309"),
                WarningBackground = ThemePalette.Parse("#FEF3C7"),
                Danger = ThemePalette.Parse("#DC2626"),
                DangerHover = ThemePalette.Parse("#B91C1C"),
                DangerPressed = ThemePalette.Parse("#991B1B"),
                DangerBackground = ThemePalette.Parse("#FEE2E2"),
                DangerForeground = ThemePalette.Parse("#FFFFFF"),

                NavItemHover = ThemePalette.Parse("#E2E3EC"),
                NavItemSelected = ThemePalette.Parse("#DCE4F7"),
                NavIndicator = ThemePalette.Parse("#2563EB"),

                GridHeaderBackground = ThemePalette.Parse("#F1F1F6"),
                GridRowBackground = ThemePalette.Parse("#FFFFFF"),
                GridAltRowBackground = ThemePalette.Parse("#F9F9FC"),
                GridRowHover = ThemePalette.Parse("#EEF2FF"),
                GridRowSelected = ThemePalette.Parse("#DBEAFE"),
                GridLine = ThemePalette.Parse("#E6E6EE"),

                ScrollTrack = ThemePalette.Parse("#F2F2F6"),
                ScrollThumb = ThemePalette.Parse("#C4C4D0"),
                ScrollThumbHover = ThemePalette.Parse("#A4A4B6")
            });
    }
}

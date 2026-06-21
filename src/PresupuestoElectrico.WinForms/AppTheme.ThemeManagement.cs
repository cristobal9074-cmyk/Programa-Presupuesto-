using System.Drawing;

namespace PresupuestoElectrico;

public static partial class AppTheme
{
    public static void ApplyLightAccent(
        Color? navy = null,
        Color? blue = null,
        Color? background = null,
        Color? accent = null)
    {
        SetTheme(CreateLightPalette(navy, blue, background, accent));
    }

    public static void ApplyDarkMode()
    {
        SetTheme(CreateDarkPalette());
    }

    public static void ApplyCorporateTheme(CorporateThemePreferences? theme)
    {
        if (theme == null || !theme.Enabled)
        {
            ApplyDefaultTheme();
            return;
        }

        Color navy       = ParseHexColor(theme.PrimaryHex,    Color.FromArgb(0x0C, 0x3B, 0x5E));
        Color accent     = ParseHexColor(theme.AccentHex,     Color.FromArgb(0x0F, 0x6C, 0xBD));
        Color background = ParseHexColor(theme.BackgroundHex, Color.FromArgb(0xF7, 0xF9, 0xFC));
        ApplyLightAccent(navy, accent, background, accent);
    }

    public static void ApplyDefaultTheme()
    {
        ApplyLightAccent();
    }

    private static void SetTheme(ThemePalette palette)
    {
        lock (ThemeLock)
        {
            currentTheme = palette;
        }
    }

    private static ThemePalette CreateLightPalette(
        Color? navy = null,
        Color? blue = null,
        Color? background = null,
        Color? accent = null)
    {
        Color resolvedNavy  = navy       ?? Color.FromArgb(0x0E, 0x1B, 0x2C);
        Color resolvedBlue  = blue       ?? Color.FromArgb(0x25, 0x63, 0xEB);
        Color resolvedBg    = background ?? Color.FromArgb(0xF3, 0xF5, 0xF8);
        Color resolvedAccent= accent     ?? Color.FromArgb(0x25, 0x63, 0xEB);
        Color sidebarDark   = Color.FromArgb(0x0E, 0x1B, 0x2C);
        Color amber         = Color.FromArgb(0xD9, 0x77, 0x06);
        Color border        = Color.FromArgb(0xE4, 0xE8, 0xEF);

        return new ThemePalette(
            IsDarkMode:   false,
            Navy:         resolvedNavy,
            NavyDark:     Color.FromArgb(0x0B, 0x17, 0x26),
            Blue:         resolvedBlue,
            LightBlue:    Mix(resolvedBlue, Color.White, 0.90F),
            Bg:           resolvedBg,
            Panel:        Color.FromArgb(0xFF, 0xFF, 0xFF),
            PanelSoft:    Color.FromArgb(0xF7, 0xF9, 0xFC),
            Border:       border,
            BorderSoft:   Color.FromArgb(0xED, 0xF0, 0xF5),
            TextDark:     Color.FromArgb(0x16, 0x22, 0x35),
            Muted:        Color.FromArgb(0x66, 0x75, 0x8A),
            Amber:        amber,
            Green:        Color.FromArgb(0x05, 0x96, 0x69),
            Red:          Color.FromArgb(0xDC, 0x26, 0x26),
            SidebarDark:  sidebarDark,
            SidebarHover: Color.FromArgb(0x14, 0x26, 0x3C),
            SidebarActive:Color.FromArgb(0x1C, 0x32, 0x4C),
            SidebarAccent:resolvedAccent,
            SidebarText:  Color.FromArgb(0x8A, 0xAA, 0xBE));
    }

    private static ThemePalette CreateDarkPalette()
    {
        return new ThemePalette(
            IsDarkMode:   true,
            Navy:         Color.FromArgb(226, 232, 240),
            NavyDark:     Color.FromArgb(2, 6, 23),
            Blue:         Color.FromArgb(0x47, 0x9E, 0xF5),
            LightBlue:    Color.FromArgb(30, 58, 96),
            Bg:           Color.FromArgb(15, 23, 42),
            Panel:        Color.FromArgb(17, 24, 39),
            PanelSoft:    Color.FromArgb(31, 41, 55),
            Border:       Color.FromArgb(71, 85, 105),
            BorderSoft:   Color.FromArgb(51, 65, 85),
            TextDark:     Color.FromArgb(248, 250, 252),
            Muted:        Color.FromArgb(203, 213, 225),
            Amber:        Color.FromArgb(251, 191, 36),
            Green:        Color.FromArgb(52, 211, 153),
            Red:          Color.FromArgb(248, 113, 113),
            SidebarDark:  Color.FromArgb(15, 23, 42),
            SidebarHover: Color.FromArgb(30, 41, 59),
            SidebarActive:Color.FromArgb(30, 64, 113),
            SidebarAccent:Color.FromArgb(125, 211, 252),
            SidebarText:  Color.FromArgb(226, 232, 240));
    }
}

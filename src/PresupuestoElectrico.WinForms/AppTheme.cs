using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public static partial class AppTheme
{
    public sealed record ThemePalette(
        bool IsDarkMode,
        Color Navy,
        Color NavyDark,
        Color Blue,
        Color LightBlue,
        Color Bg,
        Color Panel,
        Color PanelSoft,
        Color Border,
        Color BorderSoft,
        Color TextDark,
        Color Muted,
        Color Amber,
        Color Green,
        Color Red,
        Color SidebarDark,
        Color SidebarHover,
        Color SidebarActive,
        Color SidebarAccent,
        Color SidebarText);

    private static readonly object ThemeLock = new();
    private static ThemePalette currentTheme = CreateLightPalette();

    public static ThemePalette CurrentTheme
    {
        get { lock (ThemeLock) return currentTheme; }
    }

    public static Color Navy       => CurrentTheme.Navy;
    public static Color NavyDark   => CurrentTheme.NavyDark;
    public static Color Blue       => CurrentTheme.Blue;
    public static Color LightBlue  => CurrentTheme.LightBlue;
    public static Color Bg         => CurrentTheme.Bg;
    public static Color BgAlt      => CurrentTheme.PanelSoft;
    public static Color Panel      => CurrentTheme.Panel;
    public static Color PanelSoft  => CurrentTheme.PanelSoft;
    public static Color Border     => CurrentTheme.Border;
    public static Color BorderSoft => CurrentTheme.BorderSoft;
    public static Color TextDark   => CurrentTheme.TextDark;
    public static Color Muted      => CurrentTheme.Muted;
    public static Color Amber      => CurrentTheme.Amber;
    public static Color Orange     => CurrentTheme.Amber;
    public static Color Primary    => CurrentTheme.Navy;
    public static Color Mid        => CurrentTheme.Blue;
    public static Color Accent     => CurrentTheme.SidebarAccent;
    public static Color Green      => CurrentTheme.Green;
    public static Color Red        => CurrentTheme.Red;
    public static Color SidebarDark   => CurrentTheme.SidebarDark;
    public static Color SidebarHover  => CurrentTheme.SidebarHover;
    public static Color SidebarActive => CurrentTheme.SidebarActive;
    public static Color SidebarAccent => CurrentTheme.SidebarAccent;
    public static Color SidebarText   => CurrentTheme.SidebarText;
    public static bool  IsDarkMode    => CurrentTheme.IsDarkMode;

    public static Color GridAlt        => IsDarkMode ? Color.FromArgb(24, 34, 52)   : Color.FromArgb(242, 247, 253);
    public static Color GridHover      => IsDarkMode ? Color.FromArgb(30, 50, 78)   : Color.FromArgb(222, 237, 255);
    public static Color GridHeaderSoft => IsDarkMode ? Color.FromArgb(31, 41, 55)   : Color.FromArgb(232, 238, 247);
    public static Color InfoSoft       => IsDarkMode ? Color.FromArgb(24, 46, 77)   : Color.FromArgb(235, 241, 255);
    public static Color SuccessSoft    => IsDarkMode ? Color.FromArgb(15, 67, 51)   : Color.FromArgb(236, 253, 245);
    public static Color WarningSoft    => IsDarkMode ? Color.FromArgb(77, 54, 18)   : Color.FromArgb(255, 251, 235);
    public static Color ErrorSoft      => IsDarkMode ? Color.FromArgb(77, 31, 38)   : Color.FromArgb(254, 242, 242);
    public static Color DisabledSurface=> IsDarkMode ? Color.FromArgb(31, 41, 55)   : Color.FromArgb(239, 244, 249);
    public static Color SuccessFg      => IsDarkMode ? Green : Color.FromArgb(10, 80, 46);
    public static Color WarningFg      => IsDarkMode ? Amber : Color.FromArgb(135, 92, 12);
    public static Color ErrorFg        => IsDarkMode ? Red   : Color.FromArgb(160, 30, 30);
    public static Color InfoFg         => IsDarkMode ? Blue  : Color.FromArgb(20, 70, 160);
    public static Color OnPrimary      => Color.White;
    public static Color GridLine       => IsDarkMode ? Border : Color.FromArgb(218, 225, 235);
    public static Color GridSelection  => IsDarkMode ? Color.FromArgb(38, 66, 105) : Color.FromArgb(209, 231, 255);
    public static Color InkSecondary   => IsDarkMode ? Color.FromArgb(148, 163, 184) : Color.FromArgb(110, 124, 145);
    public static Color InkSubtle      => IsDarkMode ? Color.FromArgb(100, 116, 139) : Color.FromArgb(51, 65, 85);

    public static class Surfaces
    {
        public static Color Page => Bg;
        public static Color Card => Panel;
        public static Color CardSoft => PanelSoft;
        public static Color Line => Border;
        public static Color SoftBorder => BorderSoft;
        public static Color Ink => TextDark;
        public static Color InkMuted => Muted;
        public static Color ChipFill => IsDarkMode ? PanelSoft : Color.FromArgb(248, 250, 252);
        public static Color ChipBorder => IsDarkMode ? Border : Color.FromArgb(228, 232, 239);
        public static Color RibbonIcon => IsDarkMode ? Color.FromArgb(203, 213, 225) : Color.FromArgb(40, 52, 70);
        public static Color RibbonSeparator => IsDarkMode ? Border : Color.FromArgb(210, 221, 236);
        public static Color BrandGradientStart => Blue;
        public static Color BrandGradientEnd => NavyDark;
        public static Color TitleBarDivider => Color.FromArgb(40, SidebarAccent);
        public static Color TitleBarClose => Color.FromArgb(232, 17, 35);
        public static Color KpiOnPrimaryMuted => Color.FromArgb(178, 199, 224);
        public static Color KpiPrimaryGradientTop => Color.FromArgb(28, 75, 132);
        public static Color KpiPrimaryBorder => Color.FromArgb(95, 190, 220, 255);
        public static Color KpiNeutralTop => Color.FromArgb(246, Panel);
        public static Color KpiNeutralBorder => Color.FromArgb(155, Border);

        public static Color KpiShadow(bool primary)
            => primary ? Color.FromArgb(42, 0, 18, 45) : Color.FromArgb(24, 16, 30, 55);

        public static Color KpiSheen(bool primary)
            => WithAlpha(OnPrimary, primary ? 22 : 45);

        public static Color KpiSparkFill(bool primary, Color accent)
            => primary ? WithAlpha(OnPrimary, 32) : WithAlpha(accent, 22);
    }

    public sealed record StateColors(Color Background, Color Foreground, Color Border);

    public static class State
    {
        public static StateColors Success => new(SuccessSoft, SuccessFg, Green);
        public static StateColors Warning => new(WarningSoft, WarningFg, Amber);
        public static StateColors Error   => new(ErrorSoft, ErrorFg, Red);
        public static StateColors Info    => new(InfoSoft, InfoFg, Blue);
        public static StateColors Neutral => new(DisabledSurface, Muted, Border);
    }

    public static class Controls
    {
        public static int PreferredButtonWidth(
            string? text,
            Font? font = null,
            int minWidth = 72,
            int maxWidth = 320,
            int horizontalPadding = SpaceMD,
            string? iconGlyph = null,
            Control? dpiOwner = null)
        {
            font ??= Fonts.Body(FontStyle.Bold);
            int iconSpace = string.IsNullOrEmpty(iconGlyph) ? 0 : Scale(31, dpiOwner);
            int measured = string.IsNullOrWhiteSpace(text) ? 0 : TextRenderer.MeasureText(text, font).Width;
            int w = measured + Scale(horizontalPadding * 2, dpiOwner) + iconSpace;
            return Math.Max(Scale(minWidth, dpiOwner), Math.Min(Scale(maxWidth, dpiOwner), w));
        }

        public static int PreferredChipWidth(
            string label,
            string value,
            Font? labelFont = null,
            Font? valueFont = null,
            int minWidth = 72,
            int padding = 14,
            Control? dpiOwner = null)
        {
            labelFont ??= Fonts.Micro(FontStyle.Bold);
            valueFont ??= Fonts.Table(FontStyle.Bold);
            int textW = Math.Max(
                TextRenderer.MeasureText(label, labelFont).Width,
                TextRenderer.MeasureText(value, valueFont).Width);
            return Math.Max(Scale(minWidth, dpiOwner), textW + Scale(padding, dpiOwner));
        }
    }

    public const int SpaceXS = 4;
    public const int SpaceSM = 8;
    public const int SpaceMD = 16;
    public const int SpaceLG = 24;
    public const int SpaceXL = 32;

    public const float FontMicro = 8.0F;
    public const float FontTable = 9.5F;
    public const float FontMuted = 10.0F;
    public const float FontBody  = 11.0F;
    public const float FontTitle = 14.0F;

    // Tokens de color Qubi exactos para badges y estados
    public static class Qubi
    {
        public static Color HeaderTop    => Color.FromArgb(0x0E, 0x1B, 0x2C);
        public static Color HeaderBot    => Color.FromArgb(0x0B, 0x17, 0x26);
        public static Color NavBg        => Color.FromArgb(0x0E, 0x1B, 0x2C);
        public static Color Blue         => Color.FromArgb(0x25, 0x63, 0xEB);
        public static Color BlueHover    => Color.FromArgb(0x1D, 0x4E, 0xD8);
        public static Color NavText      => Color.FromArgb(0xAE, 0xBE, 0xD0);
        public static Color OnPrimary    => Color.White;
        public static Color SaveGreen    => Color.FromArgb(0x40, 0xC7, 0x7D);
        public static Color Canvas       => Color.FromArgb(0xF3, 0xF5, 0xF8);
        public static Color CardBg       => Color.White;
        public static Color ContextBorder=> Color.FromArgb(0xDF, 0xE5, 0xEE);
        public static Color PageTitle    => Color.FromArgb(0x0E, 0x1B, 0x2C);
        public static Color BodyText     => Color.FromArgb(0x31, 0x46, 0x5E);
        public static Color MutedText    => Color.FromArgb(0x66, 0x75, 0x8A);
        public static Color SuccessBg    => Color.FromArgb(0xEC, 0xFD, 0xF5);
        public static Color SuccessText  => Color.FromArgb(0x05, 0x96, 0x69);
        public static Color WarningBg    => Color.FromArgb(0xFF, 0xFB, 0xEB);
        public static Color WarningText  => Color.FromArgb(0xD9, 0x77, 0x06);
        public static Color ErrorBg      => Color.FromArgb(0xFE, 0xF2, 0xF2);
        public static Color ErrorText    => Color.FromArgb(0xDC, 0x26, 0x26);
        public static Color InfoBg       => Color.FromArgb(0xEB, 0xF1, 0xFF);
        public static Color InfoText     => Color.FromArgb(0x1A, 0x4E, 0xD8);
        public static Color Description  => Color.FromArgb(0x1E, 0x30, 0x50);
        public static Color CodeText     => Color.FromArgb(0x8A, 0x9C, 0xB5);
    }

    public static class Spacing
    {
        public const int None = 0;
        public const int Xxs = SpaceXS;
        public const int Xs  = SpaceXS;
        public const int Sm  = SpaceSM;
        public const int Md  = SpaceMD;
        public const int Lg  = SpaceLG;
        public const int Xl  = SpaceXL;
        public const int Xxl = SpaceXL;
        public const int Xxxl = SpaceXL;
        public const int Page = SpaceXL;
    }

    public static class Radius
    {
        public const int Sm   = 6;
        public const int Md   = 9;
        public const int Lg   = 14;
        public const int Xl   = 18;
        public const int Pill = 999;
    }

    public static class Metrics
    {
        public const int TitleBarHeight       = 28;
        public const int NavigationBarHeight  = 30;
        public const int PageHeaderHeight     = 40;
        public const int ToolbarHeight        = 0;
        public const int StatusBarHeight      = 34;
        public const int ButtonHeight         = 36;
        public const int InputHeight          = 36;
        public const int MultilineInputHeight = 78;
        public const int GridRowHeight        = 34;
        public const int GridHeaderHeight     = 38;
        public const int SidebarCompactWidth  = 44;
        public const int SidebarWidth         = 220;
        public const int SidebarButtonHeight  = 44;
        public const int CardMinHeight        = 128;
        public const int ChipHeight           = 36;
        public const int NavTabHeight         = 32;
        public const int RibbonButtonHeight   = 30;
        public const int TitleBarButtonWidth  = 40;
    }

    public static Padding Pad(int all) => new(all);
    public static Padding Pad(int horizontal, int vertical) => new(horizontal, vertical, horizontal, vertical);
    public static Padding Pad(int left, int top, int right, int bottom) => new(left, top, right, bottom);

    public static Padding PadXS => Pad(SpaceXS);
    public static Padding PadSM => Pad(SpaceSM);
    public static Padding PadMD => Pad(SpaceMD);
    public static Padding PadLG => Pad(SpaceLG);
    public static Padding PadXL => Pad(SpaceXL);

    public static Padding InsetSm => Pad(SpaceSM);
    public static Padding InsetMd => Pad(SpaceMD);
    public static Padding InsetLg => Pad(SpaceLG);
    public static Padding InsetXl => Pad(SpaceXL);
    public static Padding PagePadding => Pad(SpaceXL, SpaceLG, SpaceXL, SpaceLG);

    public static Color WithAlpha(Color color, int alpha)
        => Color.FromArgb(alpha, color.R, color.G, color.B);

    public static Color Darken(Color color, float amount)
    {
        amount = Math.Clamp(amount, 0F, 1F);
        return Color.FromArgb(
            color.A,
            Math.Max(0, (int)(color.R * (1F - amount))),
            Math.Max(0, (int)(color.G * (1F - amount))),
            Math.Max(0, (int)(color.B * (1F - amount))));
    }

    public static Color ParseHexColor(string? value, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        string hex = value.Trim().TrimStart('#');
        if (hex.Length == 3)
            hex = string.Concat(hex.Select(c => new string(c, 2)));
        if (hex.Length != 6) return fallback;
        try
        {
            int r = Convert.ToInt32(hex.Substring(0, 2), 16);
            int g = Convert.ToInt32(hex.Substring(2, 2), 16);
            int b = Convert.ToInt32(hex.Substring(4, 2), 16);
            return Color.FromArgb(r, g, b);
        }
        catch
        {
            return fallback;
        }
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static int Scale(int value, Control? control = null)
    {
        int dpi = 96;
        try
        {
            if (control != null && !control.IsDisposed) dpi = control.DeviceDpi;
        }
        catch
        {
            dpi = 96;
        }

        return Math.Max(1, (int)Math.Round(value * dpi / 96.0));
    }

    public static Size Scale(Size size, Control? control = null) => new(Scale(size.Width, control), Scale(size.Height, control));

    private static Color Mix(Color foreground, Color background, float backgroundAmount)
    {
        backgroundAmount = Math.Clamp(backgroundAmount, 0F, 1F);
        float foregroundAmount = 1F - backgroundAmount;
        return Color.FromArgb(
            (int)(foreground.R * foregroundAmount + background.R * backgroundAmount),
            (int)(foreground.G * foregroundAmount + background.G * backgroundAmount),
            (int)(foreground.B * foregroundAmount + background.B * backgroundAmount));
    }
}

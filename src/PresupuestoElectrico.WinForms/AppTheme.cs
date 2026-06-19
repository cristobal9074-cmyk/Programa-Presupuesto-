using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Design system centralizado de la aplicación.
/// Hist. consolida colores, tipografía, espaciado, radios y métricas para evitar
/// medidas ad-hoc dentro de los formularios.
/// </summary>
public static class AppTheme
{
    /// <summary>
    /// Snapshot inmutable del tema visual. Hist. elimina colores estáticos mutables:
    /// cambiar de tema reemplaza el record completo, evitando estados parciales entre light/dark.
    /// </summary>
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
        get
        {
            lock (ThemeLock) return currentTheme;
        }
    }

    public static Color Navy => CurrentTheme.Navy;
    public static Color NavyDark => CurrentTheme.NavyDark;
    public static Color Blue => CurrentTheme.Blue;
    public static Color LightBlue => CurrentTheme.LightBlue;
    public static Color Bg => CurrentTheme.Bg;
    // Fondo alternativo suave para paneles/listas. Mantener como alias estable para código UI nuevo.
    public static Color BgAlt => CurrentTheme.PanelSoft;
    public static Color Panel => CurrentTheme.Panel;
    public static Color PanelSoft => CurrentTheme.PanelSoft;
    public static Color Border => CurrentTheme.Border;
    public static Color BorderSoft => CurrentTheme.BorderSoft;
    public static Color TextDark => CurrentTheme.TextDark;
    public static Color Muted => CurrentTheme.Muted;

    // Color corporativo para advertencias. Orange queda como alias legacy para no romper código existente,
    // pero visualmente apunta al nuevo Amber menos saturado.
    public static Color Amber => CurrentTheme.Amber;
    public static Color Orange => CurrentTheme.Amber;

    // Alias semánticos de la paleta monocromática propuesta.
    public static Color Primary => CurrentTheme.Navy;
    public static Color Mid => CurrentTheme.Blue;
    public static Color Accent => CurrentTheme.SidebarAccent;

    public static Color Green => CurrentTheme.Green;
    public static Color Red => CurrentTheme.Red;
    public static Color SidebarDark => CurrentTheme.SidebarDark;
    public static Color SidebarHover => CurrentTheme.SidebarHover;
    public static Color SidebarActive => CurrentTheme.SidebarActive;
    public static Color SidebarAccent => CurrentTheme.SidebarAccent;
    public static Color SidebarText => CurrentTheme.SidebarText;
    public static bool IsDarkMode => CurrentTheme.IsDarkMode;

    // Hist.: tokens semánticos de estado/superficie. Evitan Color.FromArgb(...) repetidos
    // en formularios y conservan contraste correcto en modo claro/oscuro.
    public static Color GridAlt => IsDarkMode ? Color.FromArgb(24, 34, 52) : Color.FromArgb(242, 247, 253);
    public static Color GridHover => IsDarkMode ? Color.FromArgb(30, 50, 78) : Color.FromArgb(222, 237, 255);
    public static Color GridHeaderSoft => IsDarkMode ? Color.FromArgb(31, 41, 55) : Color.FromArgb(232, 238, 247);
    public static Color InfoSoft => IsDarkMode ? Color.FromArgb(24, 46, 77) : Color.FromArgb(230, 240, 255);
    public static Color SuccessSoft => IsDarkMode ? Color.FromArgb(15, 67, 51) : Color.FromArgb(232, 248, 238);
    public static Color WarningSoft => IsDarkMode ? Color.FromArgb(77, 54, 18) : Color.FromArgb(255, 248, 225);
    public static Color ErrorSoft => IsDarkMode ? Color.FromArgb(77, 31, 38) : Color.FromArgb(255, 235, 235);
    public static Color DisabledSurface => IsDarkMode ? Color.FromArgb(31, 41, 55) : Color.FromArgb(239, 244, 249);

    // Tokens de texto semántico: contraste garantizado sobre los *Soft correspondientes.
    // En dark mode usan el color vivo (legible sobre fondo oscuro); en light, variante más oscura.
    public static Color SuccessFg => IsDarkMode ? Green : Color.FromArgb(10, 80, 46);
    public static Color WarningFg => IsDarkMode ? Amber : Color.FromArgb(135, 92, 12);
    public static Color ErrorFg   => IsDarkMode ? Red   : Color.FromArgb(160, 30, 30);
    public static Color InfoFg    => IsDarkMode ? Blue  : Color.FromArgb(20, 70, 160);

    public static Color OnPrimary => Color.White;
    public static Color GridLine => IsDarkMode ? Border : Color.FromArgb(218, 225, 235);
    public static Color GridSelection => IsDarkMode ? Color.FromArgb(38, 66, 105) : Color.FromArgb(209, 231, 255);
    public static Color InkSecondary => IsDarkMode ? Color.FromArgb(148, 163, 184) : Color.FromArgb(110, 124, 145);
    public static Color InkSubtle => IsDarkMode ? Color.FromArgb(100, 116, 139) : Color.FromArgb(51, 65, 85);

    public static class Surfaces
    {
        public static Color Page => Bg;
        public static Color Card => Panel;
        public static Color CardSoft => PanelSoft;
        public static Color Line => Border;
        public static Color SoftBorder => BorderSoft;
        public static Color Ink => TextDark;
        public static Color InkMuted => Muted;
        public static Color ChipFill => IsDarkMode ? PanelSoft : Color.FromArgb(243, 247, 252);
        public static Color ChipBorder => IsDarkMode ? Border : Color.FromArgb(224, 232, 243);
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
        public static StateColors Error => new(ErrorSoft, ErrorFg, Red);
        public static StateColors Info => new(InfoSoft, InfoFg, Blue);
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

    // Espaciado oficial de la app. Todo layout nuevo debe usar estos tokens.
    public const int SpaceXS = 4;
    public const int SpaceSM = 8;
    public const int SpaceMD = 16;
    public const int SpaceLG = 24;
    public const int SpaceXL = 32;

    // Escala tipográfica oficial en puntos WinForms.
    // Hist.: jerarquía legible real para pantallas 96 DPI/Full HD.
    // Se evita la escala comprimida anterior (7pt en grillas) sin volver al exceso
    // de 8/9/11/13/16 px interpretados incorrectamente como puntos.
    public const float FontMicro = 8.0F;
    public const float FontTable = 9.5F;
    public const float FontMuted = 10.0F;
    public const float FontBody = 11.0F;
    public const float FontTitle = 14.0F;

    public static class Spacing
    {
        public const int None = 0;
        public const int Xxs = SpaceXS;
        public const int Xs = SpaceXS;
        public const int Sm = SpaceSM;
        public const int Md = SpaceMD;
        public const int Lg = SpaceLG;
        public const int Xl = SpaceXL;
        public const int Xxl = SpaceXL;
        public const int Xxxl = SpaceXL;
        public const int Page = SpaceXL;
    }

    public static class Radius
    {
        // Hist. Fluent: radios oficiales del design system de Microsoft
        // (4px controles, 8px cards, 12-16px superficies grandes).
        public const int Sm = 4;
        public const int Md = 8;
        public const int Lg = 12;
        public const int Xl = 16;
        public const int Pill = 999;
    }

    public static class Metrics
    {
        public const int TitleBarHeight = 28;
        public const int NavigationBarHeight = 56;
        public const int PageHeaderHeight = 0;
        public const int ToolbarHeight = 0;
        public const int StatusBarHeight = 34;
        public const int ButtonHeight = 36;
        public const int InputHeight = 36;
        public const int MultilineInputHeight = 78;
        public const int GridRowHeight = 34;
        public const int GridHeaderHeight = 38;
        public const int SidebarCompactWidth = 44;
        public const int SidebarWidth = 220;
        public const int SidebarButtonHeight = 44;
        public const int CardMinHeight = 128;
        public const int ChipHeight = 36;
        public const int NavTabHeight = 32;
        public const int RibbonButtonHeight = 30;
        public const int TitleBarButtonWidth = 40;
    }

    public static class Fonts
    {
        public const string Family = "Segoe UI";
        public const string IconFamily = "Segoe MDL2 Assets";
        public const string EmojiFamily = "Segoe UI Emoji";
        public const string MonospaceFamily = "Consolas";

        private static readonly object CacheLifecycleLock = new();
        private static ConcurrentDictionary<string, Lazy<Font>> Cache = CreateCache();

        private static ConcurrentDictionary<string, Lazy<Font>> CreateCache()
            => new(StringComparer.OrdinalIgnoreCase);

        // Texto Segoe UI: 5 tokens únicos. Los nombres legacy quedan como alias
        // para no romper formularios existentes, pero todos apuntan a esta escala.
        public static Font Micro(FontStyle style = FontStyle.Regular) => Cached(Family, FontMicro, style);
        public static Font Table(FontStyle style = FontStyle.Regular) => Cached(Family, FontTable, style);
        public static Font Caption(FontStyle style = FontStyle.Regular) => Table(style);
        public static Font MutedText(FontStyle style = FontStyle.Regular) => Cached(Family, FontMuted, style);
        public static Font BodySmall(FontStyle style = FontStyle.Regular) => MutedText(style);
        public static Font Body(FontStyle style = FontStyle.Regular) => Cached(Family, FontBody, style);
        public static Font BodyStrong(FontStyle style = FontStyle.Bold) => Body(style);
        public static Font Subtitle(FontStyle style = FontStyle.Regular) => Body(style);
        public static Font TitleSmall(FontStyle style = FontStyle.Bold) => Cached(Family, FontTitle, style);
        public static Font Title(FontStyle style = FontStyle.Bold) => Cached(Family, FontTitle, style);
        public static Font DisplaySmall(FontStyle style = FontStyle.Bold) => Cached(Family, FontTitle, style);
        public static Font Display(FontStyle style = FontStyle.Bold) => Cached(Family, FontTitle, style);

        // Íconos y monospace son familias distintas; mantienen tamaño propio porque no compiten con la escala de texto.
        public static Font Icon(float size = 13F, FontStyle style = FontStyle.Regular) => Cached(IconFamily, size, style);
        public static Font Emoji(float size = 16F, FontStyle style = FontStyle.Bold) => Cached(EmojiFamily, size, style);
        public static Font Monospace(float size = 9F, FontStyle style = FontStyle.Regular) => Cached(MonospaceFamily, size, style);

        public static Font CachedSegoe(float size, FontStyle style = FontStyle.Regular) => FromLegacySize(size, style);

        public static Font Safe(Func<Font> factory, FontStyle fallbackStyle = FontStyle.Regular)
        {
            try
            {
                var font = factory();
                _ = font.Height;
                return new Font(font, font.Style);
            }
            catch
            {
                var fallback = SystemFonts.MessageBoxFont;
                return fallback == null
                    ? new Font(Family, FontBody, fallbackStyle, GraphicsUnit.Point)
                    : new Font(fallback, fallbackStyle);
            }
        }

        // Fuente desechable solo para dibujo temporal con tamaños dinámicos.
        // No asignar a controles. Usar con using var font = AppTheme.Fonts.Segoe(...).
        public static Font Segoe(float size, FontStyle style = FontStyle.Regular) => new(Family, SnapLegacySize(size), style, GraphicsUnit.Point);

        public static Font FromLegacySize(float size, FontStyle style = FontStyle.Regular)
        {
            float snapped = SnapLegacySize(size);
            if (Math.Abs(snapped - FontMicro) < 0.01F) return Micro(style);
            if (Math.Abs(snapped - FontTable) < 0.01F) return Table(style);
            if (Math.Abs(snapped - FontMuted) < 0.01F) return MutedText(style);
            if (Math.Abs(snapped - FontBody) < 0.01F) return Body(style);
            return Title(style);
        }

        private static float SnapLegacySize(float size)
        {
            // Tamaños heredados expresados en puntos. Se reducen a los 5 tokens
            // correctos para que el texto no exceda los altos fijos de WinForms.
            if (size <= 8.4F) return FontMicro;
            if (size <= 9.6F) return FontTable;
            if (size <= 10.6F) return FontMuted;
            if (size <= 12.8F) return FontBody;
            return FontTitle;
        }

        private static Font Cached(string family, float size, FontStyle style)
        {
            float roundedSize = (float)Math.Round(size, 2, MidpointRounding.AwayFromZero);
            string key = $"{family}|{roundedSize:0.##}|{(int)style}";

            // Hist.: caché thread-safe. ConcurrentDictionary evita fallos de enumeración
            // durante el dispose y Lazy garantiza que una misma fuente se construya una sola vez
            // aunque varias tareas la pidan al mismo tiempo.
            Lazy<Font> lazyFont;
            lock (CacheLifecycleLock)
            {
                lazyFont = Cache.GetOrAdd(
                    key,
                    _ => new Lazy<Font>(
                        () => new Font(family, roundedSize, style, GraphicsUnit.Point),
                        LazyThreadSafetyMode.ExecutionAndPublication));
            }

            return lazyFont.Value;
        }

        public static void InvalidateCache()
        {
            // Hist.: las fuentes GDI cacheadas son recursos no administrados.
            // Se intercambia primero el diccionario para que nuevas solicitudes reciban fuentes nuevas
            // y luego se liberan las instancias ya creadas del cache anterior.
            ConcurrentDictionary<string, Lazy<Font>> old;
            lock (CacheLifecycleLock)
            {
                old = Cache;
                Cache = CreateCache();
            }

            foreach (Lazy<Font> lazy in old.Values)
            {
                if (!lazy.IsValueCreated) continue;
                try { lazy.Value.Dispose(); }
                catch { /* GDI Dispose: seguro ignorar */ }
            }
        }

        public static void DisposeCachedFonts() => InvalidateCache();
    }

    public static class GdiResources
    {
        private static readonly ConcurrentDictionary<string, Pen> PenCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<int, SolidBrush> BrushCache = new();

        public static Pen Pen(Color color, float width = 1F)
        {
            string key = $"{color.ToArgb()}|{width:0.##}";
            return PenCache.GetOrAdd(key, _ => new Pen(color, width));
        }

        public static SolidBrush Brush(Color color)
        {
            return BrushCache.GetOrAdd(color.ToArgb(), _ => new SolidBrush(color));
        }

        public static void DisposeCachedResources()
        {
            foreach (var pen in PenCache.Values)
            {
                try { pen.Dispose(); } catch { }
            }
            foreach (var brush in BrushCache.Values)
            {
                try { brush.Dispose(); } catch { }
            }
            PenCache.Clear();
            BrushCache.Clear();
        }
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

    private static readonly HashSet<string> HeaderAcronyms = new(StringComparer.OrdinalIgnoreCase)
    {
        "UF", "CLP", "USD", "IVA", "APU", "HH", "ID", "SKU", "PVC", "EMT", "EPC", "TDA", "TDF", "TG",
        "ML", "GL", "UN", "M2", "M3", "M²", "M³", "N°", "Nº", "M/O"
    };

    /// <summary>
    /// Convierte rótulos visuales heredados en ALL CAPS a estilo sentence-case,
    /// preservando siglas técnicas de presupuesto eléctrico (UF, CLP, APU, M/O, etc.).
    /// No usar para códigos, unidades ni valores de negocio.
    /// </summary>
    public static string ToDisplaySentenceCase(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        string value = text.Trim();
        bool hasLowercase = value.Any(char.IsLower);
        if (hasLowercase) return value;

        string[] words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return value;

        for (int i = 0; i < words.Length; i++)
        {
            string raw = words[i];
            string trimmed = raw.Trim();
            string normalized = trimmed.Trim(':', ';', ',', '.', '(', ')', '[', ']');

            if (HeaderAcronyms.Contains(normalized) || normalized.Contains('/') || normalized.Contains("°") || normalized.Contains("º"))
            {
                words[i] = raw;
                continue;
            }

            string lower = trimmed.ToLowerInvariant();
            words[i] = lower.Length <= 1
                ? lower.ToUpperInvariant()
                : char.ToUpperInvariant(lower[0]) + lower[1..];
        }

        // En sentence case real solo la primera palabra no acrónimo parte con mayúscula.
        for (int i = 1; i < words.Length; i++)
        {
            string normalized = words[i].Trim(':', ';', ',', '.', '(', ')', '[', ']');
            if (HeaderAcronyms.Contains(normalized) || normalized.Contains('/') || normalized.Contains("°") || normalized.Contains("º")) continue;
            words[i] = words[i].ToLowerInvariant();
        }

        return string.Join(" ", words);
    }

    public static void ApplyGridHeaderTypography(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        grid.RowTemplate.Height = Metrics.GridRowHeight;
        grid.ColumnHeadersHeight = Metrics.GridHeaderHeight;
        grid.Font = Fonts.Table();
        grid.DefaultCellStyle.Font = Fonts.Table();
        grid.ColumnHeadersDefaultCellStyle.Font = Fonts.Table(FontStyle.Bold);
        ApplyProfessionalGridTheme(grid);

        foreach (DataGridViewColumn column in grid.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.HeaderText)) continue;
            column.HeaderText = ToDisplaySentenceCase(column.HeaderText);
        }
    }

    public const int FormLabelColumnWidth = 220;
    public const int CompactFormLabelColumnWidth = 205;

    public static int PreferredLabelWidth(string? text, Font? font = null, int minWidth = CompactFormLabelColumnWidth, int maxWidth = 280)
    {
        if (string.IsNullOrWhiteSpace(text)) return minWidth;
        font ??= Fonts.Body(FontStyle.Bold);
        int measured = TextRenderer.MeasureText(text, font).Width + SpaceLG;
        return Math.Max(minWidth, Math.Min(maxWidth, measured));
    }

    public static void ApplyDesignSystem(Control root)
    {
        if (root == null || root.IsDisposed) return;
        foreach (Control control in EnumerateControls(root))
        {
            ApplyFontToken(control);
            ApplySpacingToken(control);
            ApplySizeToken(control);
        }
    }

    private static void ApplyFontToken(Control control)
    {
        if (control.Font == null) return;
        if (!string.Equals(control.Font.FontFamily.Name, Fonts.Family, StringComparison.OrdinalIgnoreCase)) return;

        FontStyle style = control.Font.Style;
        float size = control.Font.SizeInPoints;

        if (control is Label label)
        {
            label.Font = Fonts.FromLegacySize(size, style);
            return;
        }

        if (control is Button)
        {
            control.Font = Fonts.Body(style.HasFlag(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular);
            return;
        }

        if (control is TextBox or ComboBox or ListBox or TreeView)
        {
            control.Font = Fonts.Body(style);
            return;
        }

        if (control is DataGridView grid)
        {
            ApplyGridHeaderTypography(grid);
        }
    }

    private static void ApplySpacingToken(Control control)
    {
        if (control is Button)
        {
            control.Margin = Max(control.Margin, Pad(SpaceSM, SpaceXS));
            return;
        }

        if (control is TextBox or ComboBox or ListBox)
        {
            control.Margin = Max(control.Margin, Pad(SpaceXS, SpaceSM));
            return;
        }

        if (control is DataGridView grid)
        {
            grid.DefaultCellStyle.Padding = Max(grid.DefaultCellStyle.Padding, Pad(SpaceSM, SpaceXS));
            grid.ColumnHeadersDefaultCellStyle.Padding = Max(grid.ColumnHeadersDefaultCellStyle.Padding, Pad(SpaceSM, SpaceXS));
        }
    }

    private static void ApplySizeToken(Control control)
    {
        if (control is TextBox textBox)
        {
            int minHeight = textBox.Multiline ? Metrics.MultilineInputHeight : Metrics.InputHeight;
            control.MinimumSize = new Size(control.MinimumSize.Width, minHeight);
            if (!textBox.Multiline && control.Height > 0 && control.Height < minHeight) control.Height = minHeight;
        }
        else if (control is ComboBox)
        {
            control.MinimumSize = new Size(control.MinimumSize.Width, Metrics.InputHeight);
        }
        else if (control is Button)
        {
            control.MinimumSize = new Size(control.MinimumSize.Width, Metrics.ButtonHeight);
            if (control.Height > 0 && control.Height < Metrics.ButtonHeight) control.Height = Metrics.ButtonHeight;
        }
        else if (control is DataGridView grid)
        {
            ApplyGridHeaderTypography(grid);
        }
    }

    private static Padding Max(Padding current, Padding min) => new(
        Math.Max(current.Left, min.Left),
        Math.Max(current.Top, min.Top),
        Math.Max(current.Right, min.Right),
        Math.Max(current.Bottom, min.Bottom));

    private static IEnumerable<Control> EnumerateControls(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
        foreach (Control nested in EnumerateControls(child))
            yield return nested;
    }

    public static void NormalizeUnsupportedTransparentBackColors(Control root)
    {
        if (root == null || root.IsDisposed) return;

        foreach (Control control in EnumerateControls(root))
        {
            if (control == null || control.IsDisposed) continue;

            try
            {
                if (control.BackColor == Color.Transparent && !SupportsNativeTransparentBackColor(control))
                {
                    control.BackColor = ResolveParentBackColor(control);
                }
            }
            catch
            {
                try { control.BackColor = ResolveParentBackColor(control); } catch { }
            }
        }
    }

    private static bool SupportsNativeTransparentBackColor(Control control)
    {
        return control is Label
            || control is LinkLabel
            || control is UserControl
            || control is System.Windows.Forms.Panel
            || control is GroupBox
            || control is TableLayoutPanel
            || control is FlowLayoutPanel;
    }

    public static Color ResolveParentBackColor(Control control)
    {
        Control? parent = control.Parent;
        while (parent != null)
        {
            try
            {
                if (parent.BackColor != Color.Empty && parent.BackColor != Color.Transparent)
                    return parent.BackColor;
            }
            catch { }
            parent = parent.Parent;
        }

        return Panel;
    }

    public static void ApplyProfessionalGridTheme(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        grid.BackgroundColor = Panel;
        grid.GridColor = GridLine;
        grid.EnableHeadersVisualStyles = false;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.RowTemplate.Height = Metrics.GridRowHeight;
        grid.ColumnHeadersHeight = Metrics.GridHeaderHeight;
        grid.DefaultCellStyle.BackColor = Panel;
        grid.DefaultCellStyle.ForeColor = TextDark;
        // Hist. Fluent: selección sutil (no azul saturado con texto blanco) y
        // encabezado claro con texto oscuro, como Excel/Dynamics. Más legible y menos pesado.
        grid.DefaultCellStyle.SelectionBackColor = GridSelection;
        grid.DefaultCellStyle.SelectionForeColor = TextDark;
        grid.AlternatingRowsDefaultCellStyle.BackColor = GridAlt;
        grid.AlternatingRowsDefaultCellStyle.ForeColor = TextDark;
        grid.ColumnHeadersDefaultCellStyle.BackColor = IsDarkMode ? GridHeaderSoft : Color.FromArgb(239, 244, 249);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = TextDark;
        grid.ColumnHeadersDefaultCellStyle.Font = Fonts.Table(FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = Pad(SpaceSM, SpaceXS);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.Cursor = Cursors.Default;
        InstallGridSortVisuals(grid);
    }

    public static class Elevation
    {
        public const int None = 0;
        public const int Card = 4;
        public const int Modal = 8;
        public const int Flyout = 14;
    }

    public static void DrawElevatedCard(Graphics g, Rectangle bounds, int radius, int elevation, Color? fill = null, Color? border = null)
    {
        if (g == null || bounds.Width <= 0 || bounds.Height <= 0) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        int shadow = Math.Max(0, elevation);
        Rectangle surface = Rectangle.Inflate(bounds, -shadow, -shadow);
        surface.Offset(0, -Math.Max(0, shadow / 3));
        if (surface.Width <= 0 || surface.Height <= 0) surface = bounds;

        for (int i = shadow; i >= 1; i--)
        {
            int alpha = Math.Max(4, 26 - i * 2);
            Rectangle shadowRect = Rectangle.Inflate(surface, i, i);
            shadowRect.Offset(0, Math.Max(1, i / 2));
            using var shadowPath = RoundedRect(shadowRect, radius + i);
            g.DrawPath(GdiResources.Pen(Color.FromArgb(alpha, Color.Black), 1F), shadowPath);
        }

        using var cardPath = RoundedRect(surface, radius);
        g.FillPath(GdiResources.Brush(fill ?? Panel), cardPath);
        g.DrawPath(GdiResources.Pen(border ?? Border, 1F), cardPath);
    }

    public static void DrawSparkline(Graphics g, Rectangle rect, IReadOnlyList<decimal>? values, Color lineColor, Color? fillColor = null)
    {
        if (g == null || rect.Width <= 2 || rect.Height <= 2) return;
        var points = values?.Where(v => v >= 0m).ToList() ?? new List<decimal>();
        if (points.Count == 0) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        decimal min = points.Min();
        decimal max = points.Max();
        if (max == min) max = min + 1m;

        PointF Map(int index, decimal value)
        {
            float x = rect.Left + (points.Count <= 1 ? rect.Width / 2F : index * rect.Width / (float)(points.Count - 1));
            float pct = (float)((value - min) / (max - min));
            float y = rect.Bottom - pct * rect.Height;
            return new PointF(x, y);
        }

        var mapped = points.Select((v, i) => Map(i, v)).ToArray();
        if (mapped.Length == 1)
        {
            float y = mapped[0].Y;
            g.DrawLine(GdiResources.Pen(Color.FromArgb(170, lineColor), 2F), rect.Left, y, rect.Right, y);
            g.FillEllipse(GdiResources.Brush(lineColor), mapped[0].X - 3, mapped[0].Y - 3, 6, 6);
            return;
        }

        using var area = new GraphicsPath();
        area.AddLines(mapped);
        area.AddLine(mapped[^1].X, rect.Bottom, mapped[0].X, rect.Bottom);
        area.CloseFigure();
        g.FillPath(GdiResources.Brush(fillColor ?? Color.FromArgb(28, lineColor)), area);

        using var path = new GraphicsPath();
        path.AddCurve(mapped, 0.18F);
        using var linePen = new Pen(lineColor, 2F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawPath(linePen, path);

        PointF last = mapped[^1];
        g.FillEllipse(GdiResources.Brush(lineColor), last.X - 3.5F, last.Y - 3.5F, 7F, 7F);
    }

    public static void InstallGridSortVisuals(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;
        if (grid.Tag is string tag && tag.Contains("APP_SORT_VISUAL", StringComparison.OrdinalIgnoreCase)) return;
        grid.Tag = string.IsNullOrWhiteSpace(Convert.ToString(grid.Tag)) ? "APP_SORT_VISUAL" : $"{grid.Tag}|APP_SORT_VISUAL";

        grid.ColumnHeaderMouseClick += (_, e) =>
        {
            try
            {
                if (e.ColumnIndex < 0 || e.ColumnIndex >= grid.Columns.Count) return;
                var target = grid.Columns[e.ColumnIndex];
                SortOrder previousDirection = target.HeaderCell.SortGlyphDirection;

                foreach (DataGridViewColumn column in grid.Columns)
                {
                    column.HeaderCell.SortGlyphDirection = SortOrder.None;
                    if (!string.IsNullOrWhiteSpace(column.HeaderText))
                        column.HeaderText = ToDisplaySentenceCase(column.HeaderText.Replace(" ▲", "").Replace(" ▼", ""));
                }

                bool desc = previousDirection == SortOrder.Ascending;
                target.HeaderCell.SortGlyphDirection = desc ? SortOrder.Descending : SortOrder.Ascending;
                string suffix = desc ? " ▼" : " ▲";
                if (!target.HeaderText.EndsWith(suffix, StringComparison.Ordinal)) target.HeaderText += suffix;
            }
            catch { }
        };
    }

    public static Color ReadableTextOn(Color background)
    {
        double whiteRatio = ContrastRatio(Color.White, background);
        double darkRatio = ContrastRatio(TextDark, background);
        return whiteRatio >= darkRatio ? Color.White : TextDark;
    }

    public static double ContrastRatio(Color foreground, Color background)
    {
        double l1 = RelativeLuminance(foreground);
        double l2 = RelativeLuminance(background);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05D) / (darker + 0.05D);
    }

    public static bool MeetsWcagAa(Color foreground, Color background, bool largeText = false)
    {
        return ContrastRatio(foreground, background) >= (largeText ? 3.0D : 4.5D);
    }

    private static double RelativeLuminance(Color color)
    {
        static double Channel(byte value)
        {
            double c = value / 255.0D;
            return c <= 0.03928D ? c / 12.92D : Math.Pow((c + 0.055D) / 1.055D, 2.4D);
        }

        return 0.2126D * Channel(color.R) + 0.7152D * Channel(color.G) + 0.0722D * Channel(color.B);
    }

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

        Color navy = ParseHexColor(theme.PrimaryHex, Color.FromArgb(0x0C, 0x3B, 0x5E));
        Color accent = ParseHexColor(theme.AccentHex, Color.FromArgb(0x0F, 0x6C, 0xBD));
        Color background = ParseHexColor(theme.BackgroundHex, Color.FromArgb(0xF7, 0xF9, 0xFC));
        ApplyLightAccent(navy, accent, background, accent);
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
        // Hist. Fluent: paleta alineada a Microsoft Fluent (Office/Dynamics 365).
        // Fondo casi neutro (sin tinte azul saturado), acento azul de comunicación #0F6CBD,
        // bordes neutros fríos y semánticos del sistema Fluent (Office green, Fluent red).
        Color resolvedNavy = navy ?? Color.FromArgb(0x0C, 0x3B, 0x5E);      // #0C3B5E, brand profundo
        Color resolvedBlue = blue ?? Color.FromArgb(0x0F, 0x6C, 0xBD);     // #0F6CBD, Fluent communication blue
        Color resolvedBg = background ?? Color.FromArgb(0xF7, 0xF9, 0xFC); // #F7F9FC, neutro frío tipo Office
        Color resolvedAccent = accent ?? Color.FromArgb(0x0F, 0x6C, 0xBD);  // #0F6CBD
        Color sidebarDark = Color.FromArgb(0x0B, 0x29, 0x44);              // #0B2944, navy neutro
        Color amber = Color.FromArgb(0xB5, 0x80, 0x0A);                   // #B5800A, warning Fluent-like
        Color border = Mix(resolvedBlue, Color.White, 0.84F);

        return new ThemePalette(
            IsDarkMode: false,
            Navy: resolvedNavy,
            NavyDark: Color.FromArgb(0x07, 0x1F, 0x33),
            Blue: resolvedBlue,
            LightBlue: Mix(resolvedBlue, Color.White, 0.90F),
            Bg: resolvedBg,
            Panel: Color.White,
            PanelSoft: Mix(resolvedBg, Color.White, 0.50F),
            Border: border,
            BorderSoft: Mix(border, Color.White, 0.45F),
            TextDark: Color.FromArgb(31, 41, 55),
            Muted: Color.FromArgb(96, 108, 124),
            Amber: amber,
            Green: Color.FromArgb(0x10, 0x7C, 0x41),
            Red: Color.FromArgb(0xC4, 0x2B, 0x1C),
            SidebarDark: sidebarDark,
            SidebarHover: Color.FromArgb(0x16, 0x3A, 0x5C),
            SidebarActive: Mix(resolvedAccent, sidebarDark, 0.42F),
            SidebarAccent: resolvedAccent,
            SidebarText: Color.FromArgb(226, 233, 242));
    }

    private static ThemePalette CreateDarkPalette()
    {
        // Hist. WCAG AA: paleta oscura con contraste mínimo 4.5:1 para texto pequeño
        // en superficies principales. Se usa un fondo slate profundo y textos cercanos a #F8FAFC.
        return new ThemePalette(
            IsDarkMode: true,
            Navy: Color.FromArgb(226, 232, 240),
            NavyDark: Color.FromArgb(2, 6, 23),
            Blue: Color.FromArgb(0x47, 0x9E, 0xF5),
            LightBlue: Color.FromArgb(30, 58, 96),
            Bg: Color.FromArgb(15, 23, 42),
            Panel: Color.FromArgb(17, 24, 39),
            PanelSoft: Color.FromArgb(31, 41, 55),
            Border: Color.FromArgb(71, 85, 105),
            BorderSoft: Color.FromArgb(51, 65, 85),
            TextDark: Color.FromArgb(248, 250, 252),
            Muted: Color.FromArgb(203, 213, 225),
            Amber: Color.FromArgb(251, 191, 36),
            Green: Color.FromArgb(52, 211, 153),
            Red: Color.FromArgb(248, 113, 113),
            SidebarDark: Color.FromArgb(15, 23, 42),
            SidebarHover: Color.FromArgb(30, 41, 59),
            SidebarActive: Color.FromArgb(30, 64, 113),
            SidebarAccent: Color.FromArgb(125, 211, 252),
            SidebarText: Color.FromArgb(226, 232, 240));
    }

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

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return path;

        int diameter = Math.Max(0, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        if (diameter <= 1)
        {
            path.AddRectangle(bounds);
            path.CloseFigure();
            return path;
        }

        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return path;

        float diameter = Math.Max(0F, Math.Min(radius * 2F, Math.Min(bounds.Width, bounds.Height)));
        if (diameter <= 1F)
        {
            path.AddRectangle(bounds);
            path.CloseFigure();
            return path;
        }

        var arc = new RectangleF(bounds.Location, new SizeF(diameter, diameter));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static Color Darken(Color color, float amount)
    {
        amount = Math.Clamp(amount, 0F, 1F);
        return Color.FromArgb(
            color.A,
            Math.Max(0, (int)(color.R * (1F - amount))),
            Math.Max(0, (int)(color.G * (1F - amount))),
            Math.Max(0, (int)(color.B * (1F - amount))));
    }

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

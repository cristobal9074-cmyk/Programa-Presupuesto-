using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public static partial class AppTheme
{
    public static class Fonts
    {
        public const string Family          = "Segoe UI";
        public const string IconFamily      = "Segoe MDL2 Assets";
        public const string EmojiFamily     = "Segoe UI Emoji";
        public const string MonospaceFamily = "Consolas";

        private static readonly object CacheLifecycleLock = new();
        private static ConcurrentDictionary<string, Lazy<Font>> Cache = CreateCache();

        private static ConcurrentDictionary<string, Lazy<Font>> CreateCache()
            => new(StringComparer.OrdinalIgnoreCase);

        public static Font Micro(FontStyle style = FontStyle.Regular)      => Cached(Family, FontMicro, style);
        public static Font Table(FontStyle style = FontStyle.Regular)      => Cached(Family, FontTable, style);
        public static Font Caption(FontStyle style = FontStyle.Regular)    => Table(style);
        public static Font MutedText(FontStyle style = FontStyle.Regular)  => Cached(Family, FontMuted, style);
        public static Font BodySmall(FontStyle style = FontStyle.Regular)  => MutedText(style);
        public static Font Body(FontStyle style = FontStyle.Regular)       => Cached(Family, FontBody, style);
        public static Font BodyStrong(FontStyle style = FontStyle.Bold)    => Body(style);
        public static Font Subtitle(FontStyle style = FontStyle.Regular)   => Body(style);
        public static Font TitleSmall(FontStyle style = FontStyle.Bold)    => Cached(Family, FontTitle, style);
        public static Font Title(FontStyle style = FontStyle.Bold)         => Cached(Family, FontTitle, style);
        public static Font DisplaySmall(FontStyle style = FontStyle.Bold)  => Cached(Family, FontTitle, style);
        public static Font Display(FontStyle style = FontStyle.Bold)       => Cached(Family, FontTitle, style);

        public static Font Icon(float size = 13F, FontStyle style = FontStyle.Regular) => Cached(IconFamily, size, style);
        public static Font Emoji(float size = 16F, FontStyle style = FontStyle.Bold)   => Cached(EmojiFamily, size, style);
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

        public static Font Segoe(float size, FontStyle style = FontStyle.Regular)
            => new(Family, SnapLegacySize(size), style, GraphicsUnit.Point);

        public static Font FromLegacySize(float size, FontStyle style = FontStyle.Regular)
        {
            float snapped = SnapLegacySize(size);
            if (Math.Abs(snapped - FontMicro) < 0.01F) return Micro(style);
            if (Math.Abs(snapped - FontTable) < 0.01F) return Table(style);
            if (Math.Abs(snapped - FontMuted) < 0.01F) return MutedText(style);
            if (Math.Abs(snapped - FontBody)  < 0.01F) return Body(style);
            return Title(style);
        }

        private static float SnapLegacySize(float size)
        {
            if (size <= 8.4F)  return FontMicro;
            if (size <= 9.6F)  return FontTable;
            if (size <= 10.6F) return FontMuted;
            if (size <= 12.8F) return FontBody;
            return FontTitle;
        }

        private static Font Cached(string family, float size, FontStyle style)
        {
            float roundedSize = (float)Math.Round(size, 2, MidpointRounding.AwayFromZero);
            string key = $"{family}|{roundedSize:0.##}|{(int)style}";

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
        private static readonly ConcurrentDictionary<string, Pen>         PenCache   = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<int, SolidBrush>     BrushCache = new();

        public static SolidBrush Brush(Color color)
            => BrushCache.GetOrAdd(color.ToArgb(), _ => new SolidBrush(color));

        public static Pen Pen(Color color, float width = 1F)
        {
            string key = $"{color.ToArgb()}|{width:0.##}";
            return PenCache.GetOrAdd(key, _ => new Pen(color, width));
        }

        public static void DisposeCachedResources()
        {
            foreach (var pen in PenCache.Values) { try { pen.Dispose(); } catch { } }
            foreach (var brush in BrushCache.Values) { try { brush.Dispose(); } catch { } }
            PenCache.Clear();
            BrushCache.Clear();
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
}

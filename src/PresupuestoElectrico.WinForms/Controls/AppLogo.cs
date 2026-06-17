using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Logo de la aplicación dibujado con GDI+. Sin imágenes externas, sin brillos,
/// sin texto comprimido. Se usa en barra de título, sidebar y pantalla de carga.
/// </summary>
public static class AppLogo
{
    // Rayo eléctrico como polígono normalizado en espacio 1×1
    // Traducido a píxeles en Draw(). Basado en offset visualmente equilibrado.
    private static readonly PointF[] BoltNorm =
    {
        new(0.58f, 0.12f),  // punta superior
        new(0.34f, 0.52f),  // vértice izq medio
        new(0.50f, 0.52f),  // vértice der medio
        new(0.42f, 0.88f),  // punta inferior
        new(0.67f, 0.48f),  // vértice der medio bajo
        new(0.51f, 0.48f),  // vértice izq medio bajo
    };

    // Líneas de documento (x1_norm, y_norm, x2_norm) — 3 líneas horizontales
    private static readonly (float x1, float y, float x2)[] DocLines =
    {
        (0.65f, 0.55f, 0.91f),
        (0.65f, 0.68f, 0.85f),
        (0.65f, 0.81f, 0.88f),
    };

    /// <summary>
    /// Dibuja el logo en el contexto gráfico indicado dentro del rectángulo <paramref name="bounds"/>.
    /// </summary>
    public static void Draw(Graphics g, Rectangle bounds, Color? bgOverride = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        int w = bounds.Width;
        int h = bounds.Height;
        float size = Math.Min(w, h);
        float ox = bounds.X + (w - size) / 2f;
        float oy = bounds.Y + (h - size) / 2f;

        // Fondo redondeado
        int radius = Math.Max(2, (int)(size * 0.22f));
        var bgRect = new RectangleF(ox, oy, size, size);
        Color bg = bgOverride ?? Color.FromArgb(0x0B, 0x24, 0x42);
        using var bgPath = RoundedRectPath(bgRect, radius);
        using var bgBrush = new SolidBrush(bg);
        g.FillPath(bgBrush, bgPath);

        // Rayo
        var bolt = new PointF[BoltNorm.Length];
        for (int i = 0; i < BoltNorm.Length; i++)
            bolt[i] = new PointF(ox + BoltNorm[i].X * size, oy + BoltNorm[i].Y * size);
        using var boltBrush = new SolidBrush(Color.FromArgb(0x4A, 0x9E, 0xE8));
        g.FillPolygon(boltBrush, bolt);

        // Líneas de documento
        float lineH = Math.Max(1.5f, size * 0.045f);
        using var line1Brush = new SolidBrush(Color.FromArgb(140, 255, 255, 255));
        using var line2Brush = new SolidBrush(Color.FromArgb(90, 255, 255, 255));
        foreach (var (idx, (x1n, yn, x2n)) in new[] { DocLines[0], DocLines[1], DocLines[2] }.WithIndex())
        {
            float lx1 = ox + x1n * size;
            float ly = oy + yn * size - lineH / 2f;
            float lw = (x2n - x1n) * size;
            var lr = new RectangleF(lx1, ly, lw, lineH);
            using var lPath = RoundedRectPath(lr, (int)(lineH / 2f));
            using var lBrush = new SolidBrush(idx == 0
                ? Color.FromArgb(140, 255, 255, 255)
                : Color.FromArgb(90, 255, 255, 255));
            g.FillPath(lBrush, lPath);
        }
    }

    /// <summary>
    /// Crea un <see cref="Bitmap"/> con el logo a <paramref name="size"/> píxeles.
    /// El llamador es responsable de disponer el bitmap.
    /// </summary>
    public static Bitmap CreateBitmap(int size, Color? bg = null)
    {
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        Draw(g, new Rectangle(0, 0, size, size), bg);
        return bmp;
    }

    /// <summary>
    /// Crea un <see cref="Icon"/> de la app para usarse como ícono de ventana y taskbar.
    /// El llamador es responsable de disponer el ícono.
    /// </summary>
    public static Icon CreateWindowIcon()
    {
        using var bmp = CreateBitmap(32);
        return Icon.FromHandle(bmp.GetHicon());
    }

    /// <summary>
    /// Construye un <see cref="Panel"/> owner-drawn con el logo a un tamaño dado,
    /// listo para insertar en layouts WinForms.
    /// </summary>
    public static Panel BuildPanel(int size, Color? bg = null)
    {
        var panel = new SmoothPanel
        {
            Width = size,
            Height = size,
            BackColor = Color.Transparent
        };
        panel.Paint += (_, e) => Draw(e.Graphics, panel.ClientRectangle, bg);
        return panel;
    }

    private static GraphicsPath RoundedRectPath(RectangleF r, int radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2f;
        // AddArc lanza si d <= 0 o si el diámetro supera las dimensiones del rect.
        if (d <= 0 || d >= r.Width || d >= r.Height)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

// Helper local para WithIndex() sin LINQ externo
file static class EnumerableExtensions
{
    public static System.Collections.Generic.IEnumerable<(int Index, T Item)> WithIndex<T>(this T[] source)
    {
        for (int i = 0; i < source.Length; i++)
            yield return (i, source[i]);
    }
}

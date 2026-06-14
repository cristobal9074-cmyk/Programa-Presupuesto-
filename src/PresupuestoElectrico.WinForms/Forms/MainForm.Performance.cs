using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private const int HeavyProjectRowThreshold = 1500;
    private const int VeryHeavyProjectRowThreshold = 3000;
    private const int NavigationSlowWarningMs = 180;
    private int cachedAlertCount = -1;
    private int cachedAlertStateVersion = -1;
    private DateTime cachedAlertUtc = DateTime.MinValue;

    private bool ShouldShowNavigationSkeleton(NavigationPage targetPage)
    {
        return false;

#pragma warning disable CS0162
        if (_prefs.QuietNavigationLoading)
        {
            // La navegación normal debe sentirse instantánea. El skeleton queda reservado
            // para módulos que realmente reconstruyen mucho contenido.
            if (targetPage is not (NavigationPage.Cubicacion or NavigationPage.Buscador or NavigationPage.RevisionFinal or NavigationPage.Exportar or NavigationPage.AnalisisPro or NavigationPage.AnalisisLive))
                return false;
        }

        int rows = TotalProjectWorkloadRows();
        return targetPage switch
        {
            NavigationPage.Cubicacion => Cubicacion.Count >= HeavyProjectRowThreshold,
            NavigationPage.Buscador => Materiales.Count >= HeavyProjectRowThreshold,
            NavigationPage.RevisionFinal => rows >= HeavyProjectRowThreshold,
            NavigationPage.Exportar => rows >= VeryHeavyProjectRowThreshold,
            NavigationPage.AnalisisPro or NavigationPage.AnalisisLive => rows >= HeavyProjectRowThreshold,
            _ => false
        };
#pragma warning restore CS0162
    }

    private bool ShouldUsePageTransition(NavigationPage targetPage)
    {
        return false;

#pragma warning disable CS0162
        if (_prefs.ReduceMotion) return false;
        if (workspace == null || workspace.IsDisposed) return false;
        if (TotalProjectWorkloadRows() >= HeavyProjectRowThreshold) return false;
        if (targetPage is NavigationPage.Cubicacion or NavigationPage.Buscador or NavigationPage.AnalisisLive) return false;
        return CountVisualControls(workspace, limit: 260) < 260;
#pragma warning restore CS0162
    }

    private void ApplyNavigationVisualPass(NavigationPage targetPage)
    {
        try
        {
            // Antes se aplicaba el tema a todo main en cada pestaña, incluyendo sidebar y
            // status bar. En proyectos grandes eso se nota como micro-freeze. Ahora sólo se
            // normaliza lo recién reconstruido.
            if (workspace != null && !workspace.IsDisposed)
            {
                // Hist.: en modo oscuro, re-tematizar el workspace recién construido captura
                // los colores claros "quemados" (Color.White) que algunas tarjetas dejaban
                // blancos. En modo claro se omite (las páginas ya nacen correctas) para no
                // añadir trabajo por navegación. Cubicación queda excluida: aplica su propio
                // tema y estilos de grilla específicos justo abajo y no debe alterarse.
                if (AppTheme.IsDarkMode && targetPage != NavigationPage.Cubicacion)
                    ApplyCurrentVisualTheme(workspace);
            }

            if (header != null && !header.IsDisposed)
                ApplyCurrentVisualTheme(header);

            if (toolbar != null && !toolbar.IsDisposed)
            {
            }

            if (targetPage == NavigationPage.Cubicacion)
            {
                ApplyCubicacionReadableLayout();
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Ajuste visual post navegación", showUser: false);
        }
    }

    private void TrackNavigationPerformance(NavigationPage targetPage, long elapsedMs)
    {
        if (elapsedMs < NavigationSlowWarningMs) return;

        ErrorReporter.Info(
            "Navegación",
            $"Página {NavigationService.ToKey(targetPage)} reconstruida en {elapsedMs:N0} ms. Filas: itemizado={Itemizado.Count:N0}, cubicación={Cubicacion.Count:N0}, materiales={Materiales.Count:N0}, apu={Apus.Count:N0}."
        );
    }

    private int GetCachedActiveAlertCount()
    {
        int version = projectSession.StateVersion;
        if (cachedAlertCount >= 0
            && cachedAlertStateVersion == version
            && (DateTime.UtcNow - cachedAlertUtc).TotalSeconds < 15)
        {
            return cachedAlertCount;
        }

        cachedAlertCount = CalculateActiveAlertCountFast();
        cachedAlertStateVersion = version;
        cachedAlertUtc = DateTime.UtcNow;
        return cachedAlertCount;
    }

    private void InvalidateAlertCountCache()
    {
        cachedAlertCount = -1;
        cachedAlertStateVersion = -1;
        cachedAlertUtc = DateTime.MinValue;
    }

    private int CalculateActiveAlertCountFast()
    {
        try
        {
            var pricedItems = Cubicacion
                .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && x.UfTotal > 0m)
                .Select(x => x.ItemId)
                .Concat(Apus.Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && x.TotalPartidaUf > 0m).Select(x => x.ItemId))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            int count = 0;
            count += Itemizado.Count(x => !x.EsTitulo && !pricedItems.Contains(x.Id));
            count += Materiales.Count(x => string.IsNullOrWhiteSpace(x.Unidad));
            int criticalPriceDays = ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : ProjectInfo.PriceExpiryCriticalDays;
            count += Apus.Count(x => !string.Equals(x.Estado, "OK", StringComparison.OrdinalIgnoreCase) || x.PrecioUnitUf <= 0m || x.Recursos.Count == 0);
            count += Materiales.Count(x => x.PrecioAntiguedadDias >= criticalPriceDays);
            return count;
        }
        catch
        {
            // Fallback seguro: si cambia el modelo o hay datos corruptos, mantiene el comportamiento anterior.
            return BuildActiveAlerts().Count;
        }
    }


    private string BuildCubicacionItemSignature(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return string.Empty;

        static string D(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

        return string.Join("\n", Cubicacion
            .Where(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
            .Select((x, index) => string.Join("|", new[]
            {
                index.ToString(CultureInfo.InvariantCulture),
                x.Id ?? "",
                x.Tipo ?? "",
                x.Codigo ?? "",
                x.Descripcion ?? "",
                x.Unidad ?? "",
                D(x.Cantidad),
                D(x.MatUf),
                D(x.MoUf),
                x.Area ?? "",
                string.Join(";", NormalizeQtyExpressions(x.QtyExpressions).Select(v => v ?? "")),
                x.TotalExpression ?? "",
                D(x.MermaPctOverride),
                D(x.HerramientasPctOverride),
                D(x.RedondeoMultiplo),
                x.RedondeoModo ?? ""
            })));
    }

    private int TotalProjectWorkloadRows()
    {
        return Itemizado.Count + Cubicacion.Count + Materiales.Count + Apus.Count + Plantillas.Count;
    }

    private static int CountVisualControls(Control root, int limit)
    {
        if (root == null || root.IsDisposed) return 0;
        int count = 0;
        CountVisualControlsRecursive(root, limit, ref count);
        return count;
    }

    private static void CountVisualControlsRecursive(Control control, int limit, ref int count)
    {
        if (count >= limit) return;
        count++;
        foreach (Control child in control.Controls)
        {
            if (count >= limit) return;
            CountVisualControlsRecursive(child, limit, ref count);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text.Json;

namespace PresupuestoElectrico;

/// <summary>
/// Hist. - Puente preparado para futura UI WinForms + WebView2.
/// No agrega dependencia obligatoria a WebView2 todavía: solo define el contrato
/// de mensajes para que el backend C# pueda exponerse a React/Vue en una fase
/// posterior sin reescribir BudgetEngine, ApuEngine ni SQLite.
/// </summary>
public sealed record HybridUiRoute(string Key, string Title, NavigationPage Page, bool Enabled = true);

public sealed record HybridUiMessage(string Type, string Route, JsonElement? Payload = null);

public sealed record HybridUiResponse(bool Ok, string Type, object? Payload = null, string Error = "");

public interface IHybridUiMessageHandler
{
    HybridUiResponse Handle(HybridUiMessage message);
}

public sealed class HybridRouteRegistry
{
    private readonly Dictionary<string, HybridUiRoute> routes = new(StringComparer.OrdinalIgnoreCase);

    public HybridRouteRegistry()
    {
        Register(new HybridUiRoute("dashboard", "Dashboard", NavigationPage.Dashboard));
        Register(new HybridUiRoute("itemizado", "Itemizado", NavigationPage.Itemizado));
        Register(new HybridUiRoute("cubicacion", "Cubicación", NavigationPage.Cubicacion));
        Register(new HybridUiRoute("apu", "APU", NavigationPage.HojaCosto));
        Register(new HybridUiRoute("materiales", "Materiales", NavigationPage.Buscador));
        Register(new HybridUiRoute("plantillas", "Plantillas", NavigationPage.Plantillas));
        Register(new HybridUiRoute("analisis", "Dashboard", NavigationPage.Dashboard));
        Register(new HybridUiRoute("exportar", "Exportar", NavigationPage.Exportar));
    }

    public IReadOnlyCollection<HybridUiRoute> Routes => routes.Values;

    public void Register(HybridUiRoute route)
    {
        if (string.IsNullOrWhiteSpace(route.Key)) return;
        routes[route.Key.Trim()] = route;
    }

    public bool TryResolve(string? key, out HybridUiRoute route)
    {
        if (!string.IsNullOrWhiteSpace(key) && routes.TryGetValue(key.Trim(), out route!))
            return true;

        route = routes["dashboard"];
        return false;
    }
}

public sealed class HybridUiMigrationPlan
{
    public IReadOnlyList<string> Phases { get; } = new[]
    {
        "Fase 1: mantener WinForms como shell y exponer ProjectSession + Presenters como API interna.",
        "Fase 2: montar WebView2 solo en Dashboard para validar diseño CSS y comunicación JS-C#.",
        "Fase 3: migrar grillas pesadas a tabla virtualizada web sin tocar motores de cálculo.",
        "Fase 4: reemplazar páginas WinForms por rutas web una a una.",
        "Fase 5: dejar WinForms como host, actualizador, impresión/exportación y fallback técnico."
    };
}

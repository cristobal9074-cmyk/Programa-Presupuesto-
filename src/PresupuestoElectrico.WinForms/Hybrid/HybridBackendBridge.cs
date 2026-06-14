using System;
using System.Text.Json;

namespace PresupuestoElectrico;

/// <summary>
/// Adaptador mínimo para futura capa React/Vue dentro de WebView2.
/// Las rutas web hablarán con este bridge en vez de tocar MainForm.
/// </summary>
public sealed class HybridBackendBridge : IHybridUiMessageHandler
{
    private readonly BudgetProjectSession session;
    private readonly DashboardPresenter dashboardPresenter;
    private readonly NavigationPresenter navigationPresenter;
    private readonly HybridRouteRegistry routes;

    public HybridBackendBridge(
        BudgetProjectSession session,
        DashboardPresenter dashboardPresenter,
        NavigationPresenter navigationPresenter,
        HybridRouteRegistry? routes = null)
    {
        this.session = session;
        this.dashboardPresenter = dashboardPresenter;
        this.navigationPresenter = navigationPresenter;
        this.routes = routes ?? new HybridRouteRegistry();
    }

    public HybridUiResponse Handle(HybridUiMessage message)
    {
        string originalType = message.Type ?? string.Empty;
        try
        {
            string type = originalType.Trim().ToLowerInvariant();
            return type switch
            {
                "routes.list" => new HybridUiResponse(true, originalType, routes.Routes),
                "project.snapshot" => new HybridUiResponse(true, originalType, session.Data),
                "dashboard.state" => new HybridUiResponse(true, originalType, dashboardPresenter.BuildPageState()),
                "navigation.current" => new HybridUiResponse(true, originalType, new { navigationPresenter.CurrentKey, Title = navigationPresenter.GetTitle(navigationPresenter.CurrentPage) }),
                "navigation.goto" => Navigate(message),
                _ => new HybridUiResponse(false, originalType, null, "Mensaje híbrido no soportado.")
            };
        }
        catch (Exception ex)
        {
            return new HybridUiResponse(false, originalType, null, ex.Message);
        }
    }

    private HybridUiResponse Navigate(HybridUiMessage message)
    {
        string? routeKey = message.Route;
        if (string.IsNullOrWhiteSpace(routeKey) && message.Payload is JsonElement payload && payload.ValueKind == JsonValueKind.Object)
        {
            if (payload.TryGetProperty("route", out var routeProp))
                routeKey = routeProp.GetString();
        }

        routes.TryResolve(routeKey, out var route);
        navigationPresenter.NavigateTo(route.Page);
        return new HybridUiResponse(true, message.Type ?? "navigation.goto", new { route.Key, route.Title, Page = NavigationService.ToKey(route.Page) });
    }
}

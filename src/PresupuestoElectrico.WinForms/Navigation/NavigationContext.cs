namespace PresupuestoElectrico;

public abstract record NavigationContext;

public sealed record ItemizadoNavigationContext(string ItemId) : NavigationContext;

public sealed record CubicacionNavigationContext(
    string ItemId,
    string? ResourceId = null) : NavigationContext;

public sealed record PreciosNavigationContext(
    string? CodigoMaterial = null) : NavigationContext;

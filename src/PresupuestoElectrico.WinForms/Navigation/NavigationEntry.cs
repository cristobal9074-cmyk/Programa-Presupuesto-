namespace PresupuestoElectrico;

public sealed record NavigationEntry(
    AppRoute Route,
    NavigationPage Page,
    string Key,
    string Title,
    NavigationContext? Context = null);

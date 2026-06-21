namespace PresupuestoElectrico;

public abstract record WorkspaceNavigationContext;

public sealed record TakeoffNavigationContext(
    string ItemId,
    string ItemCode,
    string Description) : WorkspaceNavigationContext;

namespace PresupuestoElectrico;

public sealed record NavigationContext(
    AppRoute PreviousRoute,
    AppRoute CurrentRoute,
    NavigationEntry Entry,
    DateTimeOffset Timestamp);

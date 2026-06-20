using System;

namespace PresupuestoElectrico;

public sealed record VersionesPageDeps(
    BudgetProjectSession Session,
    IVersionesPageHost Host,
    Func<decimal>? GetVentaUf = null);

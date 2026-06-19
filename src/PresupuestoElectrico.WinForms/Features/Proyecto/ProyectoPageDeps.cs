using System;

namespace PresupuestoElectrico;

public sealed record ProyectoPageDeps(
    BudgetProjectSession Session,
    ProyectoPageServices Services,
    Func<CostBreakdown> GetCostBreakdown,
    Func<FinalReviewSummary> GetReviewSummary,
    IAppNavigationService Navigation,
    IProyectoPageHost Host);

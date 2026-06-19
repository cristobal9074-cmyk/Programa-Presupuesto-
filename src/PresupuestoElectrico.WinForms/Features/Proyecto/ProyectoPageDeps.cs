using System;

namespace PresupuestoElectrico;

public sealed record ProyectoPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    Func<CostBreakdown> GetCostBreakdown,
    Func<FinalReviewSummary> GetReviewSummary,
    IProyectoPageHost Host);

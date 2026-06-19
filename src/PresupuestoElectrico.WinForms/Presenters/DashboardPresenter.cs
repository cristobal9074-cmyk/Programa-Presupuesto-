using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed record DashboardPageState(
    ProjectInfoRow Project,
    CostBreakdown Cost,
    FinalReviewSummary Alerts,
    PartidaCompletionSummary Completion,
    IReadOnlyList<DashboardKpiViewModel> Kpis,
    bool IsDirty,
    int StateVersion,
    DateTime BuiltAt);

public sealed class DashboardPresenter
{
    private readonly DashboardPresenterServices services;
    private readonly BudgetProjectSession? session;

    public DashboardPresenter(DashboardPresenterServices services) : this(services, null)
    {
    }

    public DashboardPresenter(DashboardPresenterServices services, BudgetProjectSession? session)
    {
        this.services = services;
        this.session = session;
    }

    public DashboardPageState BuildPageState()
        => BuildPageState(session?.Data ?? new ProjectFileData(), session?.IsDirty ?? false, session?.StateVersion ?? 0);

    public DashboardPageState BuildPageState(ProjectFileData data, bool isDirty = false, int stateVersion = 0)
    {
        data ??= new ProjectFileData();
        var cost = BuildCost(data);
        var alerts = BuildAlerts(data);
        var completion = services.PartidaCompletion.Build(data.Itemizado, data.Cubicacion);
        bool hasM2 = data.Proyecto != null && data.Proyecto.MetrosCuadrados > 0m;
        var kpis = services.BudgetKpi.BuildDashboardKpis(
            cost.TotalVentaUf,
            cost.MaterialesUf,
            cost.ManoObraUf,
            cost.UfM2,
            hasM2);

        return new DashboardPageState(
            data.Proyecto ?? new ProjectInfoRow(),
            cost,
            alerts,
            completion,
            kpis,
            isDirty,
            stateVersion,
            DateTime.Now);
    }

    public CostBreakdown BuildCost(ProjectFileData data)
    {
        data ??= new ProjectFileData();
        return services.BudgetCalculation.CalculateBudget(
            data.Cubicacion,
            BudgetSettings.FromProject(data.Proyecto),
            data.Apus,
            data.Itemizado,
            data.OrdenesCambio);
    }

    public FinalReviewSummary BuildAlerts(ProjectFileData data)
    {
        data ??= new ProjectFileData();
        return services.FinalReview.Build(
            data.Itemizado,
            data.Materiales,
            data.Cubicacion,
            data.Apus,
            data.Proyecto,
            BudgetSettings.FromProject(data.Proyecto),
            data.OrdenesCambio);
    }
}

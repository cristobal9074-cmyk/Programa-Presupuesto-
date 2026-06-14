using System.Collections.Generic;

namespace PresupuestoElectrico;

/// <summary>
/// MVP Hist.: presenter de presupuesto sin dependencia de controles WinForms.
/// Expone cálculo, validación e invalidación a partir de ProjectSession para que
/// Dashboard, StatusBar, Exportación y Revisión Final no repitan lógica en Forms.
/// </summary>
public sealed class BudgetPresenter
{
    private readonly AppServices services;
    private readonly BudgetProjectSession? session;

    public BudgetPresenter(AppServices services) : this(services, null)
    {
    }

    public BudgetPresenter(AppServices services, BudgetProjectSession? session)
    {
        this.services = services;
        this.session = session;
    }

    public CostBreakdown Calculate()
        => Calculate(session?.Data ?? new ProjectFileData());

    public CostBreakdown Calculate(ProjectFileData data)
    {
        data ??= new ProjectFileData();
        return services.BudgetCalculation.CalculateBudget(
            data.Cubicacion,
            BudgetSettings.FromProject(data.Proyecto),
            data.Apus,
            data.Itemizado,
            data.OrdenesCambio);
    }

    public IReadOnlyList<BudgetValidationIssue> Validate()
        => Validate(session?.Data ?? new ProjectFileData());

    public IReadOnlyList<BudgetValidationIssue> Validate(ProjectFileData data)
    {
        data ??= new ProjectFileData();
        return services.Validation.ValidateProject(data).Issues;
    }

    public bool HasBlockingIssues(ProjectFileData data)
        => Validate(data).Count > 0;
}

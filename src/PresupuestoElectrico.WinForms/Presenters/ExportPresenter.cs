namespace PresupuestoElectrico;

public sealed record ExportReadinessState(
    bool CanExport,
    FinalReviewSummary Review,
    CostBreakdown Cost,
    string Message);

public sealed class ExportPresenter
{
    private readonly ExportPresenterServices services;
    private readonly BudgetProjectSession? session;

    public ExportPresenter(ExportPresenterServices services) : this(services, null)
    {
    }

    public ExportPresenter(ExportPresenterServices services, BudgetProjectSession? session)
    {
        this.services = services;
        this.session = session;
    }

    public FinalReviewSummary ReviewBeforeExport(ProjectFileData data)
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

    public ExportReadinessState BuildReadiness()
        => BuildReadiness(session?.Data ?? new ProjectFileData());

    public ExportReadinessState BuildReadiness(ProjectFileData data)
    {
        data ??= new ProjectFileData();
        var review = ReviewBeforeExport(data);
        var cost = services.BudgetCalculation.CalculateBudget(
            data.Cubicacion,
            BudgetSettings.FromProject(data.Proyecto),
            data.Apus,
            data.Itemizado,
            data.OrdenesCambio);
        string message = review.ReadyToExport
            ? "Presupuesto listo para exportar."
            : "Revisión final pendiente antes de enviar al cliente.";
        return new ExportReadinessState(review.ReadyToExport, review, cost, message);
    }

    public bool CanExportFinal(ProjectFileData data) => ReviewBeforeExport(data).ReadyToExport;
}

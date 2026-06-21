namespace PresupuestoElectrico;

public sealed record BudgetPresenterServices(
    IBudgetCalculationService BudgetCalculation,
    IValidationService Validation)
{
    public static BudgetPresenterServices From(AppServices services) => new(
        services.BudgetCalculation,
        services.Validation);
}

public sealed record ApuPresenterServices(
    IApuService Apu,
    IBudgetCalculationService BudgetCalculation)
{
    public static ApuPresenterServices From(AppServices services) => new(
        services.Apu,
        services.BudgetCalculation);
}

public sealed record ExportPresenterServices(
    IFinalReviewService FinalReview,
    IBudgetCalculationService BudgetCalculation)
{
    public static ExportPresenterServices From(AppServices services) => new(
        services.FinalReview,
        services.BudgetCalculation);
}

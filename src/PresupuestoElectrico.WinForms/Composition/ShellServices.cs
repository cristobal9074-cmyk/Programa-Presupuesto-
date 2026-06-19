namespace PresupuestoElectrico;

public sealed record ShellProjectServices(
    IProjectRepository Repository,
    IValidationService Validation)
{
    public static ShellProjectServices From(AppServices services) => new(
        services.ProjectRepository,
        services.Validation);
}

public sealed record ShellBudgetServices(
    IBudgetCalculationService Calculation,
    BudgetVarianceService Variance)
{
    public static ShellBudgetServices From(AppServices services) => new(
        services.BudgetCalculation,
        services.BudgetVariance);
}

public sealed record ShellCurrencyServices(ICurrencyConversionService Conversion)
{
    public static ShellCurrencyServices From(AppServices services) => new(services.CurrencyConversion);
}

public sealed record ShellMaterialSearchServices(IMaterialSearchService Search)
{
    public static ShellMaterialSearchServices From(AppServices services) => new(services.MaterialSearch);
}

public sealed record ShellItemizadoServices(IItemizadoService Itemizado)
{
    public static ShellItemizadoServices From(AppServices services) => new(services.Itemizado);
}

public sealed record ShellApuServices(IApuService Apu)
{
    public static ShellApuServices From(AppServices services) => new(services.Apu);
}

public sealed record ShellExportShellServices(IPresentationLetterDocxExporter WordLetter)
{
    public static ShellExportShellServices From(AppServices services) => new(services.WordLetterExporter);
}

public sealed record ShellViewModelServices(
    ICubicacionViewModelService Cubicacion,
    IProyectoViewModelService Proyecto)
{
    public static ShellViewModelServices From(AppServices services) => new(
        services.CubicacionViewModel,
        services.ProyectoViewModel);
}

public sealed record ShellFinalReviewServices(IFinalReviewService FinalReview)
{
    public static ShellFinalReviewServices From(AppServices services) => new(services.FinalReview);
}

public sealed record ShellServices(
    ShellProjectServices Project,
    ShellBudgetServices Budget,
    ShellCurrencyServices Currency,
    ShellMaterialSearchServices MaterialSearch,
    ShellItemizadoServices Itemizado,
    ShellApuServices Apu,
    ShellExportShellServices Export,
    ShellViewModelServices ViewModels,
    ShellFinalReviewServices FinalReview)
{
    public static ShellServices From(AppServices services) => new(
        ShellProjectServices.From(services),
        ShellBudgetServices.From(services),
        ShellCurrencyServices.From(services),
        ShellMaterialSearchServices.From(services),
        ShellItemizadoServices.From(services),
        ShellApuServices.From(services),
        ShellExportShellServices.From(services),
        ShellViewModelServices.From(services),
        ShellFinalReviewServices.From(services));
}

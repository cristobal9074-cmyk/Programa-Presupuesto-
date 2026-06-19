namespace PresupuestoElectrico;

public sealed record CubicacionPageServices(
    ICubicacionService Cubicacion,
    IItemizadoService Itemizado,
    IPartidaCompletionService PartidaCompletion,
    IMaterialSearchService MaterialSearch,
    IBudgetCalculationService BudgetCalculation,
    ICurrencyConversionService CurrencyConversion,
    ITemplateService Template,
    IProyectoViewModelService ProyectoViewModel)
{
    public static CubicacionPageServices From(AppServices services) => new(
        services.Cubicacion,
        services.Itemizado,
        services.PartidaCompletion,
        services.MaterialSearch,
        services.BudgetCalculation,
        services.CurrencyConversion,
        services.Template,
        services.ProyectoViewModel);
}

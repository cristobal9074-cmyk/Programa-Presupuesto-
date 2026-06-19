namespace PresupuestoElectrico;

public sealed record ProyectoPageServices(
    IProyectoViewModelService ProyectoViewModel,
    ICurrencyConversionService CurrencyConversion)
{
    public static ProyectoPageServices From(AppServices services) => new(
        services.ProyectoViewModel,
        services.CurrencyConversion);
}

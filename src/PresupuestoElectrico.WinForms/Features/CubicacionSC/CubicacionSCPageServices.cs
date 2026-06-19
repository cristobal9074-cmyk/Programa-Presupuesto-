namespace PresupuestoElectrico;

public sealed record CubicacionSCPageServices(
    ICurrencyConversionService CurrencyConversion,
    ICubicacionSCExcelExporter CubicacionSCExcel)
{
    public static CubicacionSCPageServices From(AppServices services) => new(
        services.CurrencyConversion,
        services.CubicacionSCExcel);
}

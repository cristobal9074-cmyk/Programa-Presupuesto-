namespace PresupuestoElectrico;

public sealed record PreciosPageServices(
    IMaterialSearchService MaterialSearch,
    PriceBankApplicationService PriceBank,
    IMaterialSpreadsheetImporter MaterialSpreadsheet,
    IPurchaseListService PurchaseList,
    IPurchaseListExcelExporter PurchaseListExcel,
    IPriceTraceabilityService PriceTraceability)
{
    public static PreciosPageServices From(AppServices services) => new(
        services.MaterialSearch,
        services.PriceBank,
        services.MaterialSpreadsheet,
        services.PurchaseList,
        services.PurchaseListExcel,
        services.PriceTraceability);
}

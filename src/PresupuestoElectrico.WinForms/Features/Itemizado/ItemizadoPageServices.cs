namespace PresupuestoElectrico;

public sealed record ItemizadoPageServices(
    IItemizadoService Itemizado,
    IPartidaCompletionService PartidaCompletion,
    IItemizadoSpreadsheetReader ItemizadoSpreadsheet,
    IMaterialSearchService MaterialSearch,
    ImportarItemizadoUseCase ImportItemizado,
    PegarItemizadoUseCase PasteItemizado)
{
    public static ItemizadoPageServices From(AppServices services) => new(
        services.Itemizado,
        services.PartidaCompletion,
        services.ItemizadoSpreadsheet,
        services.MaterialSearch,
        services.ImportItemizado,
        services.PasteItemizado);
}

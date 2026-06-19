namespace PresupuestoElectrico;

public sealed record PlantillasPageServices(
    ITemplateService Template,
    ITemplateSpreadsheetService TemplateSpreadsheet)
{
    public static PlantillasPageServices From(AppServices services) => new(
        services.Template,
        services.TemplateSpreadsheet);
}

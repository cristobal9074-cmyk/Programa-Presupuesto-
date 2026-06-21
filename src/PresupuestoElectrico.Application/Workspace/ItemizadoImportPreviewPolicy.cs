namespace PresupuestoElectrico;

public static class ItemizadoImportPreviewPolicy
{
    public const int PastePreviewRowThreshold = 50;

    public static bool ShouldShowPastePreview(PegarItemizadoResult result)
        => result.Rows.Count > PastePreviewRowThreshold || !string.IsNullOrWhiteSpace(result.Warning);

    public static bool ShouldShowImportPreview(ItemizadoImportPlan plan)
        => plan.Rows.Count > PastePreviewRowThreshold;
}

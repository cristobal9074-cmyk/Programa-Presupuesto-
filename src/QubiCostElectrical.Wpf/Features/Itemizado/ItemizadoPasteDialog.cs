using System.Linq;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public static class ItemizadoPasteDialog
{
    public static bool ShowPreview(PegarItemizadoResult result, ItemizadoImportPlan? plan, out bool confirmed)
    {
        confirmed = false;
        if (plan == null)
            return false;

        int partidas = result.Rows.Count(r => !r.EsTitulo);
        int titulos = result.Rows.Count(r => r.EsTitulo);
        string summary = titulos > 0
            ? $"{partidas:N0} partidas y {titulos:N0} títulos detectados"
            : $"{partidas:N0} partidas detectadas";

        string note = string.IsNullOrWhiteSpace(result.ColumnMap)
            ? "Revise las filas antes de pegar en el itemizado."
            : result.ColumnMap;

        string? warning = string.IsNullOrWhiteSpace(result.Warning) ? null : $"Advertencia: {result.Warning}";

        return ItemizadoImportDialog.ShowWindow(
            "Vista previa de pegado",
            summary,
            note,
            warning,
            result.Rows.Take(200).ToList(),
            out confirmed);
    }
}

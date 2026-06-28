using System.Collections.Generic;
using System.Linq;
using System.Windows;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public sealed record ItemizadoImportResult(
    bool Confirmed,
    IReadOnlyList<ItemizadoRow> Rows);

public static class ItemizadoImportDialog
{
    public static ItemizadoImportResult ShowPreview(ItemizadoImportPlan plan)
    {
        var rows = plan.Rows.Select(r => new ItemizadoImportRowVm(r)).ToList();
        string summary = $"{plan.Partidas:N0} partidas · {plan.Titulos:N0} títulos · {rows.Count:N0} filas detectadas";

        return Show(
            "Importar itemizado",
            summary,
            "Revise el itemizado detectado y confirme la importación.",
            null,
            rows);
    }

    public static ItemizadoImportResult Show(
        string title,
        string summary,
        string note,
        string? warning,
        List<ItemizadoImportRowVm> rows)
    {
        var dialog = new ItemizadoImportPreviewDialog(title, summary, note, warning, rows);
        if (Application.Current?.MainWindow != null)
            dialog.Owner = Application.Current.MainWindow;

        bool accepted = dialog.ShowDialog() == true;
        return new ItemizadoImportResult(accepted, accepted ? dialog.AcceptedRows : []);
    }
}

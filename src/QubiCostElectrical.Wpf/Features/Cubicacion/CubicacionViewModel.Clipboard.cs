using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    private string? quickAddCodigoDraft;

    public string? QuickAddCodigoDraft
    {
        get => quickAddCodigoDraft;
        private set => SetProperty(ref quickAddCodigoDraft, value);
    }

    public bool CanCreateMaterial =>
        CanEdit && SelectedPartida?.EsPartida == true && !session.IsReadOnly;

    public void BeginQuickAddMaterial(string? codigo = null, string? descripcion = null, string? unidad = null)
    {
        if (!CanCreateMaterial)
            return;

        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var dialog = new QuickAddMaterialDialog(
            codigo ?? QuickAddCodigoDraft ?? SelectedRow?.Codigo,
            descripcion ?? SelectedRow?.Descripcion,
            unidad ?? SelectedRow?.Unidad)
        {
            Owner = owner
        };

        if (dialog.ShowDialog() != true || dialog.Result == null)
            return;

        AddMaterialToCatalog(dialog.Result, applyToSelectedRow: true);
    }

    public bool AddMaterialToCatalog(MaterialRow material, bool applyToSelectedRow)
    {
        if (!CanCreateMaterial || material == null)
            return false;

        if (session.Materiales.Any(m =>
                string.Equals(m.Codigo, material.Codigo, StringComparison.OrdinalIgnoreCase)))
        {
            ShellNotificationService.Instance.ShowWarning(
                "Material duplicado",
                $"El código '{material.Codigo}' ya existe en el catálogo del proyecto.");
            return false;
        }

        host.UndoService.PushUndoPoint(session, $"Agregar material {material.Codigo}");
        session.Materiales.Add(material);
        session.MarkDirty("materiales");
        materialIndex.Clear();

        if (applyToSelectedRow && SelectedRow != null)
            ApplyMaterial(material);
        else
            ShellNotificationService.Instance.ShowSuccess(
                "Material agregado",
                $"{material.Codigo} quedó disponible en el catálogo del proyecto.");

        return true;
    }

    public bool TryPasteAnchored(DataGrid grid, string text)
    {
        if (!CanEdit || selectedPartida == null || !selectedPartida.EsPartida)
            return false;
        if (!grid.CurrentCell.IsValid || grid.CurrentCell.Item is not CubicacionRowVm row)
            return false;

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            return false;

        string header = grid.CurrentCell.Column?.Header?.ToString() ?? "";
        int startColumn = header switch
        {
            "CÓDIGO" => 0,
            "DESCRIPCIÓN" => 1,
            "UD" => 2,
            "CANTIDAD" => 3,
            _ => -1
        };
        if (startColumn < 0)
            return false;

        int startRow = grid.Items.IndexOf(row);
        if (startRow < 0)
            return false;

        host.UndoService.PushUndoPoint(session, "Pegar cubicación");

        if (lines.Length == 1 && !lines[0].Contains('\t'))
        {
            ApplyPastedValue(row, startColumn, lines[0].Trim());
            OnRowEdited(row);
            return true;
        }

        int imported = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            var cells = lines[i].Split('\t');
            int targetIndex = startRow + i;
            CubicacionRowVm targetRow;

            if (targetIndex < Rows.Count)
            {
                targetRow = Rows[targetIndex];
            }
            else
            {
                var source = new CubicacionRow
                {
                    Id = Guid.NewGuid().ToString("N"),
                    ItemId = selectedPartida.Id,
                    Tipo = "MAT",
                    Area = "General"
                };
                session.Cubicacion.Add(source);
                targetRow = new CubicacionRowVm(source);
                Rows.Add(targetRow);
            }

            for (int c = 0; c < cells.Length; c++)
            {
                int columnIndex = startColumn + c;
                if (columnIndex > 3)
                    break;
                ApplyPastedValue(targetRow, columnIndex, cells[c].Trim());
            }

            OnRowEdited(targetRow);
            imported++;
        }

        MarkDirty();
        ScheduleRefreshTotals();
        ValidateRows();
        OnPropertyChanged(nameof(IsEmpty));
        UpdatePartidaCount(selectedPartida);

        ShellNotificationService.Instance.ShowSuccess(
            "Pegado",
            $"{imported} fila(s) actualizada(s) desde Excel.");
        return true;
    }

    public void PasteClipboardDirect(string text, bool showPreviewDialog = false)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        var result = CubicacionClipboardService.ParseExcelText(text);
        if (result.Rows.Count == 0)
        {
            ShellNotificationService.Instance.ShowWarning("Pegado", "No se detectaron filas en el portapapeles.");
            return;
        }

        if (showPreviewDialog)
        {
            var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
            var dialog = new ExcelPastePreviewDialog(result) { Owner = owner };
            if (dialog.ShowDialog() == true)
                ApplyClipboardRows(dialog.RowsToImport);
            return;
        }

        var accepted = result.Rows.Where(r => !r.IsRejected).ToList();
        if (accepted.Count == 0)
        {
            ShellNotificationService.Instance.ShowWarning(
                "Pegado",
                $"{result.RejectedCount} fila(s) rechazada(s). Revise cantidades y códigos.");
            return;
        }

        ApplyClipboardRows(accepted);
        int rejected = result.RejectedCount;
        string msg = rejected > 0
            ? $"{accepted.Count} fila(s) importada(s). {rejected} rechazada(s)."
            : $"{accepted.Count} fila(s) importada(s).";
        ShellNotificationService.Instance.ShowSuccess("Pegado", msg);
        ValidateRows();
    }

    private static void ApplyPastedValue(CubicacionRowVm row, int columnIndex, string value)
    {
        switch (columnIndex)
        {
            case 0:
                row.Codigo = value;
                break;
            case 1:
                row.Descripcion = value;
                break;
            case 2:
                row.Unidad = value;
                break;
            case 3:
                if (QuantityFormulaService.IsFormulaLike(value))
                {
                    row.Source.TotalExpression = value;
                    row.Source.QtyExpressions = null;
                }
                else if (decimal.TryParse(value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var qty))
                    row.Cantidad = qty;
                else if (string.IsNullOrWhiteSpace(value))
                    row.Cantidad = 0m;
                break;
        }
    }
}

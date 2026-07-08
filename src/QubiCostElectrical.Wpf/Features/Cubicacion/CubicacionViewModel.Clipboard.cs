using System;
using System.Globalization;
using System.Linq;
using System.Text;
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
        internal set => SetProperty(ref quickAddCodigoDraft, value);
    }

    public bool CanCreateMaterial =>
        CanEdit && SelectedPartida?.EsPartida == true && !session.IsReadOnly;

    public void BeginQuickAddMaterial(string? codigo = null, string? descripcion = null, string? unidad = null)
    {
        if (!CanCreateMaterial)
            return;

        string contexto = AutocompleteVisible && !string.IsNullOrWhiteSpace(AutocompleteQueryText)
            ? $"No hubo una coincidencia clara para '{AutocompleteQueryText}'. Completa el material y quedará disponible en el catálogo del proyecto."
            : "Completa los campos y agrega el material al catálogo del proyecto.";

        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var dialog = new QuickAddMaterialDialog(
            codigo ?? QuickAddCodigoDraft ?? SelectedRow?.Codigo,
            descripcion ?? SelectedRow?.Descripcion,
            unidad ?? SelectedRow?.Unidad,
            contexto)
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
        InvalidateAutocompleteMaterialIndex();
        validationMaterialesIndex = null;

        if (applyToSelectedRow && SelectedRow != null)
            rowMutationService.ApplyMaterial(material);
        else
            ShellNotificationService.Instance.ShowSuccess(
                "Material agregado",
                $"{material.Codigo} quedó disponible en el catálogo del proyecto.");

        return true;
    }

    // Agrupa varias ediciones de celda (pegado/borrado multi-celda estilo Excel) bajo un solo
    // punto de undo, en vez de uno por celda tocada.
    public void RunBatchedEdit(string undoLabel, Action action)
    {
        if (!CanEdit || session.IsReadOnly)
            return;

        host.UndoService.PushUndoPoint(session, undoLabel);
        hasPendingUndoForEdit = true;
        try
        {
            action();
        }
        finally
        {
            hasPendingUndoForEdit = false;
        }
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
        int startColumn = ResolveAnchoredPasteColumn(header);
        if (startColumn < 0)
            return false;

        int startRow = grid.Items.IndexOf(row);
        if (startRow < 0)
            return false;

        host.UndoService.PushUndoPoint(session, "Pegar cubicación");
        // Evita que OnRowEdited() empuje undo points adicionales por cada celda tocada
        // durante este pegado; ya se registró uno solo que cubre toda la operación.
        hasPendingUndoForEdit = true;

        if (lines.Length == 1 && !lines[0].Contains('\t'))
        {
            ApplyPastedValue(row, startColumn, lines[0].Trim());
            OnRowEdited(row);
            hasPendingUndoForEdit = false;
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
                InitializeSectorRow(targetRow);
                Rows.Add(targetRow);
            }

            for (int c = 0; c < cells.Length; c++)
            {
                int columnIndex = startColumn + c;
                if (columnIndex > 3)
                    break;
                ApplyPastedValue(targetRow, columnIndex, cells[c].Trim());
            }

            EnsureRowInSession(targetRow);
            TryAutoResolveFromPriceBank(targetRow);
            targetRow.RefreshDisplayProperties();
            cubicacionPresenter.AfterRowEdited(targetRow.Source);
            imported++;
        }

        hasPendingUndoForEdit = false;
        if (imported > 0)
        {
            if (SelectedRow != null)
                RightPanel.LoadRow(SelectedRow);
            ScheduleRefreshTotals();
            ValidateRows();
            UpdatePartidaCount(selectedPartida);
            NotifyCubicacionSummaryChanged();
            MarkDirty();
            OnPropertyChanged(nameof(IsEmpty));
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }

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
                    row.Source.QtyExpressions = Array.Empty<string>();
                }
                else if (decimal.TryParse(value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var qty))
                    row.Cantidad = qty;
                else if (string.IsNullOrWhiteSpace(value))
                    row.Cantidad = 0m;
                break;
        }
    }

    internal static int ResolveAnchoredPasteColumn(string header)
    {
        var key = NormalizePasteHeader(header);
        return key switch
        {
            "CODIGO" => 0,
            "DESCRIPCION" => 1,
            "UD" => 2,
            "CANT" or "CANTIDAD" => 3,
            _ => -1
        };
    }

    private static string NormalizePasteHeader(string header)
    {
        var normalized = header.Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public CubicacionClipboardParseResult ParseClipboardText(string text)
        => CubicacionClipboardService.ParseExcelText(text);

    public void ApplyClipboardRows(IEnumerable<CubicacionClipboardRow> rows)
    {
        if (session.IsReadOnly || selectedPartida == null || !selectedPartida.EsPartida) return;

        host.UndoService.PushUndoPoint(session, $"Pegar {rows.Count(r => !r.IsRejected)} recurso(s)");

        foreach (var cr in rows.Where(r => !r.IsRejected))
        {
            var row = new CubicacionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                ItemId = selectedPartida.Id,
                Tipo = "MAT",
                Area = "General",
                Codigo = cr.Codigo ?? "",
                Descripcion = cr.Descripcion ?? "",
                Unidad = cr.Unidad ?? "",
                Cantidad = CubicacionClipboardService.ParseCantidad(cr.CantidadRaw)
            };

            if (!string.IsNullOrWhiteSpace(cr.CantidadRaw) &&
                QuantityFormulaService.IsFormulaLike(cr.CantidadRaw))
            {
                row.TotalExpression = cr.CantidadRaw;
                row.Cantidad = querySvc.EvaluateStoredExpressions(session, row);
            }

            session.Cubicacion.Add(row);
            var vm = new CubicacionRowVm(row);
            InitializeSectorRow(vm);
            Rows.Add(vm);
            // Este camino de pegado (vista previa) no pasaba por OnRowEdited, así que a
            // diferencia del pegado directo/anclado nunca completaba Descripción/MAT UF/MO
            // UF desde el catálogo o el Banco de Precios cuando solo se pegaba código+cant.
            TryAutoResolveFromPriceBank(vm);
        }

        MarkDirty();
        ScheduleRefreshTotals();
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
        ValidateRows();
    }
}

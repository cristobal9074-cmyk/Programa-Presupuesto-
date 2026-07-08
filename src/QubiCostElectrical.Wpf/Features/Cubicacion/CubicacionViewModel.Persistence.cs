using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    public async Task SaveAsync()
    {
        if (!host.ProjectWorkspace.HasOpenProject) return;
        if (session.IsReadOnly)
        {
            WpfDialogService.Warning("Guardar", "El proyecto está en solo lectura. Abra una copia escribible para guardar cambios.");
            return;
        }
        SaveStatusText = "Guardando…";
        try
        {
            await host.ProjectWorkspace.SaveAsync();
            MarkClean();
            shell.RefreshChrome();
        }
        catch (Exception ex)
        {
            AppLog.Error("Cubicacion", "Falló el guardado desde Cubicación", ex);
            SaveStatusText = "No se pudo guardar. Reintenta y, si persiste, revisa el log para identificar el problema.";
            WpfDialogService.Error("Guardar", OperationFailureMessages.ToUserMessage(ex));
        }
    }

    private void MarkDirty()
    {
        if (session.IsReadOnly)
            return;
        HasPendingChanges = true;
        SaveStatusText = "Cambios sin guardar";
        NotifyCubicacionSummaryChanged();
        using (SuppressSessionReload())
            session.MarkDirty("cubicacion");
    }

    private void MarkClean()
    {
        HasPendingChanges = false;
        SaveStatusText = $"Guardado a las {AppClock.Now:HH:mm}";
        NotifyCubicacionSummaryChanged();
    }

    private void NotifyCubicacionSummaryChanged()
    {
        OnPropertyChanged(nameof(PartidaEstadoText));
        OnPropertyChanged(nameof(PartidaResumenText));
    }

    private void UpdatePartidaCount(PartidaListItemVm? partida)
    {
        if (partida == null || !ReferenceEquals(partida, selectedPartida)) return;
        // Rows ya está filtrado a la partida activa, evita re-escanear toda la sesión.
        partida.RecursoCount = Rows.Count(r => r.HasContent);
    }

    public void ValidateRows()
    {
        var materialesPorCodigo = GetValidationMaterialesIndex();
        foreach (var row in Rows)
            ApplyValidation(row, materialesPorCodigo);
    }

    // Revalida SOLO la fila tocada. Cada edición de celda (una tecla, un sector, un pegado de
    // una celda) llamaba a ValidateRows() completo — reconstruir el índice de materiales y
    // revalidar TODAS las filas de la partida en cada tecleo era la causa principal de la
    // lentitud reportada. La validación de una fila es independiente de las demás (no hay
    // reglas cruzadas entre filas), así que esto es seguro y no cambia ningún resultado.
    internal void ValidateRow(CubicacionRowVm row)
        => ApplyValidation(row, GetValidationMaterialesIndex());

    internal IReadOnlyDictionary<string, MaterialRow> GetValidationMaterialesIndex()
        => validationMaterialesIndex ??= cubicacionPresenter.BuildMaterialesIndex();

    private void ApplyValidation(CubicacionRowVm row, IReadOnlyDictionary<string, MaterialRow> materialesPorCodigo)
    {
        var validation = cubicacionPresenter.ValidateRow(row.Source, materialesPorCodigo);
        row.ApplyCellValidation(validation.CodigoError, null, validation.CantidadError, null, null);
        row.HasError = validation.HasError;
        row.ErrorMessage = validation.ErrorMessage;
        row.PrecioVencido = validation.PrecioVencido;
    }

    public void OnRowEdited(CubicacionRowVm row)
    {
        if (session.IsReadOnly)
            return;
        EnsureRowInSession(row);
        TryAutoResolveFromPriceBank(row);
        if (!hasPendingUndoForEdit)
        {
            host.UndoService.PushUndoPoint(session, $"Editar {row.Codigo}");
            hasPendingUndoForEdit = true;
        }
        row.RefreshDisplayProperties();
        cubicacionPresenter.AfterRowEdited(row.Source);
        if (ReferenceEquals(SelectedRow, row))
            RightPanel.LoadRow(row);
        ScheduleRefreshTotals();
        ValidateRow(row);
        UpdatePartidaCount(selectedPartida);
        NotifyCubicacionSummaryChanged();
        MarkDirty();
        OnPropertyChanged(nameof(IsEmpty));
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    private void AplicarConjunto()
    {
        if (session.IsReadOnly || selectedPartida == null || !selectedPartida.EsPartida) return;
        if (session.ConjuntosElectricos.Count == 0)
        {
            WpfDialogService.Info("Sin conjuntos", "No hay conjuntos eléctricos definidos en este proyecto.");
            return;
        }

        var dialog = new ConjuntoPickerDialog(session.ConjuntosElectricos);
        if (dialog.ShowDialog() != true || dialog.SelectedConjunto == null) return;

        var partida = session.Itemizado.FirstOrDefault(i =>
            string.Equals(i.Id, selectedPartida.Id, StringComparison.OrdinalIgnoreCase));
        if (partida == null) return;

        host.UndoService.PushUndoPoint(session, $"Aplicar conjunto eléctrico");

        if (dialog.Reemplazar)
            cubicacionPresenter.DeleteRows(
                session.Cubicacion
                    .Where(c => string.Equals(c.ItemId, selectedPartida.Id, StringComparison.OrdinalIgnoreCase))
                    .Select(c => c.Id)
                    .ToList());

        var result = conjuntoService.ExpandToCubicacion(dialog.SelectedConjunto, partida, session.Materiales);
        foreach (var row in result.Rows)
            session.Cubicacion.Add(row);

        // Se cambia la composición de filas (borrar+agregar), así que el reload explícito de
        // abajo es necesario; se suprime solo el eco automático que dispararía MarkDirty.
        using (SuppressSessionReload())
            session.MarkDirty("cubicacion");
        LoadCubicacionRows();

        if (result.Warnings.Count > 0)
            WpfDialogService.Info("Conjunto aplicado con advertencias",
                string.Join("\n", result.Warnings));
    }

    internal void SyncGridRowSelection(IEnumerable<CubicacionRowVm> selected)
    {
        var set = selected.ToHashSet();
        foreach (var row in Rows)
            row.IsSelected = set.Contains(row);

        if (set.Count == 0 && SelectedRow != null)
            SelectedRow.IsSelected = true;

        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }
}

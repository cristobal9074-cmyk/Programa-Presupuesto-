using System;
using System.Collections.Generic;
using System.Linq;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    private void AddRow()
    {
        if (!CanEdit || selectedPartida == null || !selectedPartida.EsPartida) return;

        host.UndoService.PushUndoPoint(session, $"Agregar recurso");

        var row = new CubicacionRow
        {
            Id = Guid.NewGuid().ToString("N"),
            ItemId = selectedPartida.Id,
            Tipo = "MAT",
            Area = "General"
        };
        session.Cubicacion.Add(row);

        var vm = new CubicacionRowVm(row);
        Rows.Add(vm);
        SelectedRow = vm;
        hasPendingUndoForEdit = false;
        MarkDirty();
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
    }

    private void DeleteSelectedRows()
    {
        if (!CanEdit)
            return;
        var toDelete = Rows.Where(r => r.IsSelected).ToList();
        if (toDelete.Count == 0 && SelectedRow != null)
            toDelete.Add(SelectedRow);

        toDelete = toDelete.Where(r => r.IsSessionBacked || r.HasContent).Distinct().ToList();
        if (toDelete.Count == 0)
            return;

        string msg = toDelete.Count == 1
            ? $"¿Eliminar el recurso '{toDelete[0].Descripcion}'?"
            : $"¿Eliminar {toDelete.Count} recursos seleccionados?";

        if (!WpfDialogService.Confirm("Eliminar recursos", msg, isWarning: true))
            return;

        host.UndoService.PushUndoPoint(session, $"Eliminar {toDelete.Count} recurso(s)");

        foreach (var vm in toDelete)
        {
            if (vm.IsSessionBacked)
                cubicacionPresenter.DeleteRows([vm.Id]);

            Rows.Remove(vm);
        }

        EnsurePaddingRows();

        if (ReferenceEquals(SelectedRow, null) || toDelete.Contains(SelectedRow))
            SelectedRow = Rows.FirstOrDefault();

        hasPendingUndoForEdit = false;
        MarkDirty();
        ScheduleRefreshTotals();
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
    }

    private void DuplicateSelectedRow()
    {
        if (!CanEdit)
            return;
        var src = Rows.FirstOrDefault(r => r.IsSelected) ?? SelectedRow;
        if (src == null || selectedPartida == null) return;

        host.UndoService.PushUndoPoint(session, $"Duplicar {src.Codigo}");

        var clone = cubSvc.CloneRowForItem(src.Source, selectedPartida.Id);
        int idx = session.Cubicacion.IndexOf(src.Source);
        session.Cubicacion.Insert(idx + 1, clone);

        var cloneVm = new CubicacionRowVm(clone);
        InitializeSectorRow(cloneVm);
        int vmIdx = Rows.IndexOf(src);
        Rows.Insert(vmIdx + 1, cloneVm);
        SelectedRow = cloneVm;
        hasPendingUndoForEdit = false;
        MarkDirty();
        ScheduleRefreshTotals();
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
    }

    private void MoveSelectedRow(int direction)
    {
        if (!CanEdit)
            return;
        var src = SelectedRow;
        if (src == null || selectedPartida == null) return;

        int vmIdx = Rows.IndexOf(src);
        int newVmIdx = vmIdx + direction;
        if (newVmIdx < 0 || newVmIdx >= Rows.Count) return;

        host.UndoService.PushUndoPoint(session, $"Mover {src.Codigo}");

        // Intercambiar posiciones solo entre índices globales que pertenecen a esta partida:
        // AddRow siempre agrega al final de session.Cubicacion, por lo que las filas de una
        // misma partida no son necesariamente contiguas en la lista global. Intercambiar con
        // el vecino global directo (en vez del vecino dentro de la partida) podía no mover nada
        // en términos del orden persistido y revertirse silenciosamente al recargar.
        var partidaIndices = new List<int>();
        for (int i = 0; i < session.Cubicacion.Count; i++)
        {
            if (string.Equals(session.Cubicacion[i].ItemId, selectedPartida.Id, StringComparison.OrdinalIgnoreCase))
                partidaIndices.Add(i);
        }
        int posInPartida = partidaIndices.IndexOf(session.Cubicacion.IndexOf(src.Source));
        int newPosInPartida = posInPartida + direction;
        if (posInPartida < 0 || newPosInPartida < 0 || newPosInPartida >= partidaIndices.Count) return;

        int sessionIdx = partidaIndices[posInPartida];
        int swapWithIdx = partidaIndices[newPosInPartida];
        (session.Cubicacion[sessionIdx], session.Cubicacion[swapWithIdx]) =
            (session.Cubicacion[swapWithIdx], session.Cubicacion[sessionIdx]);

        Rows.RemoveAt(vmIdx);
        Rows.Insert(newVmIdx, src);
        // SelectedRow ya apuntaba a src (misma referencia): el setter no vuelve a disparar
        // RightPanel.LoadRow por igualdad de referencia, así que se refresca explícitamente
        // (relevante para el comentario de celda, cuya posición visual pudo cambiar).
        SelectedRow = src;
        RightPanel.LoadRow(src);
        hasPendingUndoForEdit = false;
        MarkDirty();
    }

    private bool CanMoveRow(int direction)
    {
        if (SelectedRow == null) return false;
        int idx = Rows.IndexOf(SelectedRow);
        return direction == -1 ? idx > 0 : idx < Rows.Count - 1;
    }

    private void ApplyMaterial(MaterialRow? material)
    {
        if (!CanEdit || material == null || SelectedRow == null) return;
        host.UndoService.PushUndoPoint(session, $"Aplicar material {material.Codigo}");
        cubSvc.ApplyMaterial(SelectedRow.Source, material);
        SelectedRow.Codigo = material.Codigo;
        SelectedRow.Descripcion = material.Descripcion;
        SelectedRow.Unidad = material.Unidad;
        SelectedRow.MatUf = material.MatUf;
        SelectedRow.MoUf = material.MoUf;
        SelectedRow.Tipo = string.Equals(material.Categoria, "Equipo", StringComparison.OrdinalIgnoreCase) ? "EQ" : "MAT";
        AutocompleteVisible = false;
        RightPanel.LoadRow(SelectedRow);
        ScheduleRefreshTotals();
        ValidateRows();
        MarkDirty();
        NotifyCubicacionSummaryChanged();
    }

    private void EnsureRowInSession(CubicacionRowVm row)
    {
        if (row.IsSessionBacked)
            return;

        if (!session.Cubicacion.Contains(row.Source))
            session.Cubicacion.Add(row.Source);

        row.IsSessionBacked = true;
    }

    private void EnsurePaddingRows()
    {
        if (selectedPartida == null || !selectedPartida.EsPartida)
            return;

        while (Rows.Count < MinVisibleRows)
        {
            var row = new CubicacionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                ItemId = selectedPartida.Id,
                Tipo = "MAT",
                Area = "General"
            };

            var vm = new CubicacionRowVm(row, isSessionBacked: false);
            InitializeSectorRow(vm);
            Rows.Add(vm);
        }
    }
}

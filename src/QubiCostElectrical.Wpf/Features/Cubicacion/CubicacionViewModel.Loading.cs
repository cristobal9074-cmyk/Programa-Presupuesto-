using System;
using System.Collections.Generic;
using System.Linq;
using QubiCostElectrical;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    private void LoadPartidas()
    {
        Partidas.Clear();
        FilteredPartidas.Clear();

        // Precalcular conteos O(n) en vez de O(n*m) para evitar congelamiento en proyectos grandes.
        var countByItemId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in session.Cubicacion)
        {
            if (string.IsNullOrWhiteSpace(r.ItemId)) continue;
            if (!string.IsNullOrWhiteSpace(r.Codigo) || r.Cantidad != 0m)
            {
                countByItemId.TryGetValue(r.ItemId, out int current);
                countByItemId[r.ItemId] = current + 1;
            }
        }

        foreach (var item in session.Itemizado)
        {
            if (item.EsTitulo)
            {
                Partidas.Add(new PartidaListItemVm(item, 0));
                continue;
            }

            int count = countByItemId.GetValueOrDefault(item.Id ?? "", 0);
            Partidas.Add(new PartidaListItemVm(item, count));
        }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        FilteredPartidas.Clear();
        string f = (partidaFilter ?? "").Trim().ToLowerInvariant();
        foreach (var p in Partidas)
        {
            bool match = string.IsNullOrEmpty(f)
                || p.Descripcion.Contains(f, StringComparison.OrdinalIgnoreCase)
                || p.Codigo.Contains(f, StringComparison.OrdinalIgnoreCase);
            if (match) FilteredPartidas.Add(p);
        }
    }

    private void SelectFirstPartida()
    {
        var first = Partidas.FirstOrDefault(p => p.EsPartida && !p.ExcluidoCubicacion)
            ?? Partidas.FirstOrDefault(p => p.EsPartida);
        if (first != null) SelectPartida(first);
    }

    public void SelectPartida(PartidaListItemVm partida)
    {
        SelectedPartida = partida;
        if (session.PendingTakeoffNavigation != null
            && string.Equals(session.PendingTakeoffNavigation.ItemId, partida.Id, StringComparison.OrdinalIgnoreCase))
        {
            session.PendingTakeoffNavigation = null;
        }
    }

    private void LoadCubicacionRows()
    {
        Rows.Clear();
        SelectedRow = null;
        FormulaBarText = "";
        NotifyCubicacionSummaryChanged();

        if (selectedPartida == null || !selectedPartida.EsPartida)
        {
            OnPropertyChanged(nameof(IsEmpty));
            ScheduleRefreshTotals();
            return;
        }

        hasPendingUndoForEdit = false;
        IsLoading = true;

        // Recalcular fórmulas solo de esta partida antes de mostrar (RecalculateAll recorría
        // todo el proyecto y podía congelar la UI en proyectos grandes).
        querySvc.RecalculateForItem(session, selectedPartida.Id);

        var sourceRows = cubSvc.GetRowsForItem(session.Cubicacion, selectedPartida.Id);
        foreach (var r in sourceRows)
        {
            var vm = new CubicacionRowVm(r);
            InitializeSectorRow(vm);
            Rows.Add(vm);
        }

        // Casillas visuales estilo Excel — no persistir en sesión hasta que el usuario edite.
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

        ValidateRows();
        IsLoading = false;
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        ScheduleRefreshTotals();
        UpdatePartidaCount(selectedPartida);
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        RefreshSectorWindow();
    }
}

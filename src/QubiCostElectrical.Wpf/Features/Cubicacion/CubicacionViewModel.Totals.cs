using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel
{
    private CancellationTokenSource? totalsRefreshCts;

    public void ScheduleRefreshTotals()
    {
        totalsRefreshCts?.Cancel();
        totalsRefreshCts?.Dispose();
        totalsRefreshCts = new CancellationTokenSource();
        var token = totalsRefreshCts.Token;
        _ = RefreshTotalsAsync(token);
    }

    private async Task RefreshTotalsAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(120, token);
            if (token.IsCancellationRequested || selectedPartida == null || !selectedPartida.EsPartida)
                return;

            string partidaId = selectedPartida.Id;
            var rows = Rows.Where(IsRowRelevantForTotals).Select(r => r.Source).ToList();

            var totals = await Task.Run(() =>
                cubicacionPresenter.CalculatePartidaTotals(partidaId, rows), token);

            if (token.IsCancellationRequested)
                return;

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                TotalMateriales = totals.Materiales;
                TotalManoObra = totals.ManoObra;
                TotalCostoDirecto = totals.CostoDirecto;
                PrecioUnitario = totals.PrecioUnitario;
                TotalPartida = totals.TotalPartida;
                NotifyCubicacionSummaryChanged();
            });
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void RefreshTotals()
    {
        if (selectedPartida == null || !selectedPartida.EsPartida)
        {
            TotalMateriales = 0; TotalManoObra = 0;
            TotalCostoDirecto = 0; PrecioUnitario = 0; TotalPartida = 0;
            return;
        }

        var totals = cubicacionPresenter.CalculatePartidaTotals(
            selectedPartida.Id,
            Rows.Where(IsRowRelevantForTotals).Select(r => r.Source).ToList());

        TotalMateriales = totals.Materiales;
        TotalManoObra = totals.ManoObra;
        TotalCostoDirecto = totals.CostoDirecto;
        PrecioUnitario = totals.PrecioUnitario;
        TotalPartida = totals.TotalPartida;
    }

    // Compartido con RefreshTotalsAsync para que ambos caminos calculen sobre el mismo
    // conjunto de filas y no den totales distintos según cuál se dispare.
    internal static bool IsRowRelevantForTotals(CubicacionRowVm r) =>
        !string.IsNullOrWhiteSpace(r.Codigo) || !string.IsNullOrWhiteSpace(r.Descripcion)
        || r.Cantidad != 0m || r.MatUf != 0m || r.MoUf != 0m;
}

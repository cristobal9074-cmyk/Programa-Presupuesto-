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
}

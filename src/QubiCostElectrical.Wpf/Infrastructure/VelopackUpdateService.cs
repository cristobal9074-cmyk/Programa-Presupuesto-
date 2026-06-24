using Velopack;

namespace QubiCostElectrical.Wpf.Infrastructure;

/// <summary>
/// Verifica y aplica actualizaciones de Velopack desde un feed local o remoto.
/// Solo opera cuando la aplicación está instalada via Velopack (no en ejecución directa).
/// </summary>
internal sealed class VelopackUpdateService
{
    private readonly string releasesSource;

    internal VelopackUpdateService(string releasesSource)
    {
        this.releasesSource = releasesSource;
    }

    private UpdateManager CreateManager() => new(releasesSource);

    internal bool IsInstalled => CreateManager().IsInstalled;

    internal async Task<UpdateInfo?> CheckForUpdatesAsync()
    {
        var mgr = CreateManager();
        if (!mgr.IsInstalled) return null;
        return await mgr.CheckForUpdatesAsync();
    }

    internal async Task<bool> DownloadAndApplyUpdateAsync(UpdateInfo update)
    {
        var mgr = CreateManager();
        if (!mgr.IsInstalled) return false;
        await mgr.DownloadUpdatesAsync(update);
        mgr.ApplyUpdatesAndRestart(update);
        return true;
    }
}

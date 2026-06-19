namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ApuAutoSyncService apuAutoSync = null!;

    private void InitializeApuAutoSync()
    {
        apuAutoSync = new ApuAutoSyncService(this);
    }
}

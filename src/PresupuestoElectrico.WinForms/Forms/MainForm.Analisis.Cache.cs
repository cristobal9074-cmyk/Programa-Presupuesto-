namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void InvalidateAnalisisDatasetCaches() => exportShell?.InvalidateAnalisisDatasetCaches();
}

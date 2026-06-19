namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private FinalReviewNavigationService finalReviewNavigation = null!;

    private void InitializeFinalReviewNavigation()
        => finalReviewNavigation = new FinalReviewNavigationService(this);
}

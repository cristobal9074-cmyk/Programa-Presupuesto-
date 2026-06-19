namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ContextualTooltipsService contextualTooltips = null!;

    internal static ToolTip CreateShellToolTip(string title)
        => ContextualTooltipsService.CreateShellToolTip(title);

    private void InitializeContextualTooltips()
        => contextualTooltips = new ContextualTooltipsService(this);

    private void DisposeContextualToolTips()
        => contextualTooltips.Dispose();
}

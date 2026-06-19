namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ShellUiService shellUi = null!;

    private void InitializeShellUi()
    {
        shellUi = new ShellUiService(this);
        shellUi.InstallReadableTextLayoutGuard();
    }
}

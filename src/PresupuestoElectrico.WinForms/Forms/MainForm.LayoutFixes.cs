using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void SafeBeginInvoke(Action action, Control? owner = null)
        => shellUi.SafeBeginInvoke(action, owner);

    private void InstallReadableTextLayoutGuard()
        => shellUi.InstallReadableTextLayoutGuard();

    private void ApplyReadableTextLayout()
        => shellUi.ApplyReadableTextLayout();

    private static void ApplyReadableTextLayoutTo(Control root)
        => ShellUiService.ApplyReadableTextLayoutTo(root);

    private void ApplyCubicacionReadableLayout()
        => shellUi.ApplyCubicacionReadableLayout();
}

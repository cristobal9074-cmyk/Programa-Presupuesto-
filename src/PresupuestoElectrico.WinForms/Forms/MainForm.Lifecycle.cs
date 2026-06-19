using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    /// <summary>
    /// Hist.: Controls.Clear() por sí solo desancla controles pero no garantiza Dispose.
    /// Este método corta fugas de event handlers/lambdas al navegar entre pantallas.
    /// </summary>
    private void ClearWorkspaceControls()
    {
        pageNavigator?.ReleaseWorkspaceReference();
        WorkspaceControlLifecycle.ClearAndDispose(workspace);
    }

    private void ClearControls(Control? host)
    {
        WorkspaceControlLifecycle.ClearAndDispose(host);
    }

    private void DisposeRootControls()
    {
        var old = Controls.Cast<Control>().ToArray();
        Controls.Clear();
        foreach (var control in old)
        {
            try { control.Dispose(); }
            catch { /* cierre defensivo del shell anterior */ }
        }
    }
}

using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface ICubicacionPageHost
{
    void PushUndoPoint(string description);
    void MarkProjectDirty(params string[] scopes);
    void ReportError(Exception ex, string context, bool showUser);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
    void Navigate(NavigationPage page);
    void NotifyCubicacionGridCreated(DataGridView grid);
}

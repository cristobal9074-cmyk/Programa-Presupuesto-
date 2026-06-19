using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IRevisionPageHost
{
    Form OwnerForm { get; }
    void PushUndoPoint(string description);
    void SetStatus(string text);
    void Navigate(NavigationPage page);
    void ReportError(Exception ex, string context, bool showUser = true);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
}

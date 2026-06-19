using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IConjuntosPageHost
{
    Form OwnerForm { get; }
    void PushUndoPoint(string description);
    void SetStatus(string text);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
    void ReportError(Exception ex, string context, bool showUser = true);
    void MarkProjectDirty(params string[] scopes);
    void Navigate(NavigationPage page);
}

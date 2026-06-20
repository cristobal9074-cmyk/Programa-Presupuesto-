using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IOrdenesCambioPageHost
{
    Form OwnerForm { get; }
    void PushUndoPoint(string description);
    void SetStatus(string text);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
    void ReportError(Exception ex, string context, bool showUser = true);
    void MarkProjectDirty(params string[] scopes);
    string UserDisplayName();
    bool Confirm(string title, string message, bool warning = true);
}

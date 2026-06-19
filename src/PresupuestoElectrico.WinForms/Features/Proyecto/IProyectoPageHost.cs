using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IProyectoPageHost
{
    Form OwnerForm { get; }
    void Navigate(NavigationPage page);
    void PushUndoPoint(string description);
    void MarkProjectDirty(params string[] scopes);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
    bool Confirm(string title, string message, bool warning = false);
    string UserDisplayName();
}

using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IItemizadoPageHost
{
    Form OwnerForm { get; }
    void PushUndoPoint(string description);
    void MarkProjectDirty(params string[] scopes);
    void SetStatus(string text);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
    void ReportError(Exception ex, string context, bool showUser = true);
    void Navigate(NavigationPage page);
    bool Confirm(string title, string message, bool warning = false);
    string? PickItemizadoExcelFile();
}

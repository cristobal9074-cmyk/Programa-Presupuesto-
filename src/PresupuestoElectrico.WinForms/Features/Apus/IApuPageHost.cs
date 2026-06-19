using System;

namespace PresupuestoElectrico;

public interface IApuPageHost
{
    void PushUndoPoint(string description);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
    void MarkProjectDirty(params string[] scopes);
    void SetStatus(string text);
    void ReportError(Exception ex, string context, bool showUser = true);
}

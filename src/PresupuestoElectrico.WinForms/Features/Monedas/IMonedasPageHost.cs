namespace PresupuestoElectrico;

public interface IMonedasPageHost
{
    void PushUndoPoint(string description);
    void MarkProjectDirty(params string[] scopes);
    void RefreshChrome();
    void SetStatus(string text);
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
}

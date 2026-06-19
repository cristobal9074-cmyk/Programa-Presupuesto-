namespace PresupuestoElectrico;

public interface IMonedasPageHost
{
    void PushUndoPoint(string description);
    void MarkProjectDirty(params string[] scopes);
    void RefreshChrome();
    void SetStatus(string text);
}

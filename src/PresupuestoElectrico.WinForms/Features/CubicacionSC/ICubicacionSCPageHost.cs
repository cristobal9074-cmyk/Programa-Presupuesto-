namespace PresupuestoElectrico;

public interface ICubicacionSCPageHost
{
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
    void MarkProjectDirty(params string[] scopes);
}

namespace PresupuestoElectrico;

public interface IStatusService
{
    void SetStatus(string text);
    void SetStatusFormat(string format, params object[] args);
    void ClearStatus();
}

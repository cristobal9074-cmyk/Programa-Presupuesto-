using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IUserNotifier
{
    void Info(string title, string message);
    void Warn(string title, string message);
    void Error(string title, string message);
}

public interface IDiagnosticLogger
{
    void LogInfo(string area, string message);
    void LogWarning(string area, string message);
    void LogError(string area, Exception exception);
}

/// <summary>
/// Hist.: separa notificación al usuario de logging técnico.
/// Info/Warn van al toast; Error sigue como diálogo porque requiere lectura activa.
/// </summary>
public sealed class WinFormsUserNotifier : IUserNotifier
{
    public void Info(string title, string message) => AppToast.ShowInfo(message);
    public void Warn(string title, string message) => AppToast.ShowWarning($"{title}: {message}");
    public void Error(string title, string message) => MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
}

public sealed class TraceDiagnosticLogger : IDiagnosticLogger
{
    public void LogInfo(string area, string message) => Trace.TraceInformation($"[{area}] {message}");
    public void LogWarning(string area, string message) => Trace.TraceWarning($"[{area}] {message}");
    public void LogError(string area, Exception exception) => Trace.TraceError($"[{area}] {exception}");
}

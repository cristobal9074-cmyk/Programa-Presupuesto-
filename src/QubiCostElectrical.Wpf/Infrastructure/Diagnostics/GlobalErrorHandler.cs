using System.Diagnostics;
using System.IO;
using System.Windows;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Controls;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Infrastructure.Diagnostics;

public static class GlobalErrorHandler
{
    private static IAppLogger? logger;

    public static void Initialize()
    {
        logger = WpfAppHost.Logger;
        Application.Current.DispatcherUnhandledException += OnDispatcherUnhandled;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandled;
        TaskScheduler.UnobservedTaskException += OnTaskUnobserved;
    }

    public static void Shutdown()
    {
        Application.Current.DispatcherUnhandledException -= OnDispatcherUnhandled;
        AppDomain.CurrentDomain.UnhandledException -= OnAppDomainUnhandled;
        TaskScheduler.UnobservedTaskException -= OnTaskUnobserved;
    }

    private static void OnDispatcherUnhandled(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        var errorId = logger?.Critical("Dispatcher", "Excepción no controlada en dispatcher", e.Exception) ?? "";
        var recoverable = IsRecoverable(e.Exception);

        var result = ShowErrorDialog(
            "Error inesperado",
            "Ocurrió un error inesperado en la interfaz.",
            errorId,
            e.Exception,
            recoverable);

        switch (result)
        {
            case ErrorAction.Retry when recoverable:
                e.Handled = true;
                break;
            case ErrorAction.SaveAs:
                e.Handled = true;
                TrySaveAs(e.Exception);
                break;
            case ErrorAction.OpenLogs:
                e.Handled = true;
                OpenLogsFolder();
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    private static void OnAppDomainUnhandled(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            logger?.Critical("AppDomain", "Error crítico no controlado", ex);
        }

        ShowErrorDialog(
            "Error crítico",
            "La aplicación debe cerrarse debido a un error crítico.",
            "",
            e.ExceptionObject as Exception,
            allowRetry: false);

        OpenLogsFolder();
    }

    private static void OnTaskUnobserved(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        var ex = e.Exception;
        logger?.Error("TaskScheduler", "Excepción no observada en tarea", ex);
        e.SetObserved();
    }

    private static ErrorAction ShowErrorDialog(string title, string message, string errorId, Exception? ex, bool allowRetry)
    {
        var msg = message;
        if (!string.IsNullOrEmpty(errorId))
            msg += $"\n\nID de error: {errorId}";

        if (ex != null && !string.IsNullOrEmpty(ex.Message))
            msg += $"\n\nDetalle: {OperationFailureMessages.ToUserMessage(ex)}";

        if (allowRetry)
        {
            var result = AppMessageDialog.Show(
                title,
                msg,
                primaryText: "Reintentar",
                secondaryText: "Guardar como...",
                cancelText: "Cerrar",
                isError: true);

            return result switch
            {
                AppMessageDialogResult.Primary => ErrorAction.Retry,
                AppMessageDialogResult.Secondary => ErrorAction.SaveAs,
                _ => ErrorAction.Close
            };
        }

        if (!string.IsNullOrEmpty(errorId))
        {
            var result = AppMessageDialog.Show(
                title,
                msg,
                primaryText: "Aceptar",
                secondaryText: "Abrir carpeta de logs",
                isError: true);

            return result == AppMessageDialogResult.Secondary
                ? ErrorAction.OpenLogs
                : ErrorAction.Close;
        }

        WpfDialogService.ErrorModal(title, msg);
        return ErrorAction.Close;
    }

    private static bool IsRecoverable(Exception ex)
    {
        return ex is IOException
            or UnauthorizedAccessException
            or OperationCanceledException;
    }

    private static void TrySaveAs(Exception? ex)
    {
        try
        {
            var host = WpfAppHost.Current;
            if (host.Session.IsDirty)
            {
                var path = WpfAppHost.Current.FileDialog.PromptSaveFile(
                    "Guardar proyecto como", $"{host.Session.ProjectInfo.Nombre}{ProjectFileTypes.CurrentExtension}",
                    $"Proyecto Qubi Cost Electrical (*{ProjectFileTypes.CurrentExtension})|*{ProjectFileTypes.CurrentExtension}");
                if (path != null)
                {
                    _ = host.ProjectWorkspace.SaveAsAsync(path);
                }
            }
        }
        catch (Exception saveEx)
        {
            logger?.Error("GlobalErrorHandler", "No se pudo ofrecer Guardar como", saveEx);
        }
    }

    private static void OpenLogsFolder()
    {
        try
        {
            var folder = new LogConfiguration().LogsFolderPath();
            if (Directory.Exists(folder))
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch { }
    }

    private enum ErrorAction { Retry, SaveAs, OpenLogs, Close }
}

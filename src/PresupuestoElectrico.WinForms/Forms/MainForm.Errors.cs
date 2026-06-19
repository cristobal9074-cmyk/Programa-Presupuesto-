using System;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ReportHandledException(Exception ex, string context, bool showUser)
    {
        try
        {
            string log = ErrorReporter.Write(ex, context);
            string detail = OperationFailureMessages.ToUserMessage(ex);
            status.Text = $"Aviso: {context}. Log: {log}";

            if (UiErrorPolicy.ShouldNotifyUser(ex, context, showUser))
                ShowToast("No se pudo completar la acción", $"{context}: {detail}", ToastKind.Warning);
        }
        catch (Exception logEx)
        {
            if (showUser)
                ShowToast("No se pudo completar la acción", $"{context}: {ex.Message}. Además no se pudo crear el log: {logEx.Message}", ToastKind.Warning);
        }
    }
}

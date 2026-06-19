using System;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ReportHandledException(Exception ex, string context, bool showUser)
    {
        try
        {
            string log = ErrorReporter.Write(ex, context);
            status.Text = $"Aviso: {context}. Log: {log}";

            if (showUser)
                ShowToast("No se pudo completar la acción", $"{context}: {ex.Message}", ToastKind.Warning);
        }
        catch (Exception logEx)
        {
            if (showUser)
                ShowToast("No se pudo completar la acción", $"{context}: {ex.Message}. Además no se pudo crear el log: {logEx.Message}", ToastKind.Warning);
        }
    }
}

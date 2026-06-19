using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        ErrorReporter.Initialize();
        QuestPdfBootstrap.EnsureCommunityLicense();
        ErrorReporter.Info("Aplicación", "Inicio de aplicación");

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ErrorReporter.Show(e.Exception, "Error no controlado de interfaz");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                ErrorReporter.WriteCritical(ex, "Error crítico no controlado");
        };

        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            ErrorReporter.Show(ex, "Inicio de la aplicación");
        }
        finally
        {
            ErrorReporter.Info("Aplicación", "Cierre de aplicación");
            AppTheme.Fonts.DisposeCachedFonts();
            AppTheme.GdiResources.DisposeCachedResources();
        }
    }
}

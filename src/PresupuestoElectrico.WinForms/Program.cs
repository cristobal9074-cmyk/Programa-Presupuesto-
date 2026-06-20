using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Velopack;

namespace PresupuestoElectrico;

internal static class Program
{
    private const string MutexName = "PresupuestoElectricoPRO_SingleInstance";

    [STAThread]
    private static void Main()
    {
        // Velopack debe ejecutarse antes que cualquier otra cosa para procesar
        // los hooks de instalación/desinstalación/actualización del instalador.
        VelopackApp.Build().Run();

        using var mutex = new Mutex(initiallyOwned: true, name: MutexName, out bool createdNew);
        if (!createdNew)
        {
            BringExistingInstanceToFront();
            return;
        }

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

    private static void BringExistingInstanceToFront()
    {
        var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(current.ProcessName))
        {
            if (process.Id == current.Id) continue;
            var hwnd = process.MainWindowHandle;
            if (hwnd == IntPtr.Zero) continue;
            if (NativeMethods.IsIconic(hwnd))
                NativeMethods.ShowWindow(hwnd, 9); // SW_RESTORE
            NativeMethods.SetForegroundWindow(hwnd);
            return;
        }
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    }
}

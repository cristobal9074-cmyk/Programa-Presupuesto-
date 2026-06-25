using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using QubiCostElectrical.Wpf.Infrastructure.Diagnostics;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf;

public partial class App : Application
{
    private const string MutexName = "QubiCostElectrical_SingleInstance";
    private Mutex? mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        mutex = new Mutex(initiallyOwned: true, name: MutexName, out bool createdNew);
        if (!createdNew)
        {
            if (SingleInstanceHandoffService.TryExtractOpenProjectPath(e.Args, out var projectPath))
                SingleInstanceHandoffService.TrySendOpenProjectRequest(projectPath);
            BringExistingToFront();
            mutex.Dispose();
            mutex = null;
            Shutdown();
            return;
        }

        Infrastructure.WpfAppHost.Initialize();
        GlobalErrorHandler.Initialize();
        ApuTemplateSeeder.SeedIfNeeded(new ApuTemplateStore());
        base.OnStartup(e);
        SingleInstanceHandoffService.Start(HandleOpenProjectRequestAsync);

        if (SingleInstanceHandoffService.TryExtractOpenProjectPath(e.Args, out var startupPath))
            Dispatcher.BeginInvoke(new Action(() => _ = HandleOpenProjectRequestAsync(startupPath)));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SingleInstanceHandoffService.Stop();
        mutex?.ReleaseMutex();
        mutex?.Dispose();
        GlobalErrorHandler.Shutdown();
        Infrastructure.WpfAppHost.Logger?.Dispose();
        base.OnExit(e);
    }

    private static void BringExistingToFront()
    {
        var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(current.ProcessName))
        {
            if (process.Id == current.Id) continue;
            var hwnd = process.MainWindowHandle;
            if (hwnd == IntPtr.Zero) continue;
            if (NativeMethods.IsIconic(hwnd))
                NativeMethods.ShowWindow(hwnd, 9);
            NativeMethods.SetForegroundWindow(hwnd);
            return;
        }
    }

    private async Task HandleOpenProjectRequestAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        if (Current?.MainWindow?.DataContext is not IShellNavigationHost shell)
            return;

        await shell.OpenRecentProjectAsync(path);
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

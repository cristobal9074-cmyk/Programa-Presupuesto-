using System.Windows;
using QubiCostElectrical.Wpf.Infrastructure.Diagnostics;

namespace QubiCostElectrical.Wpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Infrastructure.WpfAppHost.Initialize();
        GlobalErrorHandler.Initialize();
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Infrastructure.Diagnostics.GlobalErrorHandler.Shutdown();
        Infrastructure.WpfAppHost.Logger?.Dispose();
        base.OnExit(e);
    }
}

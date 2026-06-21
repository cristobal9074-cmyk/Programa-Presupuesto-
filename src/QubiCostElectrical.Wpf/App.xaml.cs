using System.Windows;

namespace QubiCostElectrical.Wpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Infrastructure.WpfAppHost.Initialize();
        base.OnStartup(e);
    }
}

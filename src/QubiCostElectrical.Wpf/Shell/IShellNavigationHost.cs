using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Navigation;

namespace QubiCostElectrical.Wpf.Shell;

public interface IShellNavigationHost
{
  ShellRoute CurrentRoute { get; }
  bool RequestNavigate(ShellRoute route, bool force = false);
  bool RequestNavigate(ShellRoute route, WorkspaceNavigationContext? context, bool force = false);
  Task OpenProjectAsync();
  Task SaveProjectAsync();
  Task SaveProjectAsAsync();
  void RefreshChrome();
}

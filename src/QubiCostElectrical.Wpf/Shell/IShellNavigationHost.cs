using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Navigation;

namespace QubiCostElectrical.Wpf.Shell;

public interface IShellNavigationHost
{
  ShellRoute CurrentRoute { get; }
  bool RequestNavigate(ShellRoute route, bool force = false);
  bool RequestNavigate(ShellRoute route, WorkspaceNavigationContext? context, bool force = false);
  Task NewProjectAsync();
  Task OpenProjectAsync();
  Task<bool> CloseProjectAsync();
  Task OpenRecentProjectAsync(string path);
  void RemoveRecentProject(string path);
  Task SaveProjectAsync();
  Task SaveProjectAsAsync();
  void RefreshChrome();
}

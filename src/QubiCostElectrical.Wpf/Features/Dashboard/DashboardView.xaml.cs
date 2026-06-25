using System.Windows.Controls;
using System.Windows.Input;

namespace QubiCostElectrical.Wpf.Features.Dashboard;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (DataContext is DashboardViewModel vm)
                vm.Load();
        };
    }

    private void OnRecentProjectsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Selection is handled by WPF; no extra state is required here.
    }

    private void OnRecentProjectsMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        OpenSelectedRecentProject();
        e.Handled = true;
    }

    private void OnRecentProjectsPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        OpenSelectedRecentProject();
        e.Handled = true;
    }

    private void OpenSelectedRecentProject()
    {
        if (DataContext is not DashboardViewModel vm)
            return;

        if (RecentProjectsList.SelectedItem is not DashboardRecentProjectVm project)
            return;

        if (string.IsNullOrWhiteSpace(project.Path))
            return;

        if (vm.OpenRecentProjectCommand.CanExecute(project.Path))
            vm.OpenRecentProjectCommand.Execute(project.Path);
    }
}

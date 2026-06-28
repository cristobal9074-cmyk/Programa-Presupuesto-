using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using QubiCostElectrical.Wpf.Navigation;

namespace QubiCostElectrical.Wpf.Shell;

partial class ShellViewModel
{
    private readonly ObservableCollection<ShellWorkflowStepVm> workflowSteps = new();

    public ObservableCollection<ShellWorkflowStepVm> WorkflowSteps => workflowSteps;

    public bool ShowWorkflowStepper => HasOpenProject && !IsLandingScreen;

    private void RefreshWorkflowSteps()
    {
        workflowSteps.Clear();

        if (!host.ProjectWorkspace.HasOpenProject)
        {
            OnPropertyChanged(nameof(ShowWorkflowStepper));
            return;
        }

        var review = host.Dashboard.BuildAlerts(host.Session.CreateSnapshot());
        var definitions = ShellWorkflowLogic.BuildSteps(
            CurrentRoute,
            review,
            host.Session.ProjectInfo,
            host.Session.Itemizado,
            host.Session.CubicacionSC);

        foreach (var def in definitions)
        {
            var route = def.NavigateRoute;
            workflowSteps.Add(new ShellWorkflowStepVm
            {
                Title = def.Title,
                Detail = def.Detail,
                StepNumber = def.StepNumber,
                IsComplete = def.IsComplete,
                IsActive = def.IsActive,
                IsAuxiliary = def.IsAuxiliary,
                NavigateCommand = new RelayCommand(() => RequestNavigate(route))
            });
        }

        OnPropertyChanged(nameof(ShowWorkflowStepper));
    }
}

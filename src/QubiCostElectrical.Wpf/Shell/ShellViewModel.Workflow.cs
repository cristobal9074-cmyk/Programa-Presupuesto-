using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using QubiCostElectrical.Wpf.Navigation;

namespace QubiCostElectrical.Wpf.Shell;

partial class ShellViewModel
{
    private readonly ObservableCollection<ShellWorkflowStepVm> workflowSteps = new();

    public ObservableCollection<ShellWorkflowStepVm> WorkflowSteps => workflowSteps;

    /// <summary>Módulos de trabajo a pantalla completa (sin context bar ni stepper global).</summary>
    public bool IsWorkstationMode => CurrentRoute switch
    {
        ShellRoute.Itemized => true,
        ShellRoute.Takeoff => true,
        ShellRoute.CubicacionSc => true,
        ShellRoute.Apu => true,
        _ => false
    };

    public bool ShowContextBar => HasOpenProject && !IsLandingScreen && !IsWorkstationMode;

    public bool ShowWorkflowStepper =>
        HasOpenProject && !IsLandingScreen && !IsWorkstationMode && IsWorkflowFlowRoute(CurrentRoute);

    public bool ShowContextPageTitle => CurrentRoute switch
    {
        ShellRoute.Itemized => false,
        ShellRoute.Takeoff => false,
        ShellRoute.Apu => false,
        ShellRoute.Review => false,
        ShellRoute.OfferDocuments => false,
        ShellRoute.Project => false,
        _ => true
    };

    public bool UseCompactPagePadding => CurrentRoute switch
    {
        ShellRoute.Itemized => true,
        ShellRoute.Takeoff => true,
        ShellRoute.Apu => true,
        _ => false
    };

    private static bool IsWorkflowFlowRoute(ShellRoute route) => route switch
    {
        ShellRoute.Project => true,
        ShellRoute.Itemized => true,
        ShellRoute.Takeoff => true,
        ShellRoute.CubicacionSc => true,
        ShellRoute.Apu => true,
        ShellRoute.Quotes => true,
        ShellRoute.Purchases => true,
        ShellRoute.Review => true,
        ShellRoute.OfferDocuments => true,
        _ => false
    };

    private void RefreshWorkflowSteps()
    {
        workflowSteps.Clear();

        if (!host.ProjectWorkspace.HasOpenProject)
        {
            OnPropertyChanged(nameof(ShowWorkflowStepper));
            OnPropertyChanged(nameof(ShowContextBar));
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
        OnPropertyChanged(nameof(ShowContextBar));
    }
}

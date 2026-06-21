using System.Collections.ObjectModel;
using System.Windows.Input;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Dashboard;

public sealed class DashboardKpiCardVm
{
    public string Title { get; init; } = "";
    public string Value { get; init; } = "";
    public string Caption { get; init; } = "";
    public bool IsPrimary { get; init; }
}

public sealed class DashboardWorkflowStepVm
{
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public bool IsComplete { get; init; }
    public bool IsCurrent { get; init; }
}

public sealed class DashboardAlertVm
{
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public string SeverityLabel { get; init; } = "";
    public FinalReviewCategory Category { get; init; }
    public ICommand NavigateCommand { get; init; } = null!;
}

public sealed class DashboardPartidaVm
{
    public string Item { get; init; } = "";
    public string Partida { get; init; } = "";
    public string TotalLabel { get; init; } = "";
}

public sealed class DashboardViewModel : ViewModelBase, IRefreshablePage
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private bool showEmptyState = true;
    private string costMaterials = "—";
    private string costLabor = "—";
    private string costTotal = "—";
    private string costUfM2 = "—";
    private string sensitivityNote = "";

    public DashboardViewModel(IShellNavigationHost shell)
    {
        this.shell = shell;
        host = WpfAppHost.Current;
        KpiCards = new ObservableCollection<DashboardKpiCardVm>();
        WorkflowSteps = new ObservableCollection<DashboardWorkflowStepVm>();
        Alerts = new ObservableCollection<DashboardAlertVm>();
        TopPartidas = new ObservableCollection<DashboardPartidaVm>();

        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
        ContinueTakeoffCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Takeoff), () => !ShowEmptyState);
        GoToProjectCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Project), () => !ShowEmptyState);
        GoToReviewCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Review), () => !ShowEmptyState);
    }

    public ObservableCollection<DashboardKpiCardVm> KpiCards { get; }
    public ObservableCollection<DashboardWorkflowStepVm> WorkflowSteps { get; }
    public ObservableCollection<DashboardAlertVm> Alerts { get; }
    public ObservableCollection<DashboardPartidaVm> TopPartidas { get; }

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set => SetProperty(ref showEmptyState, value);
    }

    public string CostMaterials
    {
        get => costMaterials;
        private set => SetProperty(ref costMaterials, value);
    }

    public string CostLabor
    {
        get => costLabor;
        private set => SetProperty(ref costLabor, value);
    }

    public string CostTotal
    {
        get => costTotal;
        private set => SetProperty(ref costTotal, value);
    }

    public string CostUfM2
    {
        get => costUfM2;
        private set => SetProperty(ref costUfM2, value);
    }

    public string SensitivityNote
    {
        get => sensitivityNote;
        private set => SetProperty(ref sensitivityNote, value);
    }

    public ICommand OpenProjectCommand { get; }
    public ICommand ContinueTakeoffCommand { get; }
    public ICommand GoToProjectCommand { get; }
    public ICommand GoToReviewCommand { get; }

    public void Refresh() => Load();

    public void Load()
    {
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        if (ShowEmptyState)
        {
            KpiCards.Clear();
            WorkflowSteps.Clear();
            Alerts.Clear();
            TopPartidas.Clear();
            CostMaterials = CostLabor = CostTotal = CostUfM2 = "—";
            SensitivityNote = "Abra un proyecto .pepro para ver KPIs y alertas reales.";
            return;
        }

        var state = host.Dashboard.BuildPageState();
        var project = state.Project;
        string FormatMoney(decimal uf) =>
            host.Currency.FormatMoneyFromUf(uf, project.MonedaPresupuesto, project.ValorUfClp, project.TipoCambioUsdClp);

        KpiCards.Clear();
        foreach (var kpi in state.Executive.Kpis)
        {
            string value = kpi.ValueKind switch
            {
                DashboardExecutiveKpiValueKind.Money => FormatMoney(kpi.MoneyValueUf ?? 0m),
                DashboardExecutiveKpiValueKind.ConfigurationHint => "Configurar m²",
                _ => kpi.TextValue ?? ""
            };
            KpiCards.Add(new DashboardKpiCardVm
            {
                Title = kpi.Title,
                Value = value,
                Caption = kpi.Caption,
                IsPrimary = kpi.IsPrimary
            });
        }

        BuildWorkflow(state.Alerts);
        BuildAlerts(state.Alerts);

        CostMaterials = FormatMoney(state.Cost.MaterialesUf);
        CostLabor = FormatMoney(state.Cost.ManoObraUf);
        CostTotal = FormatMoney(state.Cost.TotalVentaUf);
        CostUfM2 = project.MetrosCuadrados > 0
            ? $"{FormatMoney(state.Cost.UfM2)} / m²"
            : "Configure m² en datos del proyecto";
        SensitivityNote = state.Executive.MaterialImpact10Pct > 0
            ? $"Un alza del 10% en materiales impactaría la oferta en {FormatMoney(state.Executive.MaterialImpact10Pct)}."
            : "Sin impacto de sensibilidad calculable con los datos actuales.";

        TopPartidas.Clear();
        foreach (var row in state.Executive.TopPartidas.Take(8))
        {
            TopPartidas.Add(new DashboardPartidaVm
            {
                Item = row.Item,
                Partida = row.Partida,
                TotalLabel = FormatMoney(row.TotalUf)
            });
        }
    }

    private void BuildWorkflow(FinalReviewSummary review)
    {
        var session = host.Session;
        var project = session.ProjectInfo;
        int totalPartidas = session.Itemizado.Count(x => !x.EsTitulo);
        bool hasName = !string.IsNullOrWhiteSpace(project.Nombre) && project.Nombre != "Proyecto sin nombre";
        bool s1 = hasName;
        bool s2 = totalPartidas > 0;
        bool s3 = review.EmptyPartidas == 0 && totalPartidas > 0;
        bool s4 = review.MissingApus == 0 && totalPartidas > 0;
        bool s5 = review.ReadyToExport;
        bool s6 = review.ReadyToExport;

        var steps = new[]
        {
            ("Proyecto", project.Nombre, s1, !s1),
            ("Itemizado", $"{totalPartidas:N0} partidas", s2, s1 && !s2),
            ("Cubicación", $"{Math.Max(0, totalPartidas - review.EmptyPartidas):N0} cubiertas", s3, s2 && !s3),
            ("APU/Costos", $"{Math.Max(0, totalPartidas - review.MissingApus):N0} APUs", s4, s3 && !s4),
            ("Revisión", $"{review.BlockingCount} bloqueantes", s5, s4 && !s5),
            ("Exportar", review.ReadyToExport ? "Listo" : "Bloqueado", s6, s5 && !s6)
        };

        WorkflowSteps.Clear();
        foreach (var (title, detail, complete, current) in steps)
        {
            WorkflowSteps.Add(new DashboardWorkflowStepVm
            {
                Title = title,
                Detail = detail,
                IsComplete = complete,
                IsCurrent = current
            });
        }
    }

    private void BuildAlerts(FinalReviewSummary review)
    {
        Alerts.Clear();
        foreach (var issue in review.Issues.OrderByDescending(x => x.Severity).Take(12))
        {
            var category = issue.Category;
            Alerts.Add(new DashboardAlertVm
            {
                Title = issue.Problem,
                Detail = issue.Recommendation,
                SeverityLabel = issue.Severity.ToString(),
                Category = category,
                NavigateCommand = new RelayCommand(() =>
                {
                    var target = ShellRouteMapper.FromReviewTarget(FinalReviewRouteResolver.Resolve(category));
                    shell.RequestNavigate(target);
                })
            });
        }
    }
}

public interface IRefreshablePage
{
    void Refresh();
}

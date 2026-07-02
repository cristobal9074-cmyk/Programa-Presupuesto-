using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Dashboard;

public enum DashboardProjectStateKind
{
    Draft,
    InProgress,
    Complete,
    Unknown
}

public sealed class DashboardKpiCardVm
{
    public string Title { get; init; } = "";
    public string Value { get; init; } = "";
    public string Caption { get; init; } = "";
    public bool IsPrimary { get; init; }
    public DashboardExecutiveKpiAccent Accent { get; init; }

    public string AccentLabel => Accent switch
    {
        DashboardExecutiveKpiAccent.Primary => "Base",
        DashboardExecutiveKpiAccent.Blue => "Info",
        DashboardExecutiveKpiAccent.Orange => "Atención",
        DashboardExecutiveKpiAccent.RiskHigh => "Crítico",
        DashboardExecutiveKpiAccent.RiskMedium => "Vigilar",
        DashboardExecutiveKpiAccent.RiskLow => "OK",
        _ => "Info"
    };

    public Brush AccentBrush { get; init; } = DashboardKpiBrushes.Blue;
    public Brush AccentSoftBrush { get; init; } = DashboardKpiBrushes.BlueSoft;
}

public sealed class DashboardWorkflowStepVm
{
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public bool IsComplete { get; init; }
    public bool IsCurrent { get; init; }
    public ICommand? NavigateCommand { get; init; }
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

public sealed class DashboardMetricVm
{
    public string Title { get; init; } = "";
    public string Value { get; init; } = "";
    public string Caption { get; init; } = "";
    public Brush AccentBrush { get; init; } = DashboardKpiBrushes.Blue;
    public Brush AccentSoftBrush { get; init; } = DashboardKpiBrushes.BlueSoft;
}

public sealed class DashboardRecentProjectVm
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    public string DisplayPath => Path;
    public string StatusText { get; init; } = "";
    public string StatusCaption { get; init; } = "";
    public string DisplayDate { get; init; } = "";
    public bool IsMissing { get; init; }
    public DashboardProjectStateKind StateKind { get; init; }
    public Brush AccentBrush { get; init; } = DashboardKpiBrushes.Blue;
    public Brush AccentSoftBrush { get; init; } = DashboardKpiBrushes.BlueSoft;
    public Brush StatusForeground { get; init; } = DashboardKpiBrushes.Blue;
}

public sealed class DashboardCostShareVm
{
    public string Label { get; init; } = "";
    public string AmountLabel { get; init; } = "";
    public string PercentageLabel { get; init; } = "";
    public DashboardExecutiveKpiAccent Accent { get; init; }
    public Brush AccentBrush { get; init; } = DashboardKpiBrushes.Blue;
    public Brush AccentSoftBrush { get; init; } = DashboardKpiBrushes.BlueSoft;
}

internal static class DashboardKpiBrushes
{
    public static readonly Brush Blue      = MakeFrozen("#2563EB");
    public static readonly Brush BlueDark  = MakeFrozen("#1D4ED8");
    public static readonly Brush Amber     = MakeFrozen("#B45309");
    public static readonly Brush DangerDark= MakeFrozen("#B91C1C");
    public static readonly Brush AmberRisk = MakeFrozen("#D97706");
    public static readonly Brush Green     = MakeFrozen("#15803D");
    public static readonly Brush BlueSoft  = MakeFrozen("#EAF1FF");
    public static readonly Brush AmberSoft = MakeFrozen("#FFF5DD");
    public static readonly Brush RedSoft   = MakeFrozen("#FFF0F0");
    public static readonly Brush GreenSoft = MakeFrozen("#EAF8EF");

    public static Brush ForAccent(DashboardExecutiveKpiAccent accent) => accent switch
    {
        DashboardExecutiveKpiAccent.Primary    => Blue,
        DashboardExecutiveKpiAccent.Blue       => BlueDark,
        DashboardExecutiveKpiAccent.Orange     => Amber,
        DashboardExecutiveKpiAccent.RiskHigh   => DangerDark,
        DashboardExecutiveKpiAccent.RiskMedium => AmberRisk,
        DashboardExecutiveKpiAccent.RiskLow    => Green,
        _                                      => Blue
    };

    public static Brush ForAccentSoft(DashboardExecutiveKpiAccent accent) => accent switch
    {
        DashboardExecutiveKpiAccent.Primary    => BlueSoft,
        DashboardExecutiveKpiAccent.Blue       => BlueSoft,
        DashboardExecutiveKpiAccent.Orange     => AmberSoft,
        DashboardExecutiveKpiAccent.RiskHigh   => RedSoft,
        DashboardExecutiveKpiAccent.RiskMedium => AmberSoft,
        DashboardExecutiveKpiAccent.RiskLow    => GreenSoft,
        _                                      => BlueSoft
    };

    private static Brush MakeFrozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

public sealed class DashboardViewModel : ViewModelBase, IRefreshablePage
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private readonly RecentProjectsService recentProjectsService;
    private readonly ProjectFileFormatDetector formatDetector = new();
    private bool showEmptyState = true;
    private bool isFirstTimeUser = false;
    private string costMaterials = "—";
    private string costLabor = "—";
    private string costOtherDirect = "—";
    private string costDirect = "—";
    private string costTotal = "—";
    private string costUfM2 = "—";
    private GridLength materialShareWidth = new(0);
    private GridLength laborShareWidth = new(0);
    private GridLength otherShareWidth = new(0);
    private bool hasRecentProjects;
    private readonly RelayCommand continueTakeoffCommand;
    private readonly RelayCommand goToProjectCommand;
    private readonly RelayCommand goToReviewCommand;

    public DashboardViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        recentProjectsService = new RecentProjectsService();
        KpiCards = new ObservableCollection<DashboardKpiCardVm>();
        CostShares = new ObservableCollection<DashboardCostShareVm>();
        WorkflowSteps = new ObservableCollection<DashboardWorkflowStepVm>();
        Alerts = new ObservableCollection<DashboardAlertVm>();
        TopPartidas = new ObservableCollection<DashboardPartidaVm>();
        RecentProjects = new ObservableCollection<DashboardRecentProjectVm>();
        QuickSummaryCards = new ObservableCollection<DashboardMetricVm>();

        NewProjectCommand = new RelayCommand(() => _ = shell.NewProjectAsync());
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
        continueTakeoffCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Takeoff), () => !ShowEmptyState);
        goToProjectCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Project), () => !ShowEmptyState);
        goToReviewCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Review), () => !ShowEmptyState);
        GoToPriceBankCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Prices));
        GoToTemplatesCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Templates));
        GoToPreferencesCommand = new RelayCommand(() => shell.RequestNavigate(ShellRoute.Preferences));
        OpenRecentProjectCommand = new RelayCommand<string>(path => _ = shell.OpenRecentProjectAsync(path ?? string.Empty), path => !string.IsNullOrWhiteSpace(path));
        ExitApplicationCommand = new RelayCommand(ExitApplication);
    }

    private static void ExitApplication() => Application.Current.Shutdown();

    public ObservableCollection<DashboardKpiCardVm> KpiCards { get; }
    public ObservableCollection<DashboardCostShareVm> CostShares { get; }
    public ObservableCollection<DashboardWorkflowStepVm> WorkflowSteps { get; }
    public ObservableCollection<DashboardAlertVm> Alerts { get; }
    public ObservableCollection<DashboardPartidaVm> TopPartidas { get; }
    public ObservableCollection<DashboardRecentProjectVm> RecentProjects { get; }
    public ObservableCollection<DashboardMetricVm> QuickSummaryCards { get; }
    public string ActiveProjectLabel => shell.ActiveProjectLabel;
    public bool HasOpenProject => host.ProjectWorkspace.HasOpenProject;

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set
        {
            if (!SetProperty(ref showEmptyState, value)) return;
            continueTakeoffCommand.RaiseCanExecuteChanged();
            goToProjectCommand.RaiseCanExecuteChanged();
            goToReviewCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsFirstTimeUser
    {
        get => isFirstTimeUser;
        private set => SetProperty(ref isFirstTimeUser, value);
    }

    public bool HasRecentProjects
    {
        get => hasRecentProjects;
        private set => SetProperty(ref hasRecentProjects, value);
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

    public string CostOtherDirect
    {
        get => costOtherDirect;
        private set => SetProperty(ref costOtherDirect, value);
    }

    public string CostDirect
    {
        get => costDirect;
        private set => SetProperty(ref costDirect, value);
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

    public GridLength MaterialShareWidth
    {
        get => materialShareWidth;
        private set => SetProperty(ref materialShareWidth, value);
    }

    public GridLength LaborShareWidth
    {
        get => laborShareWidth;
        private set => SetProperty(ref laborShareWidth, value);
    }

    public GridLength OtherShareWidth
    {
        get => otherShareWidth;
        private set => SetProperty(ref otherShareWidth, value);
    }

    public ICommand OpenProjectCommand { get; }
    public ICommand ContinueTakeoffCommand => continueTakeoffCommand;
    public ICommand GoToProjectCommand => goToProjectCommand;
    public ICommand GoToReviewCommand => goToReviewCommand;
    public ICommand GoToPriceBankCommand { get; }
    public ICommand GoToTemplatesCommand { get; }
    public ICommand GoToPreferencesCommand { get; }
    public ICommand OpenRecentProjectCommand { get; }
    public ICommand NewProjectCommand { get; }
    public ICommand ExitApplicationCommand { get; }
    public string VersionLabel => $"v{ProductVersionInfo.ProductVersion}";

    public void Refresh() => Load();

    public void Load()
    {
        OnPropertyChanged(nameof(ActiveProjectLabel));
        OnPropertyChanged(nameof(HasOpenProject));
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        IsFirstTimeUser = ShowEmptyState && recentProjectsService.GetProjects().Count == 0;
        if (ShowEmptyState)
        {
            KpiCards.Clear();
            CostShares.Clear();
            WorkflowSteps.Clear();
            Alerts.Clear();
            TopPartidas.Clear();
            LoadLandingState();
            CostMaterials = CostLabor = CostOtherDirect = CostDirect = CostTotal = CostUfM2 = "—";
            MaterialShareWidth = new GridLength(0);
            LaborShareWidth = new GridLength(0);
            OtherShareWidth = new GridLength(0);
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

            var accent = kpi.Accent;
            if (kpi.ValueKind == DashboardExecutiveKpiValueKind.ConfigurationHint)
                accent = DashboardExecutiveKpiAccent.Orange;
            else if (string.Equals(kpi.Title, "PARTIDAS LISTAS", StringComparison.OrdinalIgnoreCase))
                accent = DetermineProgressAccent(value);
            else if (string.Equals(kpi.Title, "RIESGO OFERTA", StringComparison.OrdinalIgnoreCase))
                accent = DetermineRiskAccent(value);

            KpiCards.Add(new DashboardKpiCardVm
            {
                Title = kpi.Title,
                Value = value,
                Caption = kpi.Caption,
                IsPrimary = kpi.IsPrimary,
                Accent = accent,
                AccentBrush = DashboardKpiBrushes.ForAccent(accent),
                AccentSoftBrush = DashboardKpiBrushes.ForAccentSoft(accent)
            });
        }

        BuildWorkflow(state.Alerts);
        BuildAlerts(state.Alerts);

        CostMaterials = FormatMoney(state.Cost.MaterialesUf);
        CostLabor = FormatMoney(state.Cost.ManoObraUf);
        var costDirect = Math.Max(0m, state.Cost.CostoDirectoUf);
        var otherDirect = Math.Max(0m, costDirect - state.Cost.MaterialesUf - state.Cost.ManoObraUf);
        CostOtherDirect = FormatMoney(otherDirect);
        CostDirect = FormatMoney(costDirect);
        CostTotal = FormatMoney(state.Cost.TotalVentaUf);
        CostUfM2 = project.MetrosCuadrados > 0
            ? $"{FormatMoney(state.Cost.UfM2)} / m²"
            : "Configure m² en datos del proyecto";
        UpdateCostDistribution(costDirect, state.Cost.MaterialesUf, state.Cost.ManoObraUf, otherDirect);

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

    private void LoadLandingState()
    {
        var recent = recentProjectsService.GetProjects();
        var items = recent
            .Select(BuildRecentProject)
            .ToList();

        RecentProjects.Clear();
        foreach (var item in items)
            RecentProjects.Add(item);
        HasRecentProjects = RecentProjects.Count > 0;

        QuickSummaryCards.Clear();
        AddSummaryCard("Proyectos totales", items.Count.ToString("N0"), "Según la lista de recientes", DashboardKpiBrushes.Blue, DashboardKpiBrushes.BlueSoft);
        AddSummaryCard("Completos", items.Count(x => x.StateKind == DashboardProjectStateKind.Complete).ToString("N0"), "Listos para entregar", DashboardKpiBrushes.Green, DashboardKpiBrushes.GreenSoft);
        AddSummaryCard("En progreso", items.Count(x => x.StateKind == DashboardProjectStateKind.InProgress).ToString("N0"), "Trabajo activo", DashboardKpiBrushes.Amber, DashboardKpiBrushes.AmberSoft);
        AddSummaryCard("Borradores", items.Count(x => x.StateKind is DashboardProjectStateKind.Draft or DashboardProjectStateKind.Unknown).ToString("N0"), "Pendientes de revisar", DashboardKpiBrushes.BlueDark, DashboardKpiBrushes.BlueSoft);
    }

    private void AddSummaryCard(string title, string value, string caption, Brush accent, Brush accentSoft)
    {
        QuickSummaryCards.Add(new DashboardMetricVm
        {
            Title = title,
            Value = value,
            Caption = caption,
            AccentBrush = accent,
            AccentSoftBrush = accentSoft
        });
    }

    private DashboardRecentProjectVm BuildRecentProject(RecentProjectInfo project)
    {
        var state = DetermineProjectState(project);
        var accent = state switch
        {
            DashboardProjectStateKind.Complete => DashboardKpiBrushes.Green,
            DashboardProjectStateKind.InProgress => DashboardKpiBrushes.Amber,
            DashboardProjectStateKind.Draft => DashboardKpiBrushes.Blue,
            _ => DashboardKpiBrushes.BlueDark
        };

        var soft = state switch
        {
            DashboardProjectStateKind.Complete => DashboardKpiBrushes.GreenSoft,
            DashboardProjectStateKind.InProgress => DashboardKpiBrushes.AmberSoft,
            DashboardProjectStateKind.Draft => DashboardKpiBrushes.BlueSoft,
            _ => DashboardKpiBrushes.BlueSoft
        };

        var statusText = project.IsMissing
            ? "No encontrado"
            : state switch
            {
                DashboardProjectStateKind.Complete => "Completo",
                DashboardProjectStateKind.InProgress => "En progreso",
                DashboardProjectStateKind.Draft => "Borrador",
                _ => "Sin estado"
            };

        return new DashboardRecentProjectVm
        {
            Name = string.IsNullOrWhiteSpace(project.Name) ? Path.GetFileNameWithoutExtension(project.Path) : project.Name,
            Path = project.Path,
            StatusText = statusText,
            StatusCaption = project.IsMissing ? "Ruta no disponible" : state switch
            {
                DashboardProjectStateKind.Complete => "Listo para cerrar",
                DashboardProjectStateKind.InProgress => "En desarrollo",
                DashboardProjectStateKind.Draft => "Pendiente de trabajo",
                _ => "Estado no disponible"
            },
            DisplayDate = project.DisplayDate,
            IsMissing = project.IsMissing,
            StateKind = state,
            AccentBrush = accent,
            AccentSoftBrush = soft,
            StatusForeground = accent
        };
    }

    private DashboardProjectStateKind DetermineProjectState(RecentProjectInfo project)
    {
        if (project.IsMissing)
            return DashboardProjectStateKind.Unknown;

        try
        {
            var format = formatDetector.Detect(project.Path);
            ProjectFileData? data = format switch
            {
                ProjectFileFormat.Sqlite => host.Services.ProjectRepository.LoadSQLiteSnapshot(project.Path),
                ProjectFileFormat.LegacyJson => host.Services.ProjectRepository.LoadProjectFile(project.Path, ProjectJsonSerializer.Options),
                _ => null
            };

            var estado = data?.Proyecto.EstadoPresupuesto?.Trim();
            if (string.IsNullOrWhiteSpace(estado))
                return DashboardProjectStateKind.Draft;

            if (estado.Contains("complet", StringComparison.OrdinalIgnoreCase))
                return DashboardProjectStateKind.Complete;

            if (estado.Contains("progres", StringComparison.OrdinalIgnoreCase) ||
                estado.Contains("curso", StringComparison.OrdinalIgnoreCase) ||
                estado.Contains("revision", StringComparison.OrdinalIgnoreCase) ||
                estado.Contains("revisión", StringComparison.OrdinalIgnoreCase))
            {
                return DashboardProjectStateKind.InProgress;
            }

            if (estado.Contains("borr", StringComparison.OrdinalIgnoreCase) ||
                estado.Contains("draft", StringComparison.OrdinalIgnoreCase))
            {
                return DashboardProjectStateKind.Draft;
            }

            return DashboardProjectStateKind.Draft;
        }
        catch
        {
            return DashboardProjectStateKind.Unknown;
        }
    }

    private static DashboardExecutiveKpiAccent DetermineProgressAccent(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return DashboardExecutiveKpiAccent.Orange;

        var parts = value.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 ||
            !decimal.TryParse(parts[0], out var done) ||
            !decimal.TryParse(parts[1], out var total) ||
            total <= 0m)
        {
            return DashboardExecutiveKpiAccent.Orange;
        }

        var pct = done / total;
        if (pct >= 1m) return DashboardExecutiveKpiAccent.RiskLow;
        if (pct >= 0.8m) return DashboardExecutiveKpiAccent.RiskMedium;
        return DashboardExecutiveKpiAccent.RiskHigh;
    }

    private static DashboardExecutiveKpiAccent DetermineRiskAccent(string value)
    {
        return value.Trim().ToUpperInvariant() switch
        {
            "BAJO" => DashboardExecutiveKpiAccent.RiskLow,
            "MEDIO" => DashboardExecutiveKpiAccent.RiskMedium,
            "ALTO" => DashboardExecutiveKpiAccent.RiskHigh,
            _ => DashboardExecutiveKpiAccent.Blue
        };
    }

    private void UpdateCostDistribution(decimal direct, decimal materials, decimal labor, decimal other)
    {
        var safeDirect = direct <= 0m ? 1m : direct;
        var materialPct = materials / safeDirect * 100m;
        var laborPct = labor / safeDirect * 100m;
        var otherPct = Math.Max(0m, 100m - materialPct - laborPct);

        MaterialShareWidth = new GridLength((double)Math.Max(materialPct, 0.1m), GridUnitType.Star);
        LaborShareWidth = new GridLength((double)Math.Max(laborPct, 0.1m), GridUnitType.Star);
        OtherShareWidth = new GridLength((double)Math.Max(otherPct, 0.1m), GridUnitType.Star);

        CostShares.Clear();
        CostShares.Add(new DashboardCostShareVm
        {
            Label = "Materiales",
            AmountLabel = CostMaterials,
            PercentageLabel = $"{materialPct:N0}%",
            Accent = DashboardExecutiveKpiAccent.Blue,
            AccentBrush = DashboardKpiBrushes.Blue,
            AccentSoftBrush = DashboardKpiBrushes.BlueSoft
        });
        CostShares.Add(new DashboardCostShareVm
        {
            Label = "Mano de obra",
            AmountLabel = CostLabor,
            PercentageLabel = $"{laborPct:N0}%",
            Accent = DashboardExecutiveKpiAccent.RiskLow,
            AccentBrush = DashboardKpiBrushes.Green,
            AccentSoftBrush = DashboardKpiBrushes.GreenSoft
        });
        CostShares.Add(new DashboardCostShareVm
        {
            Label = "Otros directos",
            AmountLabel = CostOtherDirect,
            PercentageLabel = $"{otherPct:N0}%",
            Accent = DashboardExecutiveKpiAccent.Orange,
            AccentBrush = DashboardKpiBrushes.Amber,
            AccentSoftBrush = DashboardKpiBrushes.AmberSoft
        });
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
            ("Proyecto",  project.Nombre,                                                     s1, !s1,       ShellRoute.Project),
            ("Itemizado", $"{totalPartidas:N0} partidas",                                     s2, s1 && !s2, ShellRoute.Itemized),
            ("Cubicación",$"{Math.Max(0, totalPartidas - review.EmptyPartidas):N0} cubiertas",s3, s2 && !s3, ShellRoute.Takeoff),
            ("APU/Costos",$"{Math.Max(0, totalPartidas - review.MissingApus):N0} APUs",       s4, s3 && !s4, ShellRoute.Apu),
            ("Revisión",  $"{review.BlockingCount} bloqueantes",                              s5, s4 && !s5, ShellRoute.Review),
            ("Exportar",  review.ReadyToExport ? "Listo" : "Bloqueado",                      s6, s5 && !s6, ShellRoute.OfferDocuments),
        };

        WorkflowSteps.Clear();
        foreach (var (title, detail, complete, current, route) in steps)
        {
            var r = route;
            WorkflowSteps.Add(new DashboardWorkflowStepVm
            {
                Title = title,
                Detail = detail,
                IsComplete = complete,
                IsCurrent = current,
                NavigateCommand = new RelayCommand(() => shell.RequestNavigate(r), () => !ShowEmptyState)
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

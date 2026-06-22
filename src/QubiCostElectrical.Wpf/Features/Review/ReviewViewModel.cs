using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Apu;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Review;

public sealed class ReviewIssueVm
{
    public ReviewIssueVm(FinalReviewIssue source)
    {
        Source = source;
    }

    public FinalReviewIssue Source { get; }
    public string SeverityText => Source.SeverityText;
    public string CategoryText => Source.CategoryText;
    public string ItemId => Source.ItemId;
    public string Item => Source.Item;
    public string Partida => Source.Partida;
    public string Codigo => Source.Codigo;
    public string Descripcion => Source.Descripcion;
    public int Count => Source.Count;
    public string Problem => Source.Problem;
    public string Recommendation => Source.Recommendation;
    public FinalReviewSeverity Severity => Source.Severity;
}

public sealed class ReviewViewModel : ViewModelBase, IRefreshablePage
{
    private static readonly string[] SeverityOptionsInternal =
    [
        "Todas",
        "Bloqueante",
        "Crítico",
        "Advertencia",
        "Info"
    ];

    private readonly WpfAppHost host;
    private readonly IShellNavigationHost shell;
    private readonly IFinalReviewService finalReview;
    private readonly ObservableCollection<ReviewIssueVm> issues = new();
    private readonly ObservableCollection<string> checklist = new();
    private readonly ObservableCollection<string> blockers = new();
    private readonly ObservableCollection<string> criticals = new();
    private readonly ObservableCollection<string> warnings = new();
    private readonly ObservableCollection<string> infos = new();
    private readonly ICollectionView issuesView;
    private readonly RelayCommand refreshCommand;
    private readonly RelayCommand goToIssueCommand;

    private string searchText = "";
    private string selectedSeverity = "Todas";
    private string summaryText = "0 problemas";
    private string projectSummary = "Sin proyecto abierto.";
    private string statusMessage = "Revisión no calculada.";
    private bool readyToExport;
    private decimal confidencePct;
    private ReviewIssueVm? selectedIssue;

    public ReviewViewModel(IShellNavigationHost shell)
    {
        host = WpfAppHost.Current;
        this.shell = shell;
        finalReview = host.Services.FinalReview;

        refreshCommand = new RelayCommand(Refresh);
        goToIssueCommand = new RelayCommand(GoToSelectedIssue, CanGoToSelectedIssue);

        issuesView = CollectionViewSource.GetDefaultView(issues);
        issuesView.Filter = FilterIssue;
        issuesView.SortDescriptions.Add(new SortDescription(nameof(ReviewIssueVm.Severity), ListSortDirection.Ascending));
        issuesView.SortDescriptions.Add(new SortDescription(nameof(ReviewIssueVm.ItemId), ListSortDirection.Ascending));
        issuesView.SortDescriptions.Add(new SortDescription(nameof(ReviewIssueVm.Codigo), ListSortDirection.Ascending));

        host.Session.Changed += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(Refresh);
        Refresh();
    }

    public ObservableCollection<ReviewIssueVm> Issues => issues;
    public ICollectionView FilteredIssues => issuesView;
    public ObservableCollection<string> Checklist => checklist;
    public ObservableCollection<string> Blockers => blockers;
    public ObservableCollection<string> Criticals => criticals;
    public ObservableCollection<string> Warnings => warnings;
    public ObservableCollection<string> Infos => infos;
    public ReviewIssueVm? SelectedIssue
    {
        get => selectedIssue;
        set
        {
            if (!SetProperty(ref selectedIssue, value))
                return;
            goToIssueCommand.RaiseCanExecuteChanged();
        }
    }

    public IReadOnlyList<string> SeverityOptions => SeverityOptionsInternal;

    public string SearchText
    {
        get => searchText;
        set
        {
            if (!SetProperty(ref searchText, value))
                return;
            issuesView.Refresh();
            UpdateSummary();
        }
    }

    public string SelectedSeverity
    {
        get => selectedSeverity;
        set
        {
            if (!SetProperty(ref selectedSeverity, value))
                return;
            issuesView.Refresh();
            UpdateSummary();
        }
    }

    public string SummaryText
    {
        get => summaryText;
        private set => SetProperty(ref summaryText, value);
    }

    public string ProjectSummary
    {
        get => projectSummary;
        private set => SetProperty(ref projectSummary, value);
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public bool ReadyToExport
    {
        get => readyToExport;
        private set => SetProperty(ref readyToExport, value);
    }

    public string ExportStateText => ReadyToExport ? "Listo" : "Bloqueado";
    public string ConfidenceColor => ConfidencePct >= 85 ? "#15803D" : ConfidencePct >= 60 ? "#B45309" : "#C24141";
    public string ConfidenceLabel => ConfidencePct >= 85 ? "Alta confianza" : ConfidencePct >= 60 ? "Confianza media" : "Baja confianza";

    public decimal ConfidencePct
    {
        get => confidencePct;
        private set => SetProperty(ref confidencePct, value);
    }

    public ICommand RefreshCommand => refreshCommand;
    public ICommand GoToIssueCommand => goToIssueCommand;

    public void Refresh()
    {
        string? selectedIssueId = SelectedIssue?.Source.Id;
        var summary = finalReview.Build(
            host.Session.Itemizado,
            host.Session.Materiales,
            host.Session.Cubicacion,
            host.Session.Apus,
            host.Session.ProjectInfo,
            BudgetSettings.FromProject(host.Session.ProjectInfo),
            host.Session.OrdenesCambio,
            host.Session.AntecedentesTecnicos,
            host.Session.Mediciones);

        issues.Clear();
        foreach (var issue in summary.Issues)
            issues.Add(new ReviewIssueVm(issue));

        SelectedIssue = issues.FirstOrDefault(x => string.Equals(x.Source.Id, selectedIssueId, System.StringComparison.OrdinalIgnoreCase))
            ?? issues.FirstOrDefault();

        BuildCollections(summary);
        UpdateProjectSummary();
        UpdateSummary();
    }

    private void BuildCollections(FinalReviewSummary summary)
    {
        checklist.Clear();
        checklist.Add(summary.BlockingCount == 0 ? "Correcto" : $"{summary.BlockingCount:N0} bloqueantes");
        checklist.Add(summary.EmptyPartidas == 0 ? "Partidas completas" : $"{summary.EmptyPartidas:N0} partidas vacías o incompletas");
        checklist.Add(summary.MaterialsWithoutPrice == 0 ? "Precios completos" : $"{summary.MaterialsWithoutPrice:N0} materiales sin precio");
        checklist.Add(summary.MissingApus == 0 ? "APU completos" : $"{summary.MissingApus:N0} APUs incompletos o faltantes");
        checklist.Add(summary.AreasNotAssigned == 0 ? "Áreas asignadas" : $"{summary.AreasNotAssigned:N0} líneas sin área");
        checklist.Add(summary.ReadyToExport ? "Listo para exportar" : "Bloqueado para exportar");

        blockers.Clear();
        criticals.Clear();
        warnings.Clear();
        infos.Clear();

        foreach (var issue in summary.Issues.Where(x => x.Severity == FinalReviewSeverity.Blocker).Take(8))
            blockers.Add($"• {issue.CategoryText} · {issue.Problem}");
        foreach (var issue in summary.Issues.Where(x => x.Severity == FinalReviewSeverity.Critical).Take(8))
            criticals.Add($"• {issue.CategoryText} · {issue.Problem}");
        foreach (var issue in summary.Issues.Where(x => x.Severity == FinalReviewSeverity.Warning).Take(8))
            warnings.Add($"• {issue.CategoryText} · {issue.Problem}");
        foreach (var issue in summary.Issues.Where(x => x.Severity == FinalReviewSeverity.Info).Take(8))
            infos.Add($"• {issue.CategoryText} · {issue.Problem}");

        ReadyToExport = summary.ReadyToExport;
        ConfidencePct = summary.ConfidencePct;
        OnPropertyChanged(nameof(ExportStateText));
        OnPropertyChanged(nameof(ConfidenceColor));
        OnPropertyChanged(nameof(ConfidenceLabel));
    }

    private void UpdateProjectSummary()
    {
        ProjectSummary = host.ProjectWorkspace.HasOpenProject
            ? $"{host.Session.ProjectInfo.Nombre} · {host.Session.Itemizado.Count(x => !x.EsTitulo):N0} partidas"
            : "Sin proyecto abierto";
    }

    private void UpdateSummary()
    {
        int visible = issuesView.Cast<object>().Count();
        SummaryText = $"{visible:N0} visibles · {issues.Count:N0} total · {Math.Max(0, issues.Count(x => x.Severity == FinalReviewSeverity.Blocker)):N0} bloqueantes";
        StatusMessage = ReadyToExport
            ? "La revisión está lista para exportar."
            : "Hay bloqueos que deben corregirse antes de exportar.";
    }

    private bool FilterIssue(object obj)
    {
        if (obj is not ReviewIssueVm issue)
            return false;

        if (!string.Equals(SelectedSeverity, "Todas", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(issue.SeverityText, SelectedSeverity, StringComparison.OrdinalIgnoreCase))
            return false;

        if (string.IsNullOrWhiteSpace(SearchText))
            return true;

        string query = Normalize(SearchText);
        string searchable = Normalize(string.Join(' ', new[]
        {
            issue.SeverityText,
            issue.CategoryText,
            issue.ItemId,
            issue.Item,
            issue.Partida,
            issue.Codigo,
            issue.Descripcion,
            issue.Problem,
            issue.Recommendation
        }));

        return searchable.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string? value) => (value ?? "").Trim().ToUpperInvariant();

    private bool CanGoToSelectedIssue() => SelectedIssue != null;

    private void GoToSelectedIssue()
    {
        var issue = SelectedIssue?.Source;
        if (issue == null)
            return;

        var target = FinalReviewRouteResolver.Resolve(issue.Category);
        var route = ShellRouteMapper.FromReviewTarget(target);

        if (route == ShellRoute.Takeoff)
        {
            shell.RequestNavigate(route, new TakeoffNavigationContext(issue.ItemId, issue.Codigo, issue.Descripcion));
            return;
        }

        if (route == ShellRoute.Apu)
        {
            shell.RequestNavigate(route, new ApuNavContext(issue.ItemId, issue.Codigo, issue.Descripcion));
            return;
        }

        if (route == ShellRoute.Prices)
        {
            shell.RequestNavigate(route, new PriceBankNavigationContext(issue.Codigo));
            return;
        }

        shell.RequestNavigate(route);
    }
}



using System.Windows;
using System.Windows.Controls;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Features.Documents;
using CubicacionFeature = QubiCostElectrical.Wpf.Features.Cubicacion;
using ApuFeature = QubiCostElectrical.Wpf.Features.Apu;
using TemplatesFeature = QubiCostElectrical.Wpf.Features.Templates;
using QubiCostElectrical.Wpf.Features.Itemizado;
using QubiCostElectrical.Wpf.Features.Project;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Views.Placeholder;

namespace QubiCostElectrical.Wpf.Shell;

public sealed class ShellViewModel : ViewModelBase, IShellNavigationHost
{
    private readonly WpfAppHost host;
    private ShellRoute currentRoute = ShellRoute.Dashboard;
    private UserControl? currentView;
    private object? currentPageVm;
    private string breadcrumbProject = "Sin proyecto";
    private string pageTitle = "Resumen ejecutivo";
    private string breadcrumbGroup = "Proyecto";
    private string saveStateText = "Sin proyecto abierto";
    private string alertCount = "0";
    private string statusChip = "—";
    private string versionChip = "—";

    public ShellViewModel()
    {
        host = WpfAppHost.Current;
        host.Session.Changed += (_, _) => RefreshChrome();
        host.Session.Saved += (_, _) => RefreshChrome();
        ProductVersion = $"v{ProductVersionInfo.ProductVersion}";
        UserInitials = BuildInitials(host.Session.ProjectInfo.UsuarioNombre);
        RefreshChrome();
    }

    public string ApplicationName => "PRESUPUESTO ELÉCTRICO";
    public string ApplicationSub => "PRO";
    public string ProductVersion { get; }

    public string ActiveProjectLabel
    {
        get
        {
            if (!host.ProjectWorkspace.HasOpenProject)
                return "Sin proyecto abierto";
            var name = host.Session.ProjectInfo.Nombre;
            return string.IsNullOrWhiteSpace(name) ? "Proyecto sin nombre" : name;
        }
    }

    public string SaveStateText
    {
        get => saveStateText;
        private set => SetProperty(ref saveStateText, value);
    }

    public string AlertCount
    {
        get => alertCount;
        private set => SetProperty(ref alertCount, value);
    }

    public string UserInitials { get; private set; }

    public string StatusChip
    {
        get => statusChip;
        private set => SetProperty(ref statusChip, value);
    }

    public string VersionChip
    {
        get => versionChip;
        private set => SetProperty(ref versionChip, value);
    }

    public ShellRoute CurrentRoute
    {
        get => currentRoute;
        private set
        {
            if (!SetProperty(ref currentRoute, value))
                return;
            OnPropertyChanged(nameof(IsDashboardActive));
            OnPropertyChanged(nameof(IsExportActive));
        }
    }

    public UserControl? CurrentView
    {
        get => currentView;
        private set => SetProperty(ref currentView, value);
    }

    public string BreadcrumbGroup
    {
        get => breadcrumbGroup;
        private set => SetProperty(ref breadcrumbGroup, value);
    }

    public string BreadcrumbProject
    {
        get => breadcrumbProject;
        private set => SetProperty(ref breadcrumbProject, value);
    }

    public string PageTitle
    {
        get => pageTitle;
        private set => SetProperty(ref pageTitle, value);
    }

    public bool IsDashboardActive => CurrentRoute == ShellRoute.Dashboard;
    public bool IsExportActive => CurrentRoute == ShellRoute.Export;

    public void Navigate(ShellRoute route) => RequestNavigate(route);

    public bool RequestNavigate(ShellRoute route, bool force = false)
        => RequestNavigate(route, null, force);

    public bool RequestNavigate(ShellRoute route, WorkspaceNavigationContext? context, bool force = false)
    {
        if (!force && currentPageVm is IPageWithPendingChanges pending && pending.HasPendingChanges)
        {
            if (!WpfDialogService.Confirm("Cambios sin guardar",
                    "Hay cambios sin guardar en esta pantalla. ¿Desea descartarlos y continuar?", isWarning: true))
                return false;
            pending.TryDiscardChanges();
        }

        if (context is TakeoffNavigationContext takeoff)
            host.Session.PendingTakeoffNavigation = takeoff;

        if (context is ApuFeature.ApuNavContext apuCtx && currentView is ApuFeature.ApuView apuView)
        {
            apuView.ApplyNavContext(apuCtx);
            return true;
        }

        if (route == currentRoute && currentView != null && context == null)
            return true;

        CurrentRoute = route;
        var (view, vm) = CreateView(route, this);
        CurrentView = view;
        currentPageVm = vm;
        RefreshContext();
        return true;
    }

    public async Task OpenProjectAsync()
    {
        if (currentPageVm is IPageWithPendingChanges pending && pending.HasPendingChanges)
        {
            if (!WpfDialogService.Confirm("Cambios sin guardar",
                    "Hay cambios sin guardar. ¿Desea descartarlos y abrir otro proyecto?", isWarning: true))
                return;
            pending.TryDiscardChanges();
        }

        var path = WpfDialogService.PromptOpenFile();
        if (path == null)
            return;

        try
        {
            await host.ProjectWorkspace.OpenAsync(path);
            host.ProjectEdit.Discard();
            host.Documents.DiscardChanges();
            RefreshChrome();
            RefreshCurrentPage();
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Abrir proyecto", ex.Message);
        }
    }

    public async Task SaveProjectAsync()
    {
        if (!host.ProjectWorkspace.HasOpenProject)
        {
            WpfDialogService.Info("Guardar", "No hay proyecto abierto.");
            return;
        }

        try
        {
            await host.ProjectWorkspace.SaveAsync();
            RefreshChrome();
            WpfDialogService.Info("Guardar", "Proyecto guardado correctamente.");
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Guardar proyecto", ex.Message);
        }
    }

    public async Task SaveProjectAsAsync()
    {
        if (!host.ProjectWorkspace.HasOpenProject)
        {
            await OpenProjectAsync();
            if (!host.ProjectWorkspace.HasOpenProject)
                return;
        }

        string defaultName = ProjectTextValidator.MakeSafeFileName(host.Session.ProjectInfo.Nombre) + ".pepro";
        var path = WpfDialogService.PromptSaveFile(defaultName);
        if (path == null)
            return;

        try
        {
            await host.ProjectWorkspace.SaveAsAsync(path);
            RefreshChrome();
            RefreshCurrentPage();
            WpfDialogService.Info("Guardar como", $"Copia guardada en:{Environment.NewLine}{path}");
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Guardar como", ex.Message);
        }
    }

    public void RefreshChrome()
    {
        OnPropertyChanged(nameof(ActiveProjectLabel));
        UserInitials = BuildInitials(host.Session.ProjectInfo.UsuarioNombre);
        OnPropertyChanged(nameof(UserInitials));

        if (!host.ProjectWorkspace.HasOpenProject)
        {
            SaveStateText = "Sin proyecto abierto";
            AlertCount = "0";
            StatusChip = "—";
            VersionChip = "—";
            return;
        }

        SaveStateText = host.Session.IsDirty ? "Cambios sin guardar" : "Guardado";
        var review = host.Dashboard.BuildAlerts(host.Session.CreateSnapshot());
        AlertCount = review.TotalIssues.ToString();
        StatusChip = string.IsNullOrWhiteSpace(host.Session.ProjectInfo.EstadoPresupuesto)
            ? "Borrador"
            : host.Session.ProjectInfo.EstadoPresupuesto;
        VersionChip = host.Session.ProjectInfo.OfertaPdf?.RevisionTag ?? "Rev 0";
        RefreshContext();
    }

    private void RefreshContext()
    {
        var info = ShellRouteCatalog.Get(CurrentRoute);
        BreadcrumbGroup = info.Group;
        BreadcrumbProject = host.ProjectWorkspace.HasOpenProject
            ? ActiveProjectLabel
            : "Sin proyecto";
        PageTitle = info.Title;
    }

    private void RefreshCurrentPage()
    {
        if (currentPageVm is IRefreshablePage refreshable)
            refreshable.Refresh();
    }

    private static (UserControl View, object? ViewModel) CreateView(ShellRoute route, IShellNavigationHost shell)
    {
        switch (route)
        {
            case ShellRoute.Dashboard:
            {
                var vm = new DashboardViewModel(shell);
                return (new DashboardView { DataContext = vm }, vm);
            }
            case ShellRoute.Project:
            {
                var vm = new ProjectViewModel(shell);
                return (new ProjectView { DataContext = vm }, vm);
            }
            case ShellRoute.Documents:
            {
                var vm = new DocumentsViewModel(shell);
                return (new DocumentsView { DataContext = vm }, vm);
            }
            case ShellRoute.Itemized:
            {
                var vm = new ItemizadoViewModel(shell);
                return (new ItemizadoView { DataContext = vm }, vm);
            }
            case ShellRoute.Takeoff:
            {
                var vm = new CubicacionFeature.CubicacionViewModel(shell);
                return (new CubicacionFeature.CubicacionView(vm), vm);
            }
            case ShellRoute.Apu:
            {
                var vm = new ApuFeature.ApuWorkspaceVm(shell);
                return (new ApuFeature.ApuView(vm), vm);
            }
            case ShellRoute.Templates:
            {
                var vm = new TemplatesFeature.PlantillasVm(shell);
                return (new TemplatesFeature.PlantillasView(vm), vm);
            }
            default:
                return (CreatePlaceholder(route), null);
        }
    }

    private static UserControl CreatePlaceholder(ShellRoute route) => route switch
    {
        ShellRoute.Takeoff => new TakeoffPlaceholderView(),
        ShellRoute.Apu => new ApuPlaceholderView(),
        ShellRoute.Templates => new TemplatesPlaceholderView(),
        ShellRoute.Prices => new PricesPlaceholderView(),
        ShellRoute.Quotes => new QuotesPlaceholderView(),
        ShellRoute.Purchases => new PurchasesPlaceholderView(),
        ShellRoute.Review => new ReviewPlaceholderView(),
        ShellRoute.Versions => new VersionsPlaceholderView(),
        ShellRoute.Export => new ExportPlaceholderView(),
        _ => new DashboardPlaceholderView()
    };

    private static string BuildInitials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "US";
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1)
            return parts[0].Length >= 2 ? parts[0][..2].ToUpperInvariant() : parts[0].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }
}

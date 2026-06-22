using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Features.Documents;
using CubicacionFeature = QubiCostElectrical.Wpf.Features.Cubicacion;
using ApuFeature = QubiCostElectrical.Wpf.Features.Apu;
using QuotesFeature = QubiCostElectrical.Wpf.Features.Quotes;
using PurchasesFeature = QubiCostElectrical.Wpf.Features.Purchases;
using TemplatesFeature = QubiCostElectrical.Wpf.Features.Templates;
using QubiCostElectrical.Wpf.Features.Itemizado;
using QubiCostElectrical.Wpf.Features.Prices;
using QubiCostElectrical.Wpf.Features.Project;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Views.Placeholder;
using DeliveryFeature = QubiCostElectrical.Wpf.Features.Delivery;
using ExportFeature = QubiCostElectrical.Wpf.Features.Export;
using ReviewFeature = QubiCostElectrical.Wpf.Features.Review;
using VersionsFeature = QubiCostElectrical.Wpf.Features.Versions;

namespace QubiCostElectrical.Wpf.Shell;

public sealed class ShellViewModel : ViewModelBase, IShellNavigationHost
{
    public sealed class QuickSearchItemVm
    {
        public QuickSearchItemVm(string title, string subtitle, string shortcut, Func<Task> executeAsync)
        {
            Title = title;
            Subtitle = subtitle;
            Shortcut = shortcut;
            ExecuteAsync = executeAsync;
        }

        public string Title { get; }
        public string Subtitle { get; }
        public string Shortcut { get; }
        public Func<Task> ExecuteAsync { get; }
    }

    private readonly WpfAppHost host;
    private readonly AutoSaveService autoSave;
    private readonly ProjectLockService projectLock;
    private bool isReadOnly;
    private readonly RelayCommand<QuickSearchItemVm> executeQuickSearchItemCommand;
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
    private string searchText = "";
    private bool isSearchPaletteOpen;
    private QuickSearchItemVm? selectedQuickSearchItem;
    private readonly ObservableCollection<QuickSearchItemVm> quickSearchResults = new();

    public ShellViewModel()
    {
        host = WpfAppHost.Current;
        autoSave = new AutoSaveService();
        projectLock = new ProjectLockService();
        executeQuickSearchItemCommand = new RelayCommand<QuickSearchItemVm>(item => _ = ExecuteQuickSearchItemAsync(item), item => item != null);
        host.Session.Changed += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(RefreshChrome);
        host.Session.Saved += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(OnSaved);
        ProductVersion = $"v{ProductVersionInfo.ProductVersion}";
        UserInitials = BuildInitials(host.Session.ProjectInfo.UsuarioNombre);
        RefreshChrome();
        RefreshQuickSearchResults();
    }

    public bool IsReadOnly
    {
        get => isReadOnly;
        private set => SetProperty(ref isReadOnly, value);
    }

    public string ApplicationName => "QUBI COST";
    public string ApplicationSub => "ELECTRICAL";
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

    public string SearchText
    {
        get => searchText;
        set
        {
            if (!SetProperty(ref searchText, value))
                return;
            RefreshQuickSearchResults();
            IsSearchPaletteOpen = true;
        }
    }

    public bool IsSearchPaletteOpen
    {
        get => isSearchPaletteOpen;
        set => SetProperty(ref isSearchPaletteOpen, value);
    }

    public ObservableCollection<QuickSearchItemVm> QuickSearchResults => quickSearchResults;

    public QuickSearchItemVm? SelectedQuickSearchItem
    {
        get => selectedQuickSearchItem;
        set
        {
            if (!SetProperty(ref selectedQuickSearchItem, value))
                return;
            executeQuickSearchItemCommand.RaiseCanExecuteChanged();
        }
    }

    public System.Windows.Input.ICommand ExecuteQuickSearchItemCommand => executeQuickSearchItemCommand;

    public ShellRoute CurrentRoute
    {
        get => currentRoute;
        private set
        {
            if (!SetProperty(ref currentRoute, value))
                return;
            OnPropertyChanged(nameof(IsDashboardActive));
            OnPropertyChanged(nameof(IsDeliveryActive));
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
    public bool IsDeliveryActive => CurrentRoute == ShellRoute.Delivery;
    public bool IsExportActive => CurrentRoute == ShellRoute.Export;

    public void Navigate(ShellRoute route) => RequestNavigate(route);

    public void OpenQuickSearch()
    {
        RefreshQuickSearchResults();
        IsSearchPaletteOpen = true;
    }

    public void CloseQuickSearch() => IsSearchPaletteOpen = false;

    public async Task ExecuteQuickSearchAsync()
    {
        var item = SelectedQuickSearchItem ?? QuickSearchResults.FirstOrDefault();
        if (item == null)
            return;

        CloseQuickSearch();
        await item.ExecuteAsync();
    }

    public void SelectQuickSearchIndex(int offset)
    {
        if (QuickSearchResults.Count == 0)
            return;

        var currentIndex = SelectedQuickSearchItem != null ? QuickSearchResults.IndexOf(SelectedQuickSearchItem) : -1;
        var nextIndex = currentIndex < 0 ? 0 : currentIndex + offset;
        if (nextIndex < 0)
            nextIndex = QuickSearchResults.Count - 1;
        if (nextIndex >= QuickSearchResults.Count)
            nextIndex = 0;

        SelectedQuickSearchItem = QuickSearchResults[nextIndex];
    }

    public void SelectFirstQuickSearchItem()
    {
        if (QuickSearchResults.Count > 0)
            SelectedQuickSearchItem = QuickSearchResults[0];
    }

    public bool RequestNavigate(ShellRoute route, bool force = false)
        => RequestNavigate(route, null, force);

    public bool RequestNavigate(ShellRoute route, WorkspaceNavigationContext? context, bool force = false)
    {
        if (!force && currentPageVm is IPageWithPendingChanges pending && pending.HasPendingChanges)
        {
            if (!WpfDialogService.Confirm("Cambios sin guardar",
                    "Hay cambios sin guardar en esta pantalla. Â¿Desea descartarlos y continuar?", isWarning: true))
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

        if (context is PriceBankNavigationContext pbCtx && currentView is PriceBankView pbView)
        {
            pbView.ApplyNavContext(pbCtx);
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
                    "Hay cambios sin guardar. Â¿Desea descartarlos y abrir otro proyecto?", isWarning: true))
                return;
            pending.TryDiscardChanges();
        }

        var path = WpfDialogService.PromptOpenFile();
        if (path == null)
            return;

        var lockCheck = projectLock.CheckLock(path);
        if (lockCheck == LockCheckResult.LockedBySameMachineAlive ||
            lockCheck == LockCheckResult.LockedBySameMachineDead)
        {
            if (!WpfDialogService.Confirm("Proyecto bloqueado",
                    $"Este proyecto ya está abierto en otra ventana en este equipo.{Environment.NewLine}¿Desea abrirlo igualmente como solo lectura?",
                    isWarning: true))
                return;
            isReadOnly = true;
        }
        else if (lockCheck == LockCheckResult.LockedByOtherMachine)
        {
            if (!WpfDialogService.Confirm("Proyecto bloqueado",
                    $"El proyecto está siendo editado desde otro equipo.{Environment.NewLine}¿Desea forzar el bloqueo?",
                    isWarning: true))
                return;
            projectLock.RemoveStaleLock(path);
            projectLock.TryAcquireLock(path);
            isReadOnly = false;
        }
        else
        {
            projectLock.TryAcquireLock(path);
            isReadOnly = false;
        }

        try
        {
            await host.ProjectWorkspace.OpenAsync(path);
            host.ProjectEdit.Discard();
            host.Documents.DiscardChanges();
            autoSave.Start();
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
            AutoSaveService.DeleteAutoSave(host.Session.CurrentProjectPath);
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
            projectLock.ReleaseLock();
            projectLock.TryAcquireLock(path);
            autoSave.Start();
            RefreshChrome();
            RefreshCurrentPage();
            WpfDialogService.Info("Guardar como", $"Copia guardada en:{Environment.NewLine}{path}");
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Guardar como", ex.Message);
        }
    }

    private void OnSaved()
    {
        AutoSaveService.DeleteAutoSave(host.Session.CurrentProjectPath);
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(RefreshChrome);
    }

    public void RefreshChrome()
    {
        OnPropertyChanged(nameof(ActiveProjectLabel));
        UserInitials = BuildInitials(host.Session.ProjectInfo.UsuarioNombre);
        OnPropertyChanged(nameof(UserInitials));
        RefreshQuickSearchResults();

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

    private void RefreshQuickSearchResults()
    {
        var query = Normalize(SearchText);
        var previousSelection = SelectedQuickSearchItem;

        quickSearchResults.Clear();
        foreach (var item in BuildQuickSearchResults())
        {
            if (!MatchesQuery(item, query))
                continue;

            quickSearchResults.Add(item);
        }

        if (quickSearchResults.Count == 0)
        {
            SelectedQuickSearchItem = null;
            return;
        }

        if (previousSelection != null)
        {
            var match = quickSearchResults.FirstOrDefault(item => ReferenceEquals(item, previousSelection));
            if (match != null)
            {
                SelectedQuickSearchItem = match;
                return;
            }
        }

        SelectedQuickSearchItem = quickSearchResults[0];
    }

    private IReadOnlyList<QuickSearchItemVm> BuildQuickSearchResults()
    {
        return
        [
            new QuickSearchItemVm("Resumen", "Ir al panel principal del proyecto", "Alt+1", () => NavigateAsync(ShellRoute.Dashboard)),
            new QuickSearchItemVm("Proyecto", "Datos generales y documentos", "Alt+P", () => NavigateAsync(ShellRoute.Project)),
            new QuickSearchItemVm("Itemizado", "Importar y editar partidas", "Alt+2", () => NavigateAsync(ShellRoute.Itemized)),
            new QuickSearchItemVm("Cubicación", "Desarrollar materiales y cantidades", "Alt+3", () => NavigateAsync(ShellRoute.Takeoff)),
            new QuickSearchItemVm("APU", "Analizar precios unitarios", "Alt+4", () => NavigateAsync(ShellRoute.Apu)),
            new QuickSearchItemVm("Plantillas", "Aplicar plantillas de cubicación", "Alt+5", () => NavigateAsync(ShellRoute.Templates)),
            new QuickSearchItemVm("Banco de precios", "Buscar y mantener precios", "Alt+6", () => NavigateAsync(ShellRoute.Prices)),
            new QuickSearchItemVm("Cotizaciones", "Comparar proveedores y ofertas", "Alt+7", () => NavigateAsync(ShellRoute.Quotes)),
            new QuickSearchItemVm("Lista de compra", "Consolidar materiales por comprar", "Alt+8", () => NavigateAsync(ShellRoute.Purchases)),
            new QuickSearchItemVm("Revisión", "Validar pendientes y alertas", "Alt+9", () => NavigateAsync(ShellRoute.Review)),
            new QuickSearchItemVm("Versiones", "Administrar versiones del presupuesto", "Alt+0", () => NavigateAsync(ShellRoute.Versions)),
            new QuickSearchItemVm("Oferta", "Preparar oferta comercial y configuración", "Alt+O", () => NavigateAsync(ShellRoute.Delivery)),
            new QuickSearchItemVm("Entrega", "Exportar Excel, PDF y paquete final", "Alt+E", () => NavigateAsync(ShellRoute.Export)),
            new QuickSearchItemVm("Abrir proyecto", "Abrir un presupuesto existente", "Ctrl+O", OpenProjectAsync),
            new QuickSearchItemVm("Guardar proyecto", "Guardar los cambios actuales", "Ctrl+S", SaveProjectAsync),
            new QuickSearchItemVm("Guardar como", "Crear una copia con nuevo nombre", "Ctrl+Shift+S", SaveProjectAsAsync),
            new QuickSearchItemVm("Ir a revisión", "Abrir la vista de revisión", "F8", () => NavigateAsync(ShellRoute.Review))
        ];
    }

    private static bool MatchesQuery(QuickSearchItemVm item, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return true;

        return Normalize(item.Title).Contains(query)
            || Normalize(item.Subtitle).Contains(query)
            || Normalize(item.Shortcut).Contains(query);
    }

    private static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToUpperInvariant();

    private Task ExecuteQuickSearchItemAsync(QuickSearchItemVm? item)
    {
        if (item == null)
            return Task.CompletedTask;

        CloseQuickSearch();
        return item.ExecuteAsync();
    }

    private Task NavigateAsync(ShellRoute route)
    {
        Navigate(route);
        return Task.CompletedTask;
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
            case ShellRoute.Prices:
            {
                var vm = new PriceBankViewModel();
                return (new PriceBankView { DataContext = vm }, vm);
            }
            case ShellRoute.Quotes:
            {
                var vm = new QuotesFeature.QuotesViewModel(shell);
                return (new QuotesFeature.QuotesView { DataContext = vm }, vm);
            }
            case ShellRoute.Purchases:
            {
                var vm = new PurchasesFeature.PurchaseListViewModel(shell);
                return (new PurchasesFeature.PurchaseListView { DataContext = vm }, vm);
            }
            case ShellRoute.Review:
            {
                var vm = new ReviewFeature.ReviewViewModel(shell);
                return (new ReviewFeature.ReviewView { DataContext = vm }, vm);
            }
            case ShellRoute.Versions:
            {
                var vm = new VersionsFeature.VersionsViewModel(shell);
                return (new VersionsFeature.VersionsView { DataContext = vm }, vm);
            }
            case ShellRoute.Delivery:
            {
                var vm = new DeliveryFeature.DeliveryViewModel();
                return (new DeliveryFeature.DeliveryView(vm), vm);
            }
            case ShellRoute.Export:
            {
                var vm = new ExportFeature.ExportViewModel();
                return (new ExportFeature.ExportView { DataContext = vm }, vm);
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
        ShellRoute.Quotes => new QuotesPlaceholderView(),
        ShellRoute.Purchases => new PurchasesPlaceholderView(),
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


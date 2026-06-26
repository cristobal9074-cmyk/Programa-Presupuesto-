using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Auth;
using QubiCostElectrical.Wpf.Features.Currency;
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
using QubiCostElectrical.Wpf.Features.Preferences;
using QubiCostElectrical.Wpf.Features.ChangeOrders;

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
    private readonly RecentProjectsService recentProjects;
    private readonly ObservableCollection<RecentProjectInfo> recentProjectItems = new();
    private bool isReadOnly;
    private bool isBusy;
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
    private bool isProjectPickerOpen;
    private bool isUserMenuOpen;
    private QuickSearchItemVm? selectedQuickSearchItem;
    private readonly ObservableCollection<QuickSearchItemVm> quickSearchResults = new();

    // Overridable in tests to avoid real dialogs
    internal Func<ThreeWayResult> ShowCloseProjectDialog = () =>
        WpfDialogService.ConfirmSaveDiscardCancel("Cerrar proyecto",
            "El proyecto tiene cambios sin guardar.\n¿Desea guardarlos antes de cerrar?");

    internal Func<bool> ShowPendingChangesOnNewDialog = () =>
        WpfDialogService.Confirm("Cambios sin guardar",
            "Hay cambios sin guardar. ¿Desea descartarlos y crear un nuevo proyecto?", isWarning: true);

    internal Func<bool> ShowPendingChangesOnOpenDialog = () =>
        WpfDialogService.Confirm("Cambios sin guardar",
            "Hay cambios sin guardar. ¿Desea descartarlos y abrir otro proyecto?", isWarning: true);

    internal Action<string> ShowMissingFileWarning = path =>
        WpfDialogService.Warning("Archivo no encontrado",
            $"El proyecto ya no existe en:\n{path}\n\nFue eliminado de la lista de recientes.");

    internal Action PostCloseNavigate = null!;

    public ShellViewModel()
    {
        host = WpfAppHost.Current;
        autoSave = new AutoSaveService();
        projectLock = new ProjectLockService();
        recentProjects = new RecentProjectsService();
        LogoutCommand = new RelayCommand(Logout);
        executeQuickSearchItemCommand = new RelayCommand<QuickSearchItemVm>(item => _ = ExecuteQuickSearchItemAsync(item), item => item != null);
        host.Session.Changed += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(RefreshChrome);
        host.Session.Saved += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(OnSaved);
        host.UndoService.PropertyChanged += (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(RefreshUndoRedo);
        ProductVersion = $"v{ProductVersionInfo.ProductVersion}";
        UserInitials = SessionManager.UserInitials;
        UserDisplayName = SessionManager.UserDisplayName;
        UserEmail = SessionManager.UserEmail;
        PostCloseNavigate = () => RequestNavigate(ShellRoute.Dashboard, force: true);
        RefreshChrome();
        RefreshQuickSearchResults();
        RefreshRecentProjects();
    }

    public WpfAppHost Host => host;

    public bool IsReadOnly
    {
        get => isReadOnly;
        private set
        {
            if (!SetProperty(ref isReadOnly, value))
                return;
            OnPropertyChanged(nameof(ReadOnlyBannerText));
            OnPropertyChanged(nameof(CanUndo));
            OnPropertyChanged(nameof(CanRedo));
            OnPropertyChanged(nameof(CanSaveProject));
            OnPropertyChanged(nameof(CanSaveProjectAs));
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }

    public string ReadOnlyBannerText => string.IsNullOrWhiteSpace(host.Session.ReadOnlyReason)
        ? "El proyecto está en solo lectura."
        : host.Session.ReadOnlyReason;

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (!SetProperty(ref isBusy, value)) return;
            OnPropertyChanged(nameof(CanExecuteActions));
        }
    }

    public bool CanExecuteActions => !isBusy;
    public bool CanSaveProject => !isBusy && HasOpenProject && !IsReadOnly;
    public bool CanSaveProjectAs => !isBusy && HasOpenProject && !IsReadOnly;

    public string ActiveProjectPath => host.ProjectWorkspace.HasOpenProject
        ? host.Session.CurrentProjectPath
        : string.Empty;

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
    public string UserDisplayName { get; private set; }
    public string UserEmail { get; private set; }

    public bool IsUserMenuOpen
    {
        get => isUserMenuOpen;
        set => SetProperty(ref isUserMenuOpen, value);
    }

    public ICommand LogoutCommand { get; }

    private void Logout()
    {
        IsUserMenuOpen = false;
        host.Auth.Logout();
        SessionManager.ClearSession();

        System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
        {
            var login = new LoginWindow(host.Auth);
            login.WindowStartupLocation = WindowStartupLocation.CenterScreen;

            foreach (System.Windows.Window window in System.Windows.Application.Current.Windows)
            {
                if (window != login)
                    window.Close();
            }

            if (login.ShowDialog() == true)
            {
                var shell = new ShellWindow();
                System.Windows.Application.Current.MainWindow = shell;
                shell.Show();
            }
            else
            {
                System.Windows.Application.Current.Shutdown();
            }
        });
    }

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

    public bool IsProjectPickerOpen
    {
        get => isProjectPickerOpen;
        set => SetProperty(ref isProjectPickerOpen, value);
    }

    public bool HasOpenProject => host.ProjectWorkspace.HasOpenProject;

    public bool CanUndo => host.UndoService.CanUndo && !IsReadOnly;
    public bool CanRedo => host.UndoService.CanRedo && !IsReadOnly;

    public void Undo()
    {
        if (host.UndoService.Undo(host.Session))
            RefreshCurrentPage();
    }

    public void Redo()
    {
        if (host.UndoService.Redo(host.Session))
            RefreshCurrentPage();
    }

    private void RefreshUndoRedo()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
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

    public ObservableCollection<RecentProjectInfo> RecentProjects => recentProjectItems;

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
            OnPropertyChanged(nameof(IsLandingScreen));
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
    public bool IsLandingScreen => CurrentRoute == ShellRoute.Dashboard && !HasOpenProject;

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

        if (context is PriceBankNavigationContext pbCtx && currentView is PriceBankView pbView)
        {
            pbView.ApplyNavContext(pbCtx);
            return true;
        }

        if (route == currentRoute && currentView != null && context == null)
            return true;

        CurrentRoute = route;
        var (view, vm) = CreateView(route, this, host);
        CurrentView = view;
        currentPageVm = vm;
        RefreshContext();
        return true;
    }

    public async Task NewProjectAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            IsProjectPickerOpen = false;

            if (host.ProjectWorkspace.HasOpenProject)
            {
                if (!await CloseProjectAsync())
                    return;
            }
            else if (currentPageVm is IPageWithPendingChanges pending && pending.HasPendingChanges)
            {
                if (!ShowPendingChangesOnNewDialog())
                    return;
                pending.TryDiscardChanges();
            }

            var dialog = new NewProjectDialog();
            dialog.Owner = System.Windows.Application.Current?.MainWindow;
            if (dialog.ShowDialog() != true)
                return;

            var fullPath = dialog.FullPath;

            if (File.Exists(fullPath))
            {
                if (!WpfDialogService.Confirm("Archivo existente",
                        $"Ya existe un archivo en:\n{fullPath}\n\n¿Desea reemplazarlo?", isWarning: true))
                    return;
            }

            try
            {
                var dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrWhiteSpace(dir))
                    Directory.CreateDirectory(dir);

                var session = host.Session;
                var userName = session.ProjectInfo.UsuarioNombre;
                var userRole = session.ProjectInfo.UsuarioRol;

                host.UndoService.Clear();
                host.Services.BudgetCalculation.ResetIncrementalCache();
                session.NewProject(userName, userRole);
                session.ProjectInfo.Nombre = dialog.ProjectName;
                session.ProjectInfo.Cliente = dialog.Client;
                session.ProjectInfo.Ubicacion = dialog.Location;
                session.ProjectInfo.MonedaPresupuesto = dialog.Currency;

                await host.ProjectWorkspace.SaveAsAsync(fullPath);
                host.ProjectEdit.Discard();
                host.Documents.DiscardChanges();
                projectLock.ReleaseLock();
                projectLock.TryAcquireLock(host.Session.CurrentProjectPath);
                autoSave.Start();

                recentProjects.AddProject(host.Session.CurrentProjectPath);
                RefreshRecentProjects();
                RefreshChrome();
                RefreshCurrentPage();
                RequestNavigate(ShellRoute.Dashboard, force: true);
            }
            catch (Exception ex)
            {
                WpfDialogService.Error("Nuevo proyecto", ex.Message);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<bool> CloseProjectAsync()
    {
        if (!host.ProjectWorkspace.HasOpenProject)
            return true;

        bool hasDirtyState = host.Session.IsDirty ||
            (currentPageVm is IPageWithPendingChanges p && p.HasPendingChanges);

        if (hasDirtyState)
        {
            var choice = ShowCloseProjectDialog();
            switch (choice)
            {
                case ThreeWayResult.Save:
                    if (!TryApplyCurrentPageChanges())
                        return false;
                    try
                    {
                        await host.ProjectWorkspace.SaveAsync();
                        AutoSaveService.DeleteAutoSave(host.Session.CurrentProjectPath);
                    }
                    catch (Exception ex)
                    {
                        WpfDialogService.Error("Guardar proyecto", $"No se pudo guardar:\n{ex.Message}\n\nEl cierre fue cancelado.");
                        return false;
                    }
                    break;

                case ThreeWayResult.Discard:
                    if (currentPageVm is IPageWithPendingChanges pending)
                        pending.TryDiscardChanges();
                    break;

                case ThreeWayResult.Cancel:
                    return false;
            }
        }

        autoSave.Stop();
        projectLock.ReleaseLock();
        host.Session.SetReadOnly(false);

        host.UndoService.Clear();
        host.Session.NewProject(Environment.UserName);
        host.ProjectEdit.Discard();
        host.Documents.DiscardChanges();
        IsReadOnly = false;

        PostCloseNavigate();
        RefreshChrome();
        OnPropertyChanged(nameof(HasOpenProject));
        return true;
    }

    public async Task OpenProjectAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            IsProjectPickerOpen = false;

            if (host.ProjectWorkspace.HasOpenProject)
            {
                if (!await CloseProjectAsync())
                    return;
            }
            else if (currentPageVm is IPageWithPendingChanges pending && pending.HasPendingChanges)
            {
                if (!ShowPendingChangesOnOpenDialog())
                    return;
                pending.TryDiscardChanges();
            }

            var path = WpfDialogService.PromptOpenFile();
            if (path == null)
                return;

            await OpenProjectFromPathAsync(path);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task OpenRecentProjectAsync(string path)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            IsProjectPickerOpen = false;

            if (!File.Exists(path))
            {
                recentProjects.RemoveProject(path);
                RefreshRecentProjects();
                ShowMissingFileWarning(path);
                return;
            }

            if (host.ProjectWorkspace.HasOpenProject)
            {
                if (!await CloseProjectAsync())
                    return;
            }
            else if (currentPageVm is IPageWithPendingChanges pending && pending.HasPendingChanges)
            {
                if (!ShowPendingChangesOnOpenDialog())
                    return;
                pending.TryDiscardChanges();
            }

            await OpenProjectFromPathAsync(path);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void RemoveRecentProject(string path)
    {
        recentProjects.RemoveProject(path);
        RefreshRecentProjects();
    }

    private async Task OpenProjectFromPathAsync(string path)
    {
        var inspection = projectLock.InspectLock(path);
        bool acquired = false;
        if (inspection.IsWritableCandidate)
            acquired = projectLock.TryAcquireLock(path);

        if (!acquired && inspection.State is not ProjectLockState.NotLocked)
        {
            if (!WpfDialogService.Confirm("Proyecto bloqueado",
                    $"El archivo ya tiene un lock ({inspection.Message}).${Environment.NewLine}¿Desea abrirlo igualmente en modo solo lectura?",
                    isWarning: true))
                return;
        }

        IsReadOnly = !acquired;
        host.Session.SetReadOnly(IsReadOnly, IsReadOnly ? inspection.Message : "");

        try
        {
            await host.ProjectWorkspace.OpenAsync(path);
            host.Services.BudgetCalculation.ResetIncrementalCache();
            TryApplyCachedUfValue();
            host.UndoService.Clear();
            host.ProjectEdit.Discard();
            host.Documents.DiscardChanges();
            autoSave.Start();

            recentProjects.AddProject(host.Session.CurrentProjectPath);
            RefreshRecentProjects();
            RefreshChrome();
            RefreshCurrentPage();
            RequestNavigate(ShellRoute.Dashboard, force: true);
            OnPropertyChanged(nameof(HasOpenProject));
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
        if (IsReadOnly)
        {
            WpfDialogService.Warning("Guardar", "El proyecto está en modo solo lectura. Abra una copia escribible para guardar cambios.");
            return;
        }

        try
        {
            if (!TryApplyCurrentPageChanges())
                return;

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
        if (IsReadOnly)
        {
            WpfDialogService.Warning("Guardar como", "El proyecto está en modo solo lectura. Abra una copia escribible para usar Guardar como.");
            return;
        }

        string defaultName = ProjectTextValidator.MakeSafeFileName(host.Session.ProjectInfo.Nombre) + ProjectFileTypes.CurrentExtension;
        var path = WpfDialogService.PromptSaveFile(defaultName);
        if (path == null)
            return;

        var targetLock = projectLock.InspectLock(path);
        if (targetLock.State is ProjectLockState.LocalMachineAlive or ProjectLockState.RemoteRecent or ProjectLockState.Corrupt)
        {
            WpfDialogService.Warning("Guardar como", $"El destino ya está bloqueado o no es seguro ({targetLock.Message}).");
            return;
        }

        try
        {
            if (!TryApplyCurrentPageChanges())
                return;

            await host.ProjectWorkspace.SaveAsAsync(path);
            projectLock.ReleaseLock();
            if (projectLock.TryAcquireLock(host.Session.CurrentProjectPath))
                host.Session.SetReadOnly(false);
            autoSave.Start();
            recentProjects.AddProject(host.Session.CurrentProjectPath);
            RefreshRecentProjects();
            RefreshChrome();
            RefreshCurrentPage();
            WpfDialogService.Info("Guardar como", $"Copia guardada en:{Environment.NewLine}{host.Session.CurrentProjectPath}");
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Guardar como", ex.Message);
        }
    }

    private void OnSaved()
    {
        host.UndoService.OnSaved();
        AutoSaveService.DeleteAutoSave(host.Session.CurrentProjectPath);
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(RefreshChrome);
    }

    public void RefreshChrome()
    {
        OnPropertyChanged(nameof(ActiveProjectLabel));
        OnPropertyChanged(nameof(ActiveProjectPath));
        OnPropertyChanged(nameof(HasOpenProject));
        OnPropertyChanged(nameof(IsLandingScreen));
        UserInitials = SessionManager.UserInitials;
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

    private void TryApplyCachedUfValue()
    {
        if (host.Session.ValorUfClp > 0m) return;
        var currency = host.Session.ProjectCurrency;
        if (string.Equals(currency, "UF", StringComparison.OrdinalIgnoreCase)) return;

        var cached = EconomicIndicatorCache.TryRead();
        if (cached == null || EconomicIndicatorCache.IsStale(cached.FetchedAt)) return;

        host.Session.ValorUfClp = cached.UfClp;
        host.Session.MarkDirty();
    }

    private void RefreshRecentProjects()
    {
        recentProjectItems.Clear();
        foreach (var item in recentProjects.GetProjects())
            recentProjectItems.Add(item);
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

    private bool TryApplyCurrentPageChanges()
    {
        if (currentPageVm is IPageWithPendingChanges pending &&
            pending.HasPendingChanges &&
            currentPageVm is IPageWithCommitChanges commitPage)
            return commitPage.TryApplyChanges();

        return true;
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
            new QuickSearchItemVm("Nuevo proyecto", "Crear un nuevo presupuesto", "Ctrl+N", NewProjectAsync),
            new QuickSearchItemVm("Abrir proyecto", "Abrir un presupuesto existente", "Ctrl+O", OpenProjectAsync),
            new QuickSearchItemVm("Guardar proyecto", "Guardar los cambios actuales", "Ctrl+S", SaveProjectAsync),
            new QuickSearchItemVm("Guardar como", "Crear una copia con nuevo nombre", "Ctrl+Shift+S", SaveProjectAsAsync),
            new QuickSearchItemVm("Cerrar proyecto", "Cerrar el proyecto activo", "Ctrl+W", () => CloseProjectAsync()),
            new QuickSearchItemVm("Ir a revisión", "Abrir la vista de revisión", "F8", () => NavigateAsync(ShellRoute.Review)),
            new QuickSearchItemVm("Monedas", "Ver y editar tasas UF y dólar", "Alt+M", () => NavigateAsync(ShellRoute.Currency)),
            new QuickSearchItemVm("Preferencias", "Configuración global de la aplicación", "Alt+,", () => NavigateAsync(ShellRoute.Preferences)),
            new QuickSearchItemVm("Órdenes de cambio", "Administrar órdenes de cambio del proyecto", "Alt+C", () => NavigateAsync(ShellRoute.ChangeOrders)),
            new QuickSearchItemVm("Deshacer", "Deshacer la última acción", "Ctrl+Z", () => { Undo(); return Task.CompletedTask; }),
            new QuickSearchItemVm("Rehacer", "Rehacer la última acción deshecha", "Ctrl+Y", () => { Redo(); return Task.CompletedTask; })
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

    private static (UserControl View, object? ViewModel) CreateView(ShellRoute route, IShellNavigationHost shell, WpfAppHost appHost)
    {
        switch (route)
        {
            case ShellRoute.Dashboard:
            {
                var vm = new DashboardViewModel(shell, appHost);
                return (new DashboardView { DataContext = vm }, vm);
            }
            case ShellRoute.Project:
            {
                var vm = new ProjectViewModel(shell, appHost);
                return (new ProjectView { DataContext = vm }, vm);
            }
            case ShellRoute.Documents:
            {
                var vm = new DocumentsViewModel(shell, appHost);
                return (new DocumentsView { DataContext = vm }, vm);
            }
            case ShellRoute.Itemized:
            {
                var vm = new ItemizadoViewModel(shell, appHost);
                return (new ItemizadoView { DataContext = vm }, vm);
            }
            case ShellRoute.Takeoff:
            {
                var vm = new CubicacionFeature.CubicacionViewModel(shell, appHost);
                return (new CubicacionFeature.CubicacionView(vm), vm);
            }
            case ShellRoute.Apu:
            {
                var vm = new ApuFeature.ApuWorkspaceVm(shell, appHost);
                return (new ApuFeature.ApuView(vm), vm);
            }
            case ShellRoute.Templates:
            {
                var vm = new TemplatesFeature.PlantillasVm(shell, appHost);
                return (new TemplatesFeature.PlantillasView(vm), vm);
            }
            case ShellRoute.Prices:
            {
                var vm = new PriceBankViewModel(appHost);
                return (new PriceBankView { DataContext = vm }, vm);
            }
            case ShellRoute.Quotes:
            {
                var vm = new QuotesFeature.QuotesViewModel(shell, appHost);
                return (new QuotesFeature.QuotesView { DataContext = vm }, vm);
            }
            case ShellRoute.Purchases:
            {
                var vm = new PurchasesFeature.PurchaseListViewModel(shell, appHost);
                return (new PurchasesFeature.PurchaseListView { DataContext = vm }, vm);
            }
            case ShellRoute.Review:
            {
                var vm = new ReviewFeature.ReviewViewModel(shell, appHost);
                return (new ReviewFeature.ReviewView { DataContext = vm }, vm);
            }
            case ShellRoute.Versions:
            {
                var vm = new VersionsFeature.VersionsViewModel(shell, appHost);
                return (new VersionsFeature.VersionsView { DataContext = vm }, vm);
            }
            case ShellRoute.Delivery:
            {
                var vm = new DeliveryFeature.DeliveryViewModel(appHost);
                return (new DeliveryFeature.DeliveryView(vm), vm);
            }
            case ShellRoute.Export:
            {
                var vm = new ExportFeature.ExportViewModel(appHost);
                return (new ExportFeature.ExportView { DataContext = vm }, vm);
            }
            case ShellRoute.Currency:
            {
                var vm = new CurrencyViewModel(appHost);
                return (new CurrencyView { DataContext = vm }, vm);
            }
            case ShellRoute.Preferences:
            {
                var vm = new PreferencesViewModel(appHost);
                return (new PreferencesView { DataContext = vm }, vm);
            }
            case ShellRoute.ChangeOrders:
            {
                var vm = new ChangeOrdersViewModel(appHost);
                return (new ChangeOrdersView { DataContext = vm }, vm);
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

namespace PresupuestoElectrico;

public sealed partial class MainForm : IMonedasPageHost, IItemizadoPageHost, IPreciosPageHost, IPlantillasPageHost, IConjuntosPageHost, IRevisionPageHost, IApuPageHost, IDashboardPageHost, IProyectoPageHost, ICubicacionPageHost, ICubicacionSCPageHost, IPreferenciasPageHost, IPreferencesShell
{
    private readonly WorkspacePageFactory workspacePageFactory = new();
    private PageNavigator pageNavigator = null!;

    private void InitializeWorkspaceNavigation()
    {
        workspacePageFactory.Register(NavigationPage.Monedas, () => new MonedasWorkspacePage(CreateMonedasPageDeps()));
        workspacePageFactory.Register(NavigationPage.Exportar, () => new ExportarWorkspacePage(CreateExportarPageDeps()));
        workspacePageFactory.Register(NavigationPage.Itemizado, () => new ItemizadoWorkspacePage(CreateItemizadoPageDeps()));
        workspacePageFactory.Register(NavigationPage.Buscador, () => new PreciosWorkspacePage(CreatePreciosPageDeps()));
        workspacePageFactory.Register(NavigationPage.Plantillas, () => new PlantillasWorkspacePage(CreatePlantillasPageDeps()));
        workspacePageFactory.Register(NavigationPage.ConjuntosElectricos, () => new ConjuntosWorkspacePage(CreateConjuntosPageDeps()));
        workspacePageFactory.Register(NavigationPage.RevisionFinal, () => new RevisionWorkspacePage(CreateRevisionPageDeps()));
        workspacePageFactory.Register(NavigationPage.HojaCosto, () => new ApuWorkspacePage(CreateApuPageDeps()));
        workspacePageFactory.Register(NavigationPage.Dashboard, () => new DashboardWorkspacePage(CreateDashboardPageDeps()));
        workspacePageFactory.Register(NavigationPage.Proyecto, () => new ProyectoWorkspacePage(CreateProyectoPageDeps()));
        cubicacionPage = new CubicacionWorkspacePage(CreateCubicacionPageDeps());
        workspacePageFactory.Register(NavigationPage.Cubicacion, () => cubicacionPage);
        workspacePageFactory.Register(NavigationPage.CubicacionSC, () => new CubicacionSCWorkspacePage(CreateCubicacionSCPageDeps()));
        workspacePageFactory.Register(NavigationPage.Inicio, () => new InicioWorkspacePage(host => projectHub.PopulateProjectCenter(host)));
        workspacePageFactory.Register(NavigationPage.Preferencias, () => new PreferenciasWorkspacePage(CreatePreferenciasPageDeps()));
    }

    private MonedasPageDeps CreateMonedasPageDeps() => new(
        projectSession,
        services.CurrencyConversion,
        GetCachedBudgetCostBreakdown,
        FetchDailyIndicatorsAsync,
        this);

    private ExportarPageDeps CreateExportarPageDeps() => new(
        projectSession,
        services.BudgetCalculation,
        GetCachedBudgetCostBreakdown,
        Navigate,
        kind => finalReviewNavigation.RequestExportThroughFinalReview(kind),
        ExportProjectToBc3WithDialog,
        ImportProjectFromBc3WithDialog,
        () => ShowOfferPdfSettingsDialog(false),
        ShowPresentationLetterDialog,
        ExportPresentationLetterDocxWithDialog,
        ExportCubicacionReportExcelWithDialog,
        ExportCubicacionReportPdfWithDialog,
        ShowLetterheadDialog,
        () => SaveProjectWithDialog(false),
        LoadProjectWithDialog,
        ExportToJsonAsync);

    private ItemizadoPageDeps CreateItemizadoPageDeps() => new(projectSession, ItemizadoPageServices.From(services), this);

    private PreciosPageDeps CreatePreciosPageDeps() => new(projectSession, PreciosPageServices.From(services), this);

    private PlantillasPageDeps CreatePlantillasPageDeps() => new(
        projectSession,
        PlantillasPageServices.From(services),
        v => cubicacionUiState.CurrentTemplate = v,
        this);

    private ConjuntosPageDeps CreateConjuntosPageDeps() => new(projectSession, this);

    private RevisionPageDeps CreateRevisionPageDeps() => new(
        projectSession,
        RevisionPageServices.From(services),
        () => finalReviewNavigation.BuildCurrentFinalReviewSummary(),
        (itemId, codigo) => finalReviewNavigation.NavigateToCubicacionIssue(itemId, codigo),
        issue => finalReviewNavigation.NavigateToMaterialPriceIssue(issue),
        EditProjectSettings,
        scope => MarkProjectDirty(scope),
        () => InvalidateFinalReviewCache(),
        kind => finalReviewNavigation.BeginExportFromFinalReview(kind),
        () => finalReviewNavigation.PendingExportKind,
        this);

    private ApuPageDeps CreateApuPageDeps() => new(projectSession, ApuPageServices.From(services), this);

    private DashboardPageDeps CreateDashboardPageDeps() => new(
        projectSession,
        services.CurrencyConversion,
        new DashboardPageServices(
            projectSession,
            dashboardPresenter,
            workflowUi,
            finalReviewNavigation),
        this);

    private PreferenciasPageDeps CreatePreferenciasPageDeps() => new(userPreferences, projectSession, this);

    private ProyectoPageDeps CreateProyectoPageDeps() => new(
        projectSession,
        ProyectoPageServices.From(services),
        GetCachedBudgetCostBreakdown,
        () => finalReviewNavigation.BuildCurrentFinalReviewSummary(),
        this);

    private CubicacionPageDeps CreateCubicacionPageDeps() => new(projectSession, CubicacionPageServices.From(services), this);

    private CubicacionSCPageDeps CreateCubicacionSCPageDeps() => new(projectSession, CubicacionSCPageServices.From(services), this);

    void IMonedasPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IMonedasPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void IMonedasPageHost.RefreshChrome() => RefreshChrome();
    void IMonedasPageHost.SetStatus(string text) => status.Text = text;
    void IMonedasPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);

    Form IItemizadoPageHost.OwnerForm => this;
    void IItemizadoPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IItemizadoPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void IItemizadoPageHost.SetStatus(string text) => status.Text = text;
    void IItemizadoPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    void IItemizadoPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);
    void IItemizadoPageHost.Navigate(NavigationPage page) => Navigate(page);
    bool IItemizadoPageHost.Confirm(string title, string message, bool warning)
        => MessageBox.Show(
            this,
            message,
            title,
            MessageBoxButtons.YesNo,
            warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;

    string? IItemizadoPageHost.PickItemizadoExcelFile()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Archivos Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|Todos los archivos (*.*)|*.*",
            Title = "Importar itemizado desde Excel"
        };
        return dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
    }

    Form IPreciosPageHost.OwnerForm => this;
    void IPreciosPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IPreciosPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void IPreciosPageHost.SetStatus(string text) => status.Text = text;
    void IPreciosPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    void IPreciosPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);
    void IPreciosPageHost.Navigate(NavigationPage page) => Navigate(page);

    Form IPlantillasPageHost.OwnerForm => this;
    void IPlantillasPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IPlantillasPageHost.SetStatus(string text) => status.Text = text;
    void IPlantillasPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    void IPlantillasPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);
    void IPlantillasPageHost.RefreshChrome() => RefreshChrome();

    Form IConjuntosPageHost.OwnerForm => this;
    void IConjuntosPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IConjuntosPageHost.SetStatus(string text) => status.Text = text;
    void IConjuntosPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    void IConjuntosPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);
    void IConjuntosPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void IConjuntosPageHost.Navigate(NavigationPage page) => Navigate(page);

    Form IRevisionPageHost.OwnerForm => this;
    void IRevisionPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IRevisionPageHost.SetStatus(string text) => status.Text = text;
    void IRevisionPageHost.Navigate(NavigationPage page) => Navigate(page);
    void IRevisionPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);
    void IRevisionPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);

    void IApuPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IApuPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    void IApuPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void IApuPageHost.SetStatus(string text) => status.Text = text;
    void IApuPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);

    void IDashboardPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);

    void IProyectoPageHost.Navigate(NavigationPage page) => Navigate(page);
    Form IProyectoPageHost.OwnerForm => this;
    void IProyectoPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IProyectoPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void IProyectoPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    bool IProyectoPageHost.Confirm(string title, string message, bool warning)
        => MessageBox.Show(this, message, title, MessageBoxButtons.YesNo, warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;
    string IProyectoPageHost.UserDisplayName() => UserDisplayName();

    void ICubicacionPageHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void ICubicacionPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void ICubicacionPageHost.ReportError(Exception ex, string context, bool showUser) => ReportHandledException(ex, context, showUser);
    void ICubicacionPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    bool ICubicacionPageHost.Confirm(string title, string message, bool warning)
        => MessageBox.Show(
            this,
            message,
            title,
            MessageBoxButtons.YesNo,
            warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;
    void ICubicacionPageHost.Navigate(NavigationPage page) => Navigate(page);

    void ICubicacionSCPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs)
        => ShowToast(title, message, kind, durationMs);
    void ICubicacionSCPageHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);

    float IPreferenciasPageHost.CurrentFontSize => Font.Size;
    int IPreferenciasPageHost.MaterialGridPageSize
    {
        get => ShellState.MaterialGridPageSize;
        set => ShellState.MaterialGridPageSize = value;
    }
    bool IPreferenciasPageHost.SidebarCompactMode
    {
        get => ShellState.SidebarCompactMode;
        set => ShellState.SidebarCompactMode = value;
    }
    Form IPreferenciasPageHost.OwnerForm => this;
    void IPreferenciasPageHost.ZoomIn() => ZoomIn();
    void IPreferenciasPageHost.ZoomOut() => ZoomOut();
    void IPreferenciasPageHost.ZoomReset() => ZoomReset();
    void IPreferenciasPageHost.ApplyThemeFromPreferences() => ApplyThemeFromPreferences();
    void IPreferenciasPageHost.ApplySidebarCompactMode() => ApplySidebarCompactMode();
    void IPreferenciasPageHost.RefreshChrome() => RefreshChrome();
    void IPreferenciasPageHost.ShowCorporateThemeDialog() => ShowCorporateThemeDialog();
    void IPreferenciasPageHost.ShowReportDesignerDialog() => ShowReportDesignerDialog();
    void IPreferenciasPageHost.ShowProjectAlertRules() => ShowProactiveAlertsConfig();
    void IPreferenciasPageHost.SetStatus(string text) => status.Text = text;
    void IPreferenciasPageHost.Navigate(NavigationPage page) => Navigate(page);

    internal bool TryRenderWorkspacePage(NavigationPage page)
    {
        if (!workspacePageFactory.IsRegistered(page))
            return false;

        pageNavigator ??= new PageNavigator(() => workspace, workspacePageFactory);
        pageNavigator.Navigate(page);
        return true;
    }

    internal void RebindWorkspacePageNavigator()
    {
        pageNavigator?.ReleaseWorkspaceReference();
        pageNavigator = new PageNavigator(() => workspace, workspacePageFactory);
    }
}

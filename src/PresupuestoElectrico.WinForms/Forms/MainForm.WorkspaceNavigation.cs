namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly WorkspacePageFactory workspacePageFactory = new();
    private PageNavigator pageNavigator = null!;
    private WorkspaceNavigationCoordinator? workspaceNavigationCoordinator;

    private void InitializeWorkspaceNavigation()
    {
        workspacePageFactory.Register(NavigationPage.Monedas, () => new MonedasWorkspacePage(CreateMonedasPageDeps()));
        workspacePageFactory.Register(NavigationPage.Exportar, () => new ExportarWorkspacePage(CreateExportarPageDeps()));
        workspacePageFactory.Register(NavigationPage.Itemizado, () => new ItemizadoWorkspacePage(CreateItemizadoPageDeps()));
        workspacePageFactory.Register(NavigationPage.Buscador, () => new PreciosWorkspacePage(CreatePreciosPageDeps()));
        workspacePageFactory.Register(NavigationPage.ListaCompra, () => new PreciosWorkspacePage(CreatePreciosPageDeps()));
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
        workspacePageFactory.Register(NavigationPage.Versiones, () => new VersionesWorkspacePage(CreateVersionesPageDeps()));
        workspacePageFactory.Register(NavigationPage.OrdenesCambio, () => new OrdenesCambioWorkspacePage(CreateOrdenesCambioPageDeps()));
        workspacePageFactory.Register(NavigationPage.Cotizaciones, () => new PendingWorkspacePage(
            NavigationPage.Cotizaciones,
            "Cotizaciones de proveedores",
            "Gestión de cotizaciones y comparación de proveedores. Disponible próximamente."));
        workspacePageFactory.Register(NavigationPage.OfertaComercial, () => new PendingWorkspacePage(
            NavigationPage.OfertaComercial,
            "Oferta comercial",
            "Vista de oferta comercial con resumen ejecutivo, alcance y condiciones. Disponible próximamente."));
        workspacePageFactory.Register(NavigationPage.PaqueteFinal, () => new PendingWorkspacePage(
            NavigationPage.PaqueteFinal,
            "Paquete final del proyecto",
            "Generación del paquete completo de entrega con todos los documentos del proyecto. Disponible próximamente."));
    }

    private MonedasPageDeps CreateMonedasPageDeps() => new(
        projectSession,
        services.CurrencyConversion,
        GetCachedBudgetCostBreakdown,
        FetchDailyIndicatorsAsync,
        pageHosts);

    private ExportarPageDeps CreateExportarPageDeps() => new(
        projectSession,
        services.BudgetCalculation,
        GetCachedBudgetCostBreakdown,
        appNavigation.Navigate,
        kind => finalReviewNavigation.RequestExportThroughFinalReview(kind),
        () => ShowOfferPdfSettingsDialog(false),
        ShowPresentationLetterDialog,
        ExportPresentationLetterDocxWithDialog,
        ExportCubicacionReportExcelWithDialog,
        ExportCubicacionReportPdfWithDialog,
        ExportToJsonAsync);

    private ItemizadoPageDeps CreateItemizadoPageDeps() => new(projectSession, ItemizadoPageServices.From(services), appNavigation, pageHosts);

    private PreciosPageDeps CreatePreciosPageDeps() => new(projectSession, PreciosPageServices.From(services), appNavigation, pageHosts);

    private PlantillasPageDeps CreatePlantillasPageDeps() => new(
        projectSession,
        PlantillasPageServices.From(services),
        v => cubicacionUiState.CurrentTemplate = v,
        pageHosts);

    private ConjuntosPageDeps CreateConjuntosPageDeps() => new(projectSession, pageHosts);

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
        appNavigation,
        pageHosts);

    private ApuPageDeps CreateApuPageDeps() => new(projectSession, ApuPageServices.From(services), pageHosts);

    private DashboardPageDeps CreateDashboardPageDeps() => new(
        projectSession,
        services.CurrencyConversion,
        new DashboardPageServices(
            projectSession,
            dashboardPresenter,
            workflowUi,
            finalReviewNavigation),
        pageHosts);

    private PreferenciasPageDeps CreatePreferenciasPageDeps() => new(userPreferences, projectSession, appNavigation, pageHosts);

    private ProyectoPageDeps CreateProyectoPageDeps() => new(
        projectSession,
        ProyectoPageServices.From(services),
        GetCachedBudgetCostBreakdown,
        () => finalReviewNavigation.BuildCurrentFinalReviewSummary(),
        appNavigation,
        pageHosts);

    private CubicacionPageDeps CreateCubicacionPageDeps() => new(projectSession, CubicacionPageServices.From(services), appNavigation, pageHosts);

    private CubicacionSCPageDeps CreateCubicacionSCPageDeps() => new(projectSession, CubicacionSCPageServices.From(services), pageHosts);

    private VersionesPageDeps CreateVersionesPageDeps() => new(projectSession, pageHosts, () => GetCachedBudgetCostBreakdown().TotalVentaUf);

    private OrdenesCambioPageDeps CreateOrdenesCambioPageDeps() => new(projectSession, pageHosts);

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
        workspaceNavigationCoordinator?.Dispose();
        pageNavigator?.ReleaseWorkspaceReference();
        pageNavigator = new PageNavigator(() => workspace, workspacePageFactory);
        workspaceNavigationCoordinator = new WorkspaceNavigationCoordinator(appNavigation, pageNavigator);
    }

    private sealed class MainFormPageHostAdapter : IMonedasPageHost, IItemizadoPageHost, IPreciosPageHost, IPlantillasPageHost, IConjuntosPageHost, IRevisionPageHost, IApuPageHost, IDashboardPageHost, IProyectoPageHost, ICubicacionPageHost, ICubicacionSCPageHost, IPreferenciasPageHost, IVersionesPageHost, IOrdenesCambioPageHost
    {
        private readonly MainForm _form;

        internal MainFormPageHostAdapter(MainForm form) => _form = form;

        Form IItemizadoPageHost.OwnerForm => _form;
        Form IPreciosPageHost.OwnerForm => _form;
        Form IPlantillasPageHost.OwnerForm => _form;
        Form IConjuntosPageHost.OwnerForm => _form;
        Form IRevisionPageHost.OwnerForm => _form;
        Form IProyectoPageHost.OwnerForm => _form;
        Form IPreferenciasPageHost.OwnerForm => _form;

        void IMonedasPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IMonedasPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        void IMonedasPageHost.RefreshChrome() => _form.RefreshChrome();
        void IMonedasPageHost.SetStatus(string text) => _form.status.Text = text;
        void IMonedasPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);

        void IItemizadoPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IItemizadoPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        void IItemizadoPageHost.SetStatus(string text) => _form.status.Text = text;
        void IItemizadoPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void IItemizadoPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        bool IItemizadoPageHost.Confirm(string title, string message, bool warning) => MessageBox.Show(_form, message, title, MessageBoxButtons.YesNo, warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;
        string? IItemizadoPageHost.PickItemizadoExcelFile()
        {
            using var dlg = new OpenFileDialog
            {
                Filter = "Archivos Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|Todos los archivos (*.*)|*.*",
                Title = "Importar itemizado desde Excel"
            };

            return dlg.ShowDialog(_form) == DialogResult.OK ? dlg.FileName : null;
        }

        void IPreciosPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IPreciosPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        void IPreciosPageHost.SetStatus(string text) => _form.status.Text = text;
        void IPreciosPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void IPreciosPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);

        void IPlantillasPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IPlantillasPageHost.SetStatus(string text) => _form.status.Text = text;
        void IPlantillasPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void IPlantillasPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        void IPlantillasPageHost.RefreshChrome() => _form.RefreshChrome();

        void IConjuntosPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IConjuntosPageHost.SetStatus(string text) => _form.status.Text = text;
        void IConjuntosPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void IConjuntosPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        void IConjuntosPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);

        void IRevisionPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IRevisionPageHost.SetStatus(string text) => _form.status.Text = text;
        void IRevisionPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        void IRevisionPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);

        void IApuPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IApuPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void IApuPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        void IApuPageHost.SetStatus(string text) => _form.status.Text = text;
        void IApuPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);

        void IDashboardPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        void IDashboardPageHost.NavigateTo(NavigationPage page) => _form.Navigate(page);

        void IProyectoPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IProyectoPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        void IProyectoPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        bool IProyectoPageHost.Confirm(string title, string message, bool warning) => MessageBox.Show(_form, message, title, MessageBoxButtons.YesNo, warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;
        string IProyectoPageHost.UserDisplayName() => _form.UserDisplayName();

        void ICubicacionPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void ICubicacionPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        void ICubicacionPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        void ICubicacionPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        bool ICubicacionPageHost.Confirm(string title, string message, bool warning) => MessageBox.Show(_form, message, title, MessageBoxButtons.YesNo, warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;

        void ICubicacionSCPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void ICubicacionSCPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);

        float IPreferenciasPageHost.CurrentFontSize => _form.Font.Size;
        int IPreferenciasPageHost.MaterialGridPageSize
        {
            get => _form.ShellState.MaterialGridPageSize;
            set => _form.ShellState.MaterialGridPageSize = value;
        }
        bool IPreferenciasPageHost.SidebarCompactMode
        {
            get => _form.ShellState.SidebarCompactMode;
            set => _form.ShellState.SidebarCompactMode = value;
        }
        void IPreferenciasPageHost.ZoomIn() => _form.ZoomIn();
        void IPreferenciasPageHost.ZoomOut() => _form.ZoomOut();
        void IPreferenciasPageHost.ZoomReset() => _form.ZoomReset();
        void IPreferenciasPageHost.ApplyThemeFromPreferences() => _form.ApplyThemeFromPreferences();
        void IPreferenciasPageHost.ApplySidebarCompactMode() => _form.ApplySidebarCompactMode();
        void IPreferenciasPageHost.RefreshChrome() => _form.RefreshChrome();
        void IPreferenciasPageHost.ShowCorporateThemeDialog() => _form.ShowCorporateThemeDialog();
        void IPreferenciasPageHost.ShowReportDesignerDialog() => _form.ShowReportDesignerDialog();
        void IPreferenciasPageHost.ShowProjectAlertRules() => _form.ShowProactiveAlertsConfig();
        void IPreferenciasPageHost.SetStatus(string text) => _form.status.Text = text;

        Form IVersionesPageHost.OwnerForm => _form;
        void IVersionesPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IVersionesPageHost.SetStatus(string text) => _form.status.Text = text;
        void IVersionesPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void IVersionesPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        void IVersionesPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        string IVersionesPageHost.UserDisplayName() => _form.UserDisplayName();

        Form IOrdenesCambioPageHost.OwnerForm => _form;
        void IOrdenesCambioPageHost.PushUndoPoint(string description) => _form.PushUndoPoint(description);
        void IOrdenesCambioPageHost.SetStatus(string text) => _form.status.Text = text;
        void IOrdenesCambioPageHost.ShowToast(string title, string message, ToastKind kind, int durationMs) => _form.ShowToast(title, message, kind, durationMs);
        void IOrdenesCambioPageHost.ReportError(Exception ex, string context, bool showUser) => _form.ReportHandledException(ex, context, showUser);
        void IOrdenesCambioPageHost.MarkProjectDirty(params string[] scopes) => _form.MarkProjectDirty(scopes);
        string IOrdenesCambioPageHost.UserDisplayName() => _form.UserDisplayName();
        bool IOrdenesCambioPageHost.Confirm(string title, string message, bool warning) =>
            MessageBox.Show(_form, message, title, MessageBoxButtons.YesNo, warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;
    }
}

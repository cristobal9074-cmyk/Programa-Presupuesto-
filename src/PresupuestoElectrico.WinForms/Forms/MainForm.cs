
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm : Form, IProjectLifecycleShell, IProjectHubShell
{
    private readonly AppServices services;
    private readonly ShellServices shell;
    private readonly BudgetProjectSession projectSession = new();
    private CubicacionWorkspacePage cubicacionPage = null!;

    private Panel sidebar = new();
    private Panel main = new();
    private AppToastHost toastHost = null!;
    private Panel header = new();
    private Panel toolbar = new();
    private WorkspaceHostControl workspace = new();
    private AppTitleBar appTitleBar = null!;
    private AppNavigationBar? appNavigationBar;
    private Button? btnStatusAlerts = null;

    private bool sidebarConnectivityEventsInstalled = false;
    private bool isNavigatingPage = false;
    private bool sidebarCompactMode = false;
    private Label status = new();
    private AppStatusBar? modernStatusBar;
    private Button? btnUndo = null;
    private Button? btnRedo = null;
    // Hist.: ToolTips por área, no singleton global. Evita flickering entre sidebar, header y workspace.
    private readonly ToolTip sidebarTip = CreateShellToolTip("Navegación");
    private readonly ToolTip headerTip = CreateShellToolTip("Acciones");
    private readonly ToolTip workspaceTip = CreateShellToolTip("Ayuda de cálculo");
    private AppNavigationService appNavigation = null!;
    private readonly MainFormPageHostAdapter pageHosts;
    private BudgetPresenter budgetPresenter = null!;
    private DashboardPresenter dashboardPresenter = null!;
    private CubicacionPresenter cubicacionPresenter = null!;
    private ApuPresenter apuPresenter = null!;
    private ExportPresenter exportPresenter = null!;
    private NavigationPage currentNavigationPage => appNavigation?.CurrentPage ?? NavigationPage.Inicio;
    // Hist.: currentPage es solo lectura. La navegación con efectos secundarios debe pasar
    // explícitamente por Navigate(...), evitando que asignar una propiedad dispare cambios de UI.
    private string currentPage => appNavigation?.CurrentKey ?? NavigationPageCatalog.ToKey(NavigationPage.Inicio);
    private readonly CubicacionUiState cubicacionUiState = new();
    private readonly MaterialesUiState materialesUiState = new();

    // Datos del presupuesto: BudgetProjectSession (ver MainForm.ProjectState.cs).
    // Controles de módulos: cada *WorkspacePage en Features/.
    // Chrome del shell: sidebar, header, workspace y barras de estado.

    public MainForm() : this(AppServices.CreateDefault())
    {
    }

    public MainForm(AppServices? services)
    {
        this.services = services ?? AppServices.CreateDefault();
        this.shell = ShellServices.From(this.services);
        pageHosts = new MainFormPageHostAdapter(this);
        ShellState = new ShellProjectStateAccessor(this);
        ShellOps = new ShellOperationsAccessor(this);
        ShellPersistence = new ShellPersistenceAccessor(this);
        ShellNavigation = new ShellNavigationAccessor(this);
        ShellPresentation = new ShellPresentationAccessor(this);
        ShellLayout = new ShellLayoutAccessor(this);
        budgetPresenter = new BudgetPresenter(BudgetPresenterServices.From(this.services), projectSession);
        dashboardPresenter = new DashboardPresenter(DashboardPresenterServiceFactory.From(this.services), projectSession);
        cubicacionPresenter = new CubicacionPresenter(CubicacionPageServices.From(this.services), projectSession);
        apuPresenter = new ApuPresenter(ApuPresenterServices.From(this.services), projectSession);
        exportPresenter = new ExportPresenter(ExportPresenterServices.From(this.services), projectSession);
        InitializeNavigation();
        InitializeFinalReviewNavigation();
        InitializeWorkspaceNavigation();
        InitializePageHeader();
        InitializeWindowChrome();
        InstallProjectSessionSubscriptions();
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Presupuesto Eléctrico PRO";
        MinimumSize = new Size(1100, 700);
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        BackColor = AppTheme.Bg;
        Icon = AppLogo.CreateWindowIcon();
        Font = AppTheme.Fonts.Body();
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        DoubleBuffered = true;
        KeyPreview = true;
        KeyDown += MainForm_KeyDown;
        Resize += (_, _) =>
        {
            UpdateCustomTitleBarState();
            ApplyNativeRoundedCorners();
        };

        InitializeProjectPersistence();
        InitializeApuAutoSync();
        SeedData();
        InitializeShellComposition();
        InitializeUserPreferences();
        InitializeOnboarding();
        InitializeGlobalSearch();
        InitializeProjectLifecycle();
        InitializeProjectHub();
        InitializeProjectHistory();
        InitializeShellUi();
        InitializeWorkflowUi();
        InitializeContextualTooltips();
        InitializeProfessionalErgonomics();
        InitializeExportShell();
        InitializeBudgetStatusHistory();
        BuildShell();
        LoadAndApplyPreferences();
        FormClosing += (_, _) =>
        {
            CaptureAndSavePreferences();
            DisposeContextualToolTips();
        };

        // V2.5.3:
        // No cargar Cubicación dentro del constructor.
        // En el constructor todavía puede no existir el handle de ventana de WinForms.
        // La primera pantalla se carga cuando el formulario ya está visible.
        Shown += async (_, _) =>
        {
            ApplyCustomMaximizedBounds();
            UpdateCustomTitleBarState();
            ApplyNativeRoundedCorners();
            SafeInitialNavigate();
            ApplyLastPage();
            MaybeShowCompanySetup();
            await RefreshIndicatorsOnStartupAsync();
            _ = CheckForUpdatesAsync();
        };
    }

    private void SafeInitialNavigate()
    {
        try
        {
            Navigate(NavigationPage.Inicio);
            ApplyReadableTextLayout();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "No se pudo cargar el centro de proyectos.\n\n" + ex.Message,
                "Presupuesto Eléctrico PRO",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
    }

    private void SeedData()
    {
        // Hist. USER PREFERENCES:
        // Sin itemizado de prueba.
        // Sin materiales de prueba.
        // Sin cubicación de prueba.
        // Sin plantillas de prueba.
        //
        // El proyecto inicia vacío para cargar datos reales del usuario.
        Itemizado.Clear();
        Materiales.Clear();
        Cubicacion.Clear();
        Plantillas.Clear();
        BudgetVersions.Clear();
        Apus.Clear();
        CubicacionCellComments.Clear();
        TechnicalValidationRules.Clear();
        RealCosts.Clear();
        PartidaWorkflow.Clear();
        PartidaTimeline.Clear();
        ProactiveAlertRules.Clear();
        OrdenesCambio.Clear();
        projectSession.OfferPdfSettings = new OfferPdfSettings();
        activeBudgetVersionId = "";
        qtyHeadersByItem.Clear();
        ZonasProyecto.Clear();
        Mediciones.Clear();
        InvalidateMaterialSearchIndex();
    }


    private void AddMaterial(string c, string d, string u, string cat, decimal mat, decimal mo)
    {
        Materiales.Add(new MaterialRow { Codigo = c, Descripcion = d, Unidad = u, Categoria = cat, Subcategoria = "", Subcategoria2 = "", TipoInstalacion = "", EspecificacionTecnica = "", MatUf = mat, MoUf = mo });
        InvalidateMaterialSearchIndex();
    }


    private void InvalidateMaterialSearchIndex()
    {
        materialesUiState.MaterialSearchDirty = true;
        materialesUiState.MaterialPvcHighlightCache.Clear();
        InvalidateMaterialFilterOptions();
        InvalidateFinalReviewCache("materiales");
    }


    private void InvalidateMaterialFilterOptions()
    {
        materialesUiState.MaterialFilterOptionsDirty = true;
    }


    private void EnsureMaterialSearchIndex()
    {
        if (!materialesUiState.MaterialSearchDirty) return;

        materialesUiState.MaterialSearchIndex.Clear();
        materialesUiState.MaterialPvcHighlightCache.Clear();

        var builtIndex = shell.MaterialSearch.Search.BuildIndex(Materiales);
        materialesUiState.MaterialSearchIndex.AddRange(builtIndex);

        foreach (var entry in builtIndex)
        {
            bool isPvc = entry.CodigoKey.StartsWith("PVC", StringComparison.OrdinalIgnoreCase)
                || entry.DescripcionKey.Contains("PVC", StringComparison.OrdinalIgnoreCase);
            materialesUiState.MaterialPvcHighlightCache[entry.Material] = isPvc;
        }

        materialesUiState.MaterialSearchDirty = false;
    }


    private bool IsPvcMaterialFromSearchIndex(MaterialRow material)
    {
        if (material == null) return false;

        EnsureMaterialSearchIndex();
        return materialesUiState.MaterialPvcHighlightCache.TryGetValue(material, out bool isPvc) && isPvc;
    }


    private List<MaterialRow> FindMaterialMatches(string search, int limit = 50)
    {
        EnsureMaterialSearchIndex();
        return shell.MaterialSearch.Search.FindMatches(search, Materiales, materialesUiState.MaterialSearchIndex, limit);
    }


    private List<MaterialRow> FindMaterialMatches(string search, MaterialCatalogFilter? filter, int limit = 50)
    {
        EnsureMaterialSearchIndex();
        return shell.MaterialSearch.Search.FindMatches(search, Materiales, materialesUiState.MaterialSearchIndex, filter, limit);
    }


}

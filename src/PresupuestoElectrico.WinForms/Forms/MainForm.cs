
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

public sealed partial class MainForm : Form
{
    private readonly AppServices services;
    private readonly BudgetProjectSession projectSession = new();
    private CubicacionPage cubicacionPage = null!;

    private Panel sidebar = new();
    private Panel main = new();
    private Panel header = new();
    private Panel toolbar = new();
    private Panel workspace = new();
    private Panel appTitleBar = new();
    private Label? lblTitleBarProject = null;
    private Label? lblTitleBarMaximize = null;
    private Label? lblTitleBarAlerts = null;
    private FlowLayoutPanel? headerBreadcrumbFlow = null;
    private readonly Dictionary<string, SidebarNavButton> navButtons = new();
    private readonly Dictionary<string, Control> topNavTabs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Label> topNavBadgeDots = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SidebarModuleGroup> navGroups = new();
    private SidebarProjectCard? sidebarProjectCard = null;
    private Label? lblSidebarFooter = null;
    private Label? lblSidebarAlertBadge = null;
    private Button? btnStatusAlerts = null;
    private bool sidebarConnectivityEventsInstalled = false;
    private bool isNavigatingPage = false;
    private bool sidebarCompactMode = false;
    private Panel? alertsFlyout = null;
    private System.Windows.Forms.Timer? alertsFlyoutTimer = null;
    private readonly List<NotificationHistoryItem> notificationHistory = new();
    private Panel? dashboardExpandedChartPanel = null;
    private System.Threading.CancellationTokenSource? dashboardLoadCts = null;
    private Label status = new();
    private Panel modernStatusBar = new();
    private Label lblStatusDot = new();
    private AnimatedStatusPill lblStatusAutosave = new();
    private Label lblStatusConnectivity = new();
    private Label lblStatusVersion = new();
    private Label lblStatusBudget = new();
    private StatusPill pillBudgetStatus = new();
    private Button? btnUndo = null;
    private Button? btnRedo = null;
    // Hist.: ToolTips por área, no singleton global. Evita flickering entre sidebar, header y workspace.
    private readonly ToolTip sidebarTip = CreateShellToolTip("Navegación");
    private readonly ToolTip headerTip = CreateShellToolTip("Acciones");
    private readonly ToolTip workspaceTip = CreateShellToolTip("Ayuda de cálculo");
    private readonly NavigationService navigationService = new(NavigationPage.Inicio);
    private BudgetPresenter budgetPresenter = null!;
    private DashboardPresenter dashboardPresenter = null!;
    private CubicacionPresenter cubicacionPresenter = null!;
    private ApuPresenter apuPresenter = null!;
    private ExportPresenter exportPresenter = null!;
    private NavigationPresenter navigationPresenter = null!;
    private NavigationPage currentNavigationPage => navigationService.CurrentPage;
    // Hist.: currentPage es solo lectura. La navegación con efectos secundarios debe pasar
    // explícitamente por Navigate(...), evitando que asignar una propiedad dispare cambios de UI.
    private string currentPage => navigationService.CurrentKey;
    private readonly CubicacionUiState cubicacionUiState = new();
    private readonly MaterialesUiState materialesUiState = new();
    private const int CubicacionLeftDefaultWidth = 470;
    private const int CubicacionLeftMinWidth = 485;
    private const int QtyColumnCount = 50;
    private const int QtyVisibleColumns = 5;
    private const int QtyColumnWidth = 72;
    // Estado persistente del proyecto: centralizado en BudgetProjectSession.
    // Mantener estos miembros como propiedades conserva compatibilidad con los partials existentes,
    // pero el dato real ya no vive en MainForm.

    private DataGridView gridItemizado = new();
    private DataGridView gridPartidas = new();
    // Hist.: Cubicación usa UNA sola grilla unificada con columnas congeladas
    // (Código/Descripción/Ud), 50 zonas al centro y costos a la derecha.
    // gridQty y gridCost quedan como alias de la misma grilla para compatibilidad
    // con el código existente; las columnas conservan sus nombres únicos
    // (Codigo, Descripcion, Unidad, Q1..Qn, Cantidad, FormulaTotal, Mat, Mo, Unit, Total).
    private DataGridView gridFixed = new();
    private DataGridView gridQty => gridFixed;
    private DataGridView gridCost => gridFixed;
    private DataGridView gridMateriales = new();
    private DataGridView gridPlantillas = new();
    private DataGridView gridPlantillaItems = new();
    private DataGridView gridRevisionFinal = new();
    private DataGridView? gridItemizadoCubicacionPreview = null;
    private Label? lblItemizadoCubicacionPreviewTitle = null;
    private Label? lblItemizadoCubicacionPreviewTotals = null;
    private int itemizadoDragRowIndex = -1;
    private string finalReviewFilter = "Todos";
    private bool exportAllowedFromFinalReview = false;
    private string pendingFinalReviewExport = "";
    private string materialesActiveTab = "Catalogo";
    private string dashboardActivePanel = "Resumen";

    private Label lblSelectedPartida = new();
    private Label lblSuggestion = new();
    private Label lblCubicacionProgress = new();
    private ProgressBar progressCubicacion = new();
    private Button btnPrevPartida = new();
    private Button btnNextPartida = new();
    private TextBox? txtCubicacionSearch;
    private readonly HashSet<string> collapsedTitleIds = new(StringComparer.OrdinalIgnoreCase);
    private TextBox txtSector = new();
    private Label lblKpiMat = new();
    private Label lblKpiMo = new();
    private Label lblKpiTotal = new();
    private Label lblCubicacionLeftProgress = new();

    public MainForm() : this(AppServices.CreateDefault())
    {
    }

    public MainForm(AppServices? services)
    {
        this.services = services ?? AppServices.CreateDefault();
        budgetPresenter = new BudgetPresenter(this.services, projectSession);
        dashboardPresenter = new DashboardPresenter(this.services, projectSession);
        cubicacionPresenter = new CubicacionPresenter(this.services, projectSession);
        apuPresenter = new ApuPresenter(this.services, projectSession);
        exportPresenter = new ExportPresenter(this.services, projectSession);
        navigationPresenter = new NavigationPresenter(navigationService);
        InitializePageRenderers();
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

        InitializeAutoSave();
        SeedData();
        BuildShell();
        LoadAndApplyPreferences();
        FormClosing += (_, _) =>
        {
            CaptureAndSavePreferences();
            dashboardLoadCts?.Cancel();
            dashboardLoadCts?.Dispose();
            DisposeContextualToolTips();
        };
        InstallReadableTextLayoutGuard();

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
        };
    }

    private void SafeInitialNavigate()
    {
        try
        {
            Navigate("Inicio");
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
        offerPdfSettings = new OfferPdfSettings();
        activeBudgetVersionId = "";
        qtyHeadersByItem.Clear();
        ZonasProyecto.Clear();
        Mediciones.Clear();
        ClearCalculadoraMemory();
        InvalidateMaterialSearchIndex();
    }


    private void AddMaterial(string c, string d, string u, string cat, decimal mat, decimal mo)
    {
        Materiales.Add(new MaterialRow { Codigo = c, Descripcion = d, Unidad = u, Categoria = cat, Subcategoria = "", Subcategoria2 = "", TipoInstalacion = "", EspecificacionTecnica = "", MatUf = mat, MoUf = mo });
        InvalidateMaterialSearchIndex();
    }


    private void InvalidateMaterialSearchIndex()
    {
        materialSearchDirty = true;
        materialPvcHighlightCache.Clear();
        InvalidateMaterialFilterOptions();
        InvalidateFinalReviewCache("materiales");
    }


    private void InvalidateMaterialFilterOptions()
    {
        materialFilterOptionsDirty = true;
    }


    private void EnsureMaterialSearchIndex()
    {
        if (!materialSearchDirty) return;

        materialSearchIndex.Clear();
        materialPvcHighlightCache.Clear();

        var builtIndex = services.MaterialSearch.BuildIndex(Materiales);
        materialSearchIndex.AddRange(builtIndex);

        foreach (var entry in builtIndex)
        {
            bool isPvc = entry.CodigoKey.StartsWith("PVC", StringComparison.OrdinalIgnoreCase)
                || entry.DescripcionKey.Contains("PVC", StringComparison.OrdinalIgnoreCase);
            materialPvcHighlightCache[entry.Material] = isPvc;
        }

        materialSearchDirty = false;
    }


    private bool IsPvcMaterialFromSearchIndex(MaterialRow material)
    {
        if (material == null) return false;

        EnsureMaterialSearchIndex();
        return materialPvcHighlightCache.TryGetValue(material, out bool isPvc) && isPvc;
    }


    private List<MaterialRow> FindMaterialMatches(string search, int limit = 50)
    {
        EnsureMaterialSearchIndex();
        return services.MaterialSearch.FindMatches(search, Materiales, materialSearchIndex, limit);
    }


    private List<MaterialRow> FindMaterialMatches(string search, MaterialCatalogFilter? filter, int limit = 50)
    {
        EnsureMaterialSearchIndex();
        return services.MaterialSearch.FindMatches(search, Materiales, materialSearchIndex, filter, limit);
    }


}

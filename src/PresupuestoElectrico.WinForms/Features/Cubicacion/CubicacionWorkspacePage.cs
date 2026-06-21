using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class CubicacionWorkspacePage : WorkspacePageBase, IWin32Window, INavigationAware
{
    private readonly CubicacionPageDeps _deps;
    private readonly CubicacionCompositionService _composition = new();
    private bool _isActive;
    private readonly ToolTip workspaceTip = new ToolTip { AutomaticDelay = 500, AutoPopDelay = 8000, InitialDelay = 500 };
    private const int QtyColumnCount = 50;
    private const int QtyVisibleColumns = 5;
    private const int QtyColumnWidth = 72;
    private const int CubicacionLeftDefaultWidth = 470;
    private const int CubicacionLeftMinWidth = 485;

    private DataGridView gridFixed = new();
    private DataGridView gridPartidas = new();
    private string currentItemId = "";
    private Label status = new();
    private bool internalNavigation;
    private bool loadingCubicacion;
    private int cubicacionGridTotalRows;
    private int cubicacionGridPageIndex;
    private Label lblCubicacionPageInfo = new();
    private readonly List<(MaterialRow Material, string CodigoKey, string DescripcionKey, string SearchKey)> materialSearchIndex = new();

    // Fields referenced across cubicacion partials but not declared in any single partial
    internal bool InlineMaterialSuggestVisible => inlineMaterialPanel != null && inlineMaterialPanel.Visible;

    private TextBox? currentCodigoEditor;
    private Panel? inlineMaterialPanel;
    private ListBox? inlineMaterialList;
    private int editingQtyRow = -1;
    private int editingFixedRow = -1;
    private int inlineMaterialRowIndex = -1;
    private string cubicacionEditOriginalValue = "";

    internal DataGridView GridPartidas => gridPartidas;
    internal DataGridView GridFixed => gridFixed;

    public override NavigationPage Page => NavigationPage.Cubicacion;

    public CubicacionWorkspacePage(CubicacionPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        cubicacionPresenter = new CubicacionPresenter(_deps.Services, _deps.Session);
    }

    public override void OnNavigatedTo()
    {
        _isActive = true;
        Controls.Clear();
        ShowCubicacion();
    }

    void INavigationAware.OnNavigatedTo(NavigationContext? context)
    {
        if (context is CubicacionNavigationContext cubicacionContext
            && !string.IsNullOrWhiteSpace(cubicacionContext.ItemId))
        {
            currentItemId = cubicacionContext.ItemId.Trim();
        }
    }

    public override void OnNavigatedFrom()
    {
        _isActive = false;
        FlushCubicacionEdits();
    }

    protected override void Dispose(bool disposing)
    {
        // Instancia singleton del shell; no destruir al cambiar de ruta.
    }

    private CubicacionPageServices services => _deps.Services;
    private BudgetProjectSession projectSession => _deps.Session;
    private List<ZonaProyecto> ZonasProyecto => projectSession.ZonasProyecto;
    private List<ItemizadoRow> Itemizado => projectSession.Itemizado;
    private List<CubicacionRow> Cubicacion => projectSession.Cubicacion;
    private List<MaterialRow> Materiales => projectSession.Materiales;
    private List<TemplateRow> Plantillas => projectSession.Plantillas;
    private List<ConjuntoElectricoRow> ConjuntosElectricos => projectSession.ConjuntosElectricos;
    private List<ApuRow> Apus => projectSession.Apus;
    private Dictionary<string, string[]> qtyHeadersByItem => projectSession.QtyHeadersByItem;
    private List<MeasurementLineRow> Mediciones => projectSession.Mediciones;

    private void PushUndoPoint(string reason, bool captureUiState = true, bool markDirty = true)
    {
        _deps.Host.PushUndoPoint(reason);
    }

    private void ShowToast(string title, string message = "", ToastKind kind = ToastKind.Info, int visibleMilliseconds = 4200)
        => _deps.Host.ShowToast(title, message, kind, visibleMilliseconds);

    private bool ConfirmAction(string title, string message, bool warning = false)
        => _deps.Host.Confirm(title, message, warning);

    private void MarkProjectDirty(params string[] scopes)
        => _deps.Host.MarkProjectDirty(scopes);

    private void ReportHandledException(Exception ex, string context, bool showUser)
        => _deps.Host.ReportError(ex, context, showUser);

    private void SetContextualToolTip(Control? control, string text)
    {
        if (control == null) return;
        workspaceTip.SetToolTip(control, text);
    }

    private DataGridView MakeCubicacionGrid(bool gray = false)
    {
        var g = new DataGridView
        {
            BackgroundColor = gray ? AppTheme.DisabledSurface : AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderSoft,
            ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            ScrollBars = ScrollBars.None,
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            StandardTab = false,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };

        g.ColumnHeadersDefaultCellStyle.BackColor = gray ? AppTheme.DisabledSurface : AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.Navy;
        g.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersDefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;

        g.DefaultCellStyle.BackColor = gray ? AppTheme.DisabledSurface : AppTheme.Panel;
        g.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.Font = AppTheme.Fonts.Table();
        g.DefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        g.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
        g.AlternatingRowsDefaultCellStyle.BackColor = gray
            ? AppTheme.GridHeaderSoft
            : ProfessionalGridAlternateBack();
        g.AlternatingRowsDefaultCellStyle.ForeColor = AppTheme.TextDark;

        g.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        g.KeyDown += CubicacionGrid_KeyDown;
        g.EditingControlShowing += CubicacionGrid_EditingControlShowing;
        EnableDoubleBuffer(g);
        InstallProfessionalGridHover(g);
        ApplyLargeGridPerformanceProfile(g);
        ProfessionalUiStyles.ApplyExcelGrid(g);
        AppTheme.ApplyGridHeaderTypography(g);
        return g;
    }

    private Color ProfessionalGridAlternateBack()
    {
        return AppTheme.IsDarkMode ? AppTheme.GridAlt : AppTheme.GridAlt;
    }

    private Color ProfessionalGridHoverBack()
    {
        return AppTheme.IsDarkMode ? AppTheme.GridHover : AppTheme.GridHover;
    }

    private void InstallProfessionalGridHover(DataGridView grid)
    {
        if (grid == null) return;
        var originalColors = new Dictionary<DataGridViewRow, Color>();
        DataGridViewRow? hoveredRow = null;
        void RestoreHover()
        {
            if (hoveredRow != null && !hoveredRow.IsNewRow && originalColors.TryGetValue(hoveredRow, out var original))
            {
                hoveredRow.DefaultCellStyle.BackColor = original;
                originalColors.Remove(hoveredRow);
            }
            hoveredRow = null;
        }
        grid.CellMouseEnter += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
            var row = grid.Rows[e.RowIndex];
            if (row.IsNewRow || ReferenceEquals(row, hoveredRow)) return;
            RestoreHover();
            hoveredRow = row;
            originalColors[row] = row.DefaultCellStyle.BackColor;
            row.DefaultCellStyle.BackColor = ProfessionalGridHoverBack();
        };
        grid.MouseLeave += (_, _) => RestoreHover();
        grid.RowsRemoved += (_, _) => { originalColors.Clear(); hoveredRow = null; };
        grid.Disposed += (_, _) => originalColors.Clear();
    }

    private void ApplyLargeGridPerformanceProfile(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        grid.AllowUserToResizeRows = false;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowTemplate.Height = AppTheme.Metrics.GridRowHeight;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        AppTheme.ApplyProfessionalGridTheme(grid);
    }

    private static void EnableDoubleBuffer(Control control)
    {
        typeof(Control).InvokeMember("DoubleBuffered",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
            null, control, new object[] { true });
    }

    private static Button ActionButton(string text, Color bg, Color fg, int width)
    {
        int resolvedWidth = AppTheme.Controls.PreferredButtonWidth(text, minWidth: width, maxWidth: 280);
        return new Button
        {
            Text = text,
            Width = resolvedWidth,
            Height = AppTheme.Metrics.ButtonHeight,
            MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight),
            BackColor = bg,
            ForeColor = fg,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = AppTheme.Pad(0, 0, 0, 4),
            AutoEllipsis = true
        };
    }

    private static string FormatQty(decimal v) =>
        v == Math.Truncate(v) ? v.ToString("0") : v.ToString("0.##");

    private static string FormatUfDisplay(decimal value) =>
        value.ToString("0.###", CultureInfo.CurrentCulture);

    private static string Safe(string? text) =>
        string.IsNullOrWhiteSpace(text) ? "-" : text.Trim();

    private const int WM_SETREDRAW = 0x000B;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    // ── UI fields referenced from partials ──
    private Control workspace => this;
    private TextBox txtCubicacionSearch = new();
    private string partidasItemFilter = "";
    private Label lblCubicacionLeftProgress = new();
    private Label lblSelectedPartida = new();
    private Label lblSuggestion = new();
    private Label lblCubicacionProgress = new();
    private Button btnPrevPartida = new();
    private Button btnNextPartida = new();
    private Label lblKpiMat = new();
    private Label lblKpiMo = new();
    private Label lblKpiTotal = new();

    // ── Right info panel fields ──
    private Label lblRightCodigo = new();
    private Label lblRightDescripcion = new();
    private Label lblRightUnidad = new();
    private Label lblRightCantidad = new();
    private Label lblRightMat = new();
    private Label lblRightMo = new();
    private Label lblRightTotal = new();
    private ProgressBar progressCubicacion = new();
    private int cubicacionGridPageSize = 50;
    private HashSet<string> collapsedTitleIds = new();
    private readonly CubicacionPresenter cubicacionPresenter;
    private Dictionary<string, decimal> projectVariables => projectSession.ProjectInfo.Variables;

    // ── Inline material autocomplete state ──
    private string inlineMaterialRawQuery = "";
    private MaterialCatalogFilter? inlineMaterialActiveFilter;
    private List<MaterialRow> inlineMaterialMatches = new();
    private FlowLayoutPanel? inlineMaterialChipBar;

    // ── Project info proxies ──
    private List<CubicacionCellCommentRow> CubicacionCellComments => projectSession.ProjectInfo.CubicacionCellComments;
    private decimal herramientasPct => projectSession.ProjectInfo.HerramientasPct;
    private decimal mermasPct => projectSession.ProjectInfo.MermasPct;
    private decimal riesgoPct => projectSession.ProjectInfo.RiesgoPct;
    private decimal descuentoPct => projectSession.ProjectInfo.DescuentoPct;
    private decimal ivaPct => projectSession.ProjectInfo.IvaPct;

    // ── State from MainForm ──
    private string currentClientName => projectSession.ProjectInfo.Cliente;
    private string currentLocation => projectSession.ProjectInfo.Ubicacion;
    private string currentBudgetStatus => projectSession.ProjectInfo.EstadoPresupuesto;
    private DateTime projectCreatedAt => projectSession.ProjectInfo.FechaCreacion;
    private DateTime projectModifiedAt => projectSession.ProjectInfo.FechaModificacion;
    private string currentPage => _isActive ? "Cubicacion" : "";
    private decimal valorUfClp => projectSession.ProjectInfo.ValorUfClp;
    private decimal tipoCambioUsdClp => projectSession.ProjectInfo.TipoCambioUsdClp;
    private decimal gastosGeneralesPct => projectSession.ProjectInfo.GastosGeneralesPct;
    private decimal utilidadPct => projectSession.ProjectInfo.UtilidadPct;
    private decimal metrosCuadrados => projectSession.ProjectInfo.MetrosCuadrados;

    IntPtr IWin32Window.Handle => FindForm()?.Handle ?? IntPtr.Zero;

    // ── Utility methods ──
    private string ProjectCurrencyLabel()
    {
        string label = (projectSession.ProjectInfo.MonedaPresupuesto ?? "").Trim().ToUpperInvariant();
        return string.IsNullOrWhiteSpace(label) ? "UF" : label;
    }

    private string ProjectCurrencyNumberFormat() =>
        services.CurrencyConversion.GetNumberFormat(ProjectCurrencyLabel());

    private decimal ConvertUfToProjectCurrency(decimal uf)
    {
        var info = projectSession.ProjectInfo;
        return services.CurrencyConversion.ConvertUfToCurrency(uf, ProjectCurrencyLabel(), info.ValorUfClp, info.TipoCambioUsdClp);
    }

    private string FormatMoneyFromUf(decimal uf)
    {
        var info = projectSession.ProjectInfo;
        return services.CurrencyConversion.FormatMoneyFromUf(uf, ProjectCurrencyLabel(), info.ValorUfClp, info.TipoCambioUsdClp);
    }

    private string FormatMoneyFromUfCompact(decimal uf)
    {
        var info = projectSession.ProjectInfo;
        return services.CurrencyConversion.FormatMoneyFromUfCompact(uf, ProjectCurrencyLabel(), info.ValorUfClp, info.TipoCambioUsdClp);
    }

    private static void DrawBorder(Control c, Graphics g)
    {
        if (c.Width <= 2 || c.Height <= 2) return;
        using var p = new Pen(AppTheme.BorderSoft, 1f);
        g.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
    }

    private void BeginSmoothUpdate(Control control)
    {
        if (control == null || control.IsDisposed) return;
        control.SuspendLayout();
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
    }

    private void EndSmoothUpdate(Control control)
    {
        if (control == null || control.IsDisposed) return;
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
        control.ResumeLayout(true);
        if (control.IsDisposed) return;
        control.Invalidate(true);
        if (control.IsHandleCreated)
            control.Update();
    }

    private readonly Dictionary<DataGridView, (string Title, string Subtitle, string ActionLabel, Action? Action)> _gridEmptyStates = new();

    private void UpdateGridEmptyState(DataGridView grid, string emptyMessage, string emptyActionHint = "", Action? action = null)
    {
        SetGridEmptyState(grid, emptyMessage, emptyActionHint, "", action);
    }

    private void EnsureMaterialSearchIndex()
    {
        if (materialSearchIndex.Count == 0 && Materiales.Count > 0)
        {
            var builtIndex = services.MaterialSearch.BuildIndex(Materiales);
            materialSearchIndex.Clear();
            materialSearchIndex.AddRange(builtIndex);
        }
    }

    private void InvalidateMaterialSearchIndex()
    {
        materialSearchIndex.Clear();
    }

    private void ReloadMaterialAdvancedFilterOptions(bool force = false)
    {
    }

    private void LoadMaterialesGrid(string filter, bool resetPage = true)
    {
    }

    private string ProjectTitle()
    {
        var name = projectSession.ProjectInfo.Nombre;
        return string.IsNullOrWhiteSpace(name) ? "Proyecto sin nombre" : name;
    }

    private string UserDisplayName()
    {
        var name = projectSession.ProjectInfo.UsuarioNombre;
        return string.IsNullOrWhiteSpace(name) ? Environment.UserName : name;
    }

    private string UserRole()
    {
        var role = projectSession.ProjectInfo.UsuarioRol;
        return string.IsNullOrWhiteSpace(role) ? "Usuario" : role.Trim();
    }

    private Panel CleanCard(string title, string subtitle = "")
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };
        p.Paint += (_, e) =>
        {
            DrawCleanCard(p, e.Graphics);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };
        var lbl = new Label
        {
            Text = title, Location = new Point(18, 14), AutoSize = false,
            Size = new Size(320, 22), Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel, AutoEllipsis = true
        };
        p.Controls.Add(lbl);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle, Location = new Point(18, 36), AutoSize = false,
                Size = new Size(320, 18), Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted, BackColor = AppTheme.Panel, AutoEllipsis = true
            };
            p.Controls.Add(sub);
        }
        return p;
    }

    private void DrawCleanCard(Control c, Graphics g)
    {
        AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
    }

    private DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            BackgroundColor = AppTheme.Panel, BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false, GridColor = AppTheme.BorderSoft,
            ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            Font = AppTheme.Fonts.Table(),
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersDefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        g.DefaultCellStyle.BackColor = AppTheme.Panel;
        g.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        g.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.AlternatingRowsDefaultCellStyle.BackColor = ProfessionalGridAlternateBack();
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        EnableDoubleBuffer(g);
        InstallProfessionalGridHover(g);
        ApplyLargeGridPerformanceProfile(g);
        ProfessionalUiStyles.ApplyTableGrid(g);
        AppTheme.ApplyGridHeaderTypography(g);
        return g;
    }

    private void UpdateHeaderBreadcrumbText()
    {
        if (!string.IsNullOrWhiteSpace(currentItemId)) return;
        if (lblSelectedPartida != null && !lblSelectedPartida.IsDisposed)
            lblSelectedPartida.Text = "Sin partida seleccionada";
        if (lblSuggestion != null && !lblSuggestion.IsDisposed)
            lblSuggestion.Text = "";
    }

    private string CubicacionKpiHelpText(string title) => title switch
    {
        "Mat." => "Costo de materiales de la partida seleccionada. No incluye mano de obra, gastos generales ni utilidad.",
        "M.O." => "Costo de mano de obra de la partida seleccionada. No incluye materiales ni gastos generales.",
        "Total partida" => "Costo directo total de la partida (materiales + M.O.). Sin gastos generales ni utilidad.",
        _ => ""
    };

    private string BuildCubicacionItemSignature(string itemId)
    {
        var rows = services.Cubicacion.GetRowsForItem(Cubicacion, itemId);
        int hc = rows.Count;
        long hash = 0;
        foreach (var r in rows)
            hash ^= (r.Codigo?.GetHashCode() ?? 0) * 397;
        return $"{itemId}:{hc}:{hash}";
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

    // ── Overloads for UpdateGridEmptyState ──
    private void UpdateGridEmptyState(DataGridView grid, string key, string title, string subtitle, string actionLabel, Action? action)
    {
        UpdateGridEmptyState(grid, key, title, subtitle, actionLabel, action, false);
    }

    private void UpdateGridEmptyState(DataGridView grid, string key, string title, string subtitle, string actionLabel, Action? action, bool forceVisible)
    {
        if (grid == null || grid.IsDisposed) return;
        bool shouldShow = (grid.Rows.Count == 0 || forceVisible) && !string.IsNullOrEmpty(title);
        SetGridEmptyState(grid, shouldShow ? title : "", shouldShow ? subtitle : "", shouldShow ? actionLabel : "", shouldShow ? action : null);
    }

    private void SetGridEmptyState(DataGridView grid, string title, string subtitle, string actionLabel, Action? action)
    {
        if (grid == null || grid.IsDisposed) return;
        bool isNew = !_gridEmptyStates.ContainsKey(grid);
        _gridEmptyStates[grid] = (title, subtitle, actionLabel, action);
        if (isNew)
        {
            grid.Paint += OnGridEmptyStatePaint;
            grid.Click += OnGridEmptyStateClick;
        }
        grid.Invalidate();
    }

    private void OnGridEmptyStatePaint(object? sender, PaintEventArgs e)
    {
        if (sender is not DataGridView grid || grid.Rows.Count > 0) return;
        if (!_gridEmptyStates.TryGetValue(grid, out var state) || string.IsNullOrEmpty(state.Title)) return;

        var rect = grid.ClientRectangle;
        using var bg = new SolidBrush(grid.BackgroundColor);
        e.Graphics.FillRectangle(bg, rect);

        bool hasAction = !string.IsNullOrEmpty(state.ActionLabel);
        int blockH = 26 + (string.IsNullOrEmpty(state.Subtitle) ? 0 : 44) + (hasAction ? 36 : 0);
        int y = Math.Max(12, (rect.Height - blockH) / 2);

        TextRenderer.DrawText(e.Graphics, state.Title, AppTheme.Fonts.Body(FontStyle.Bold),
            new Rectangle(rect.X + 20, y, rect.Width - 40, 26),
            AppTheme.Navy, TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);

        if (!string.IsNullOrEmpty(state.Subtitle))
        {
            TextRenderer.DrawText(e.Graphics, state.Subtitle, AppTheme.Fonts.BodySmall(),
                new Rectangle(rect.X + 20, y + 30, rect.Width - 40, 44),
                AppTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
        }

        if (hasAction)
        {
            int linkY = y + 30 + (string.IsNullOrEmpty(state.Subtitle) ? 0 : 44) + 4;
            TextRenderer.DrawText(e.Graphics, $"→ {state.ActionLabel}", AppTheme.Fonts.Body(FontStyle.Bold),
                new Rectangle(rect.X + 20, linkY, rect.Width - 40, 26),
                AppTheme.Blue, TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    private void OnGridEmptyStateClick(object? sender, EventArgs e)
    {
        if (sender is not DataGridView grid || grid.Rows.Count > 0) return;
        if (!_gridEmptyStates.TryGetValue(grid, out var state) || state.Action == null) return;
        state.Action.Invoke();
    }

    private static decimal ParseDecimal(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0m;
        return decimal.TryParse(text.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var val) ? val : 0m;
    }

    private void SafeBeginInvoke(Action callback)
    {
        var ctrl = this;
        if (ctrl != null && !ctrl.IsDisposed && ctrl.IsHandleCreated)
            ctrl.BeginInvoke(callback);
        else
            callback();
    }

    private bool IsTemplateReference(TemplateItemRow item)
    {
        if (item == null) return false;
        return string.Equals((item.Clase ?? "").Trim(), "PLANTILLA", StringComparison.OrdinalIgnoreCase)
            || string.Equals((item.Tipo ?? "").Trim(), "TPL", StringComparison.OrdinalIgnoreCase);
    }

    private List<CubicacionRow> BuildCubicacionRowsFromTemplate(TemplateRow tpl, ItemizadoRow partida, out List<string> warnings)
    {
        var result = services.Template.BuildCubicacionRowsFromTemplate(tpl, partida, Plantillas, Materiales);
        warnings = result.Warnings;
        return result.Rows;
    }

    private static void SelectGridRowByCellValue(DataGridView grid, string columnName, string value, string preferredCell)
    {
        if (grid == null || string.IsNullOrWhiteSpace(value)) return;
        foreach (DataGridViewRow row in grid.Rows)
        {
            var cell = row.Cells[columnName];
            if (cell != null && string.Equals((cell.Value ?? "").ToString(), value, StringComparison.OrdinalIgnoreCase))
            {
                row.Selected = true;
                grid.CurrentCell = row.Cells[preferredCell] ?? cell;
                try { grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index - 2); } catch { }
                return;
            }
        }
    }

    private void UndoLastAction()
    {
        _deps.Host.PushUndoPoint("Deshacer");
    }

    private void RedoLastAction()
    {
        _deps.Host.PushUndoPoint("Rehacer");
    }

    private void ImportItemizadoFromExcel()
    {
        _deps.Navigation.Navigate(NavigationPage.Itemizado);
    }
}

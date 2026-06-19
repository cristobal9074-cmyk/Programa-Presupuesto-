using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class PreciosWorkspacePage : WorkspacePageBase
{
    private readonly PreciosPageDeps _deps;
    private readonly SmoothPanel _hubContent = new();
    private List<Button>? _materialesTabButtons;
    private string materialesActiveTab = "Catalogo";

    private DataGridView gridMateriales = new();
    private SearchBox txtMaterialGridSearch = new();
    private Label lblMaterialGridPageInfo = new();
    private Button btnMaterialFirstPage = new();
    private Button btnMaterialPrevPage = new();
    private Button btnMaterialNextPage = new();
    private Button btnMaterialLastPage = new();
    private ComboBox cboMaterialPageSize = new();
    private ComboBox cboMaterialCategoria = new();
    private ComboBox cboMaterialSubcategoria = new();
    private ComboBox cboMaterialSubcategoria2 = new();
    private ComboBox cboMaterialTipoInstalacion = new();
    private SearchBox txtMaterialSpecFilter = new();

    private bool updatingMaterialFilterControls;
    private bool materialFilterOptionsDirty = true;
    private string materialGridFilter = "";
    private int materialGridPageIndex;
    private int materialGridPageSize = 250;
    private int materialGridTotalVisible;
    private bool loadingMaterialGrid;
    private string materialGridColumnsCurrencyLabel = "";
    private int materialGridSearchRequestId;

    private System.Windows.Forms.Timer? materialGridSearchDebounceTimer;
    private string pendingMaterialGridFilter = "";
    private bool pendingMaterialGridResetPage = true;

    public override NavigationPage Page => NavigationPage.Buscador;

    public PreciosWorkspacePage(PreciosPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;

        string? pendingTab = projectSession.PendingBuscadorTab;
        if (!string.IsNullOrWhiteSpace(pendingTab))
        {
            materialesActiveTab = pendingTab;
            projectSession.PendingBuscadorTab = null;
        }

        Controls.Add(BuildMaterialesHub());
        CheckPendingMaterialSelection();
    }

    public override void OnNavigatedTo()
    {
        string? pendingTab = projectSession.PendingBuscadorTab;
        if (!string.IsNullOrWhiteSpace(pendingTab))
        {
            materialesActiveTab = pendingTab;
            projectSession.PendingBuscadorTab = null;
            if (_materialesTabButtons != null)
                ActivateMaterialesTab(_materialesTabButtons, materialesActiveTab);
        }

        if (string.Equals(materialesActiveTab, "Catalogo", StringComparison.OrdinalIgnoreCase)
            && gridMateriales != null && !gridMateriales.IsDisposed)
            LoadMaterialesGrid(materialGridFilter, resetPage: false);

        CheckPendingMaterialSelection();
    }

    private AppServices services => _deps.Services;
    private BudgetProjectSession projectSession => _deps.Session;
    private List<MaterialRow> Materiales => _deps.Session.Materiales;
    private List<CubicacionRow> Cubicacion => _deps.Session.Cubicacion;
    private List<ApuRow> Apus => _deps.Session.Apus;

    private void PushUndoPoint(string reason, bool captureUiState = true)
    {
        _deps.Host.PushUndoPoint(reason);
    }

    private void ShowToast(string title, string message, ToastKind kind, int visibleMilliseconds = 4200)
    {
        _deps.Host.ShowToast(title, message, kind, visibleMilliseconds);
    }

    private void MarkProjectDirty(params string[] scopes)
    {
        _deps.Host.MarkProjectDirty(scopes);
    }

    private void ReportHandledException(Exception ex, string context, bool showUser = true)
    {
        _deps.Host.ReportError(ex, context);
    }

    private void Navigate(string pageKey)
    {
        if (Enum.TryParse<NavigationPage>(pageKey, out var page))
            _deps.Host.Navigate(page);
    }

    private string ProjectTitle()
    {
        return projectSession.ProjectInfo.Nombre;
    }

    private string UserDisplayName()
    {
        return projectSession.ProjectInfo.UsuarioNombre;
    }

    private string ProjectCurrencyLabel()
    {
        string moneda = projectSession.ProjectInfo.MonedaPresupuesto;
        return string.IsNullOrWhiteSpace(moneda) ? "UF" : moneda.Trim();
    }

    private string ProjectCurrencyNumberFormat()
    {
        string moneda = ProjectCurrencyLabel();
        return moneda.Equals("UF", StringComparison.OrdinalIgnoreCase) ? "N4" : "N0";
    }

    private decimal ConvertUfToProjectCurrency(decimal uf)
    {
        decimal valorUf = projectSession.ProjectInfo.ValorUfClp;
        string moneda = projectSession.ProjectInfo.MonedaPresupuesto;
        return moneda.Equals("UF", StringComparison.OrdinalIgnoreCase) || valorUf <= 0
            ? uf
            : uf * valorUf;
    }

    private decimal ConvertProjectCurrencyToUf(decimal value)
    {
        decimal valorUf = projectSession.ProjectInfo.ValorUfClp;
        string moneda = projectSession.ProjectInfo.MonedaPresupuesto;
        if (moneda.Equals("UF", StringComparison.OrdinalIgnoreCase) || valorUf <= 0 || value == 0)
            return value;
        return value / valorUf;
    }

    private void InvalidateMaterialSearchIndex()
    {
        materialSearchDirty = true;
        materialPvcHighlightCache.Clear();
        InvalidateMaterialFilterOptionsFromPage();
    }

    private void InvalidateMaterialFilterOptionsFromPage()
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

    private bool materialSearchDirty = true;
    private List<(MaterialRow Material, string CodigoKey, string DescripcionKey, string SearchKey)> materialSearchIndex = new();
    private Dictionary<MaterialRow, bool> materialPvcHighlightCache = new();

    private void CheckPendingMaterialSelection()
    {
        string? pending = projectSession.PendingMaterialSelectionCode;
        if (string.IsNullOrWhiteSpace(pending)) return;
        projectSession.PendingMaterialSelectionCode = null;

        materialGridFilter = pending;
        txtMaterialGridSearch.Text = pending;
        LoadMaterialesGrid(pending, resetPage: true);

        for (int i = 0; i < gridMateriales.Rows.Count; i++)
        {
            string rowCode = gridMateriales.VirtualMode && i < materialGridVirtualRows.Count
                ? materialGridVirtualRows[i].Codigo
                : Convert.ToString(gridMateriales.Rows[i].Cells["Codigo"].Value) ?? "";
            if (!string.Equals(rowCode.Trim(), pending.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            gridMateriales.ClearSelection();
            gridMateriales.Rows[i].Selected = true;
            gridMateriales.CurrentCell = gridMateriales.Rows[i].Cells["Mat"];
            gridMateriales.Focus();
            gridMateriales.BeginEdit(true);
            _deps.Host.SetStatus($"Completa el precio MAT/M.O. para {pending}.");
            return;
        }
    }

    public void FocusMaterialPrice(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return;
        projectSession.PendingMaterialSelectionCode = code;
        _deps.Host.Navigate(NavigationPage.Buscador);
    }

    private sealed record PriceFeedRow(string Codigo, decimal MatUf, decimal MoUf, string? Fecha);

    private string NextNewMaterialCode()
    {
        int seq = Materiales.Count + 1;
        string code;
        do
        {
            code = $"NUEVO-{seq:000}";
            seq++;
        }
        while (Materiales.Any(m => m.Codigo.Equals(code, StringComparison.OrdinalIgnoreCase)));
        return code;
    }

    private void AddMaterialPrice()
    {
        var code = NextNewMaterialCode();
        Materiales.Add(new MaterialRow
        {
            Codigo = code,
            Descripcion = "Nuevo material",
            Unidad = "UN",
            Categoria = "General",
            Subcategoria = "Sin clasificar",
            Subcategoria2 = "",
            TipoInstalacion = "Sin definir",
            EspecificacionTecnica = "",
            Marca = "",
            EquivalenciaKey = "",
            Proveedor = "Por definir",
            FechaPrecio = DateTime.Today,
            MatUf = 0,
            MoUf = 0
        });
        InvalidateMaterialSearchIndex();
        ReloadMaterialAdvancedFilterOptions(force: true);
        if (txtMaterialGridSearch != null)
            txtMaterialGridSearch.Text = code;
        else
            LoadMaterialesGrid(code, resetPage: true);
        for (int i = 0; i < gridMateriales.Rows.Count; i++)
        {
            string rowCode = gridMateriales.VirtualMode && i < materialGridVirtualRows.Count
                ? materialGridVirtualRows[i].Codigo
                : Convert.ToString(gridMateriales.Rows[i].Cells["Codigo"].Value) ?? "";
            if (string.Equals(rowCode, code, StringComparison.OrdinalIgnoreCase))
            {
                gridMateriales.CurrentCell = gridMateriales.Rows[i].Cells["Codigo"];
                gridMateriales.BeginEdit(true);
                break;
            }
        }
    }

    private void DeleteSelectedMaterialPrice()
    {
        if (gridMateriales.CurrentRow == null) return;
        var code = GetMaterialCodeFromCurrentGridRow();
        if (string.IsNullOrWhiteSpace(code)) return;
        if (MessageBox.Show($"¿Eliminar material de lista de precios?\n\n{code}", "Eliminar material", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        Materiales.RemoveAll(m => m.Codigo.Equals(code, StringComparison.OrdinalIgnoreCase));
        InvalidateMaterialSearchIndex();
        ReloadMaterialAdvancedFilterOptions(force: true);
        LoadMaterialesGrid(materialGridFilter, resetPage: false);
        _deps.Host.SetStatus($"Material eliminado: {code}");
    }

    private void ClearMateriales()
    {
        if (Materiales.Count == 0) return;
        if (MessageBox.Show("¿Vaciar toda la lista de precios?", "Vaciar lista de precios", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        Materiales.Clear();
        InvalidateMaterialSearchIndex();
        ReloadMaterialAdvancedFilterOptions(force: true);
        materialGridFilter = "";
        materialGridPageIndex = 0;
        ClearMaterialAdvancedFilters();
        if (txtMaterialGridSearch != null) txtMaterialGridSearch.Text = "";
        else LoadMaterialesGrid("", resetPage: true);
        _deps.Host.SetStatus("Lista de precios vaciada.");
    }

    private void SaveMaterialesFromGrid()
    {
        if (loadingMaterialGrid) return;
        if (gridMateriales == null || gridMateriales.Columns.Count == 0) return;
        if (gridMateriales.VirtualMode)
        {
            SaveMaterialesVirtualRowsFromGrid();
            return;
        }
        var usedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool materialChanged = false;
        bool taxonomyChanged = false;
        for (int r = 0; r < gridMateriales.Rows.Count; r++)
        {
            var row = gridMateriales.Rows[r];
            if (row.IsNewRow) continue;
            string originalCode = Convert.ToString(row.Tag) ?? "";
            string code = (Convert.ToString(row.Cells["Codigo"].Value) ?? "").Trim();
            string desc = (Convert.ToString(row.Cells["Descripcion"].Value) ?? "").Trim();
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(desc)) continue;
            if (string.IsNullOrWhiteSpace(code)) code = NextNewMaterialCode();
            if (!usedCodes.Add(code))
            {
                row.DefaultCellStyle.BackColor = AppTheme.ErrorSoft;
                continue;
            }
            var conflict = Materiales.FirstOrDefault(m =>
                !string.IsNullOrWhiteSpace(code)
                && m.Codigo.Equals(code, StringComparison.OrdinalIgnoreCase)
                && (string.IsNullOrWhiteSpace(originalCode) || !m.Codigo.Equals(originalCode, StringComparison.OrdinalIgnoreCase)));
            if (conflict != null && !string.Equals(originalCode, code, StringComparison.OrdinalIgnoreCase))
            {
                row.DefaultCellStyle.BackColor = AppTheme.ErrorSoft;
                _deps.Host.SetStatus($"Código duplicado no guardado: {code}. Cambia el código para evitar sobrescribir otro material.");
                continue;
            }
            var mat = Materiales.FirstOrDefault(m =>
                !string.IsNullOrWhiteSpace(originalCode) && m.Codigo.Equals(originalCode, StringComparison.OrdinalIgnoreCase));
            mat ??= Materiales.FirstOrDefault(m => m.Codigo.Equals(code, StringComparison.OrdinalIgnoreCase));
            bool isNewMaterial = mat == null;
            if (mat == null)
            {
                mat = new MaterialRow();
                Materiales.Add(mat);
            }
            string unidad = (Convert.ToString(row.Cells["Unidad"].Value) ?? "UN").Trim();
            if (string.IsNullOrWhiteSpace(unidad)) unidad = "UN";
            string categoria = (Convert.ToString(row.Cells["Categoria"].Value) ?? "General").Trim();
            if (string.IsNullOrWhiteSpace(categoria)) categoria = "General";
            string subcategoria = (Convert.ToString(row.Cells["Subcategoria"].Value) ?? "").Trim();
            string subcategoria2 = (Convert.ToString(row.Cells["Subcategoria2"].Value) ?? "").Trim();
            string tipoInstalacion = (Convert.ToString(row.Cells["TipoInstalacion"].Value) ?? "").Trim();
            string especificacionTecnica = (Convert.ToString(row.Cells["EspecificacionTecnica"].Value) ?? "").Trim();
            string marca = gridMateriales.Columns.Contains("Marca") ? (Convert.ToString(row.Cells["Marca"].Value) ?? "").Trim() : "";
            string equivalencia = gridMateriales.Columns.Contains("Equivalencia") ? (Convert.ToString(row.Cells["Equivalencia"].Value) ?? "").Trim() : "";
            string proveedor = gridMateriales.Columns.Contains("Proveedor") ? (Convert.ToString(row.Cells["Proveedor"].Value) ?? "").Trim() : "";
            DateTime fechaPrecio = mat.FechaPrecio == default ? DateTime.Today : mat.FechaPrecio;
            if (gridMateriales.Columns.Contains("FechaPrecio"))
            {
                string rawFecha = Convert.ToString(row.Cells["FechaPrecio"].Value) ?? "";
                if (!string.IsNullOrWhiteSpace(rawFecha) && DateTime.TryParse(rawFecha, out var parsedFecha))
                    fechaPrecio = parsedFecha.Date;
            }
            decimal matUf = ConvertProjectCurrencyToUf(ParseDecimal(Convert.ToString(row.Cells["Mat"].Value) ?? "0"));
            decimal moUf = ConvertProjectCurrencyToUf(ParseDecimal(Convert.ToString(row.Cells["Mo"].Value) ?? "0"));
            bool rowChanged = isNewMaterial
                || !string.Equals(mat.Codigo, code, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.Descripcion, desc, StringComparison.Ordinal)
                || !string.Equals(mat.Unidad, unidad, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.Categoria, categoria, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.Subcategoria, subcategoria, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.Subcategoria2, subcategoria2, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.TipoInstalacion, tipoInstalacion, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.EspecificacionTecnica, especificacionTecnica, StringComparison.Ordinal)
                || !string.Equals(mat.Marca, marca, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.EquivalenciaKey, equivalencia, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.Proveedor, proveedor, StringComparison.OrdinalIgnoreCase)
                || mat.FechaPrecio.Date != fechaPrecio.Date
                || mat.MatUf != matUf
                || mat.MoUf != moUf;
            bool rowTaxonomyChanged = isNewMaterial
                || !string.Equals(mat.Categoria, categoria, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.Subcategoria, subcategoria, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.Subcategoria2, subcategoria2, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(mat.TipoInstalacion, tipoInstalacion, StringComparison.OrdinalIgnoreCase);
            mat.Codigo = code;
            mat.Descripcion = desc;
            mat.Unidad = unidad;
            mat.Categoria = categoria;
            mat.Subcategoria = subcategoria;
            mat.Subcategoria2 = subcategoria2;
            mat.TipoInstalacion = tipoInstalacion;
            mat.EspecificacionTecnica = especificacionTecnica;
            mat.Marca = marca;
            mat.EquivalenciaKey = equivalencia;
            mat.Proveedor = proveedor;
            mat.FechaPrecio = fechaPrecio;
            mat.MatUf = matUf;
            mat.MoUf = moUf;
            if (rowChanged) mat.UltimaActualizacionPrecio = DateTime.Now;
            if (rowChanged) materialChanged = true;
            if (rowTaxonomyChanged) taxonomyChanged = true;
            row.Tag = mat.Codigo;
        }
        if (!materialChanged) return;
        InvalidateMaterialSearchIndex();
        if (taxonomyChanged) ReloadMaterialAdvancedFilterOptions(force: true);
        _deps.Host.SetStatus(taxonomyChanged
            ? "Catálogo actualizado: filtros técnicos recalculados."
            : "Catálogo de materiales actualizado en memoria.");
    }

    private static decimal ParseDecimal(string value)
    {
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal result))
            return result;
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.CurrentCulture, out result))
            return result;
        return 0m;
    }

    private async System.Threading.Tasks.Task SyncPriceFeedAsync(Button btn)
    {
        // This reads from MainForm._prefs which is private.
        // For now this is a simplified version showing the mechanism.
        btn.Enabled = false;
        btn.Text = "Sincronizando…";
        _deps.Host.SetStatus("Sincronizando banco de precios…");
        int updated = 0;
        int errors = 0;
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            // URLs would come from preferences — simplified stub
            // Full implementation reads from _prefs.PriceFeedUrls
            _deps.Host.SetStatus("Configura URLs de precios en Preferencias.");
        }
        finally
        {
            btn.Enabled = true;
            btn.Text = "Sincronizar precios ↓";
        }
        if (updated > 0)
        {
            MarkProjectDirty("materiales");
            LoadMaterialesGrid(materialGridFilter, resetPage: false);
        }
        _deps.Host.SetStatus(errors > 0
            ? $"Sincronización completada con errores: {updated} precios actualizados, {errors} URLs fallidas."
            : $"Precios actualizados: {updated} materiales sincronizados.");
    }

    // ── Hub layout ──────────────────────────────────────────────────────────

    private SmoothPanel BuildMaterialesHub()
    {
        var root = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.Controls.Add(layout);

        var tabBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(AppTheme.SpaceMD, 6, AppTheme.SpaceMD, 4),
            Margin = AppTheme.Pad(0)
        };
        layout.Controls.Add(tabBar, 0, 0);

        _hubContent.Dock = DockStyle.Fill;
        _hubContent.BackColor = AppTheme.Bg;
        _hubContent.Margin = AppTheme.Pad(0);
        _hubContent.Padding = AppTheme.Pad(0);
        layout.Controls.Add(_hubContent, 0, 1);

        var buttons = new List<Button>();
        var btnCatalogo = MaterialesTabButton("Catálogo", "Catalogo");
        var btnCompra = MaterialesTabButton("Lista de compra", "Compra");
        var btnAuditoria = MaterialesTabButton("Auditoría", "Auditoria");
        buttons.Add(btnCatalogo);
        buttons.Add(btnCompra);
        buttons.Add(btnAuditoria);

        tabBar.Controls.Add(btnCatalogo);
        tabBar.Controls.Add(btnCompra);
        tabBar.Controls.Add(btnAuditoria);

        _materialesTabButtons = buttons;

        btnCatalogo.Click += (_, _) => ActivateMaterialesTab(buttons, "Catalogo");
        btnCompra.Click += (_, _) => ActivateMaterialesTab(buttons, "Compra");
        btnAuditoria.Click += (_, _) => ActivateMaterialesTab(buttons, "Auditoria");

        ActivateMaterialesTab(buttons, materialesActiveTab);
        return root;
    }

    private Button MaterialesTabButton(string text, string key)
    {
        var button = new Button
        {
            Text = text,
            Tag = key,
            Width = key == "Compra" ? 142 : 112,
            Height = 32,
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };
        button.FlatAppearance.BorderSize = 1;
        return button;
    }

    private void ActivateMaterialesTab(List<Button> buttons, string? tab)
    {
        string clean = string.IsNullOrWhiteSpace(tab) ? "Catalogo" : tab.Trim();
        if (!clean.Equals("Compra", StringComparison.OrdinalIgnoreCase) &&
            !clean.Equals("Auditoria", StringComparison.OrdinalIgnoreCase))
            clean = "Catalogo";
        materialesActiveTab = clean;

        foreach (var button in buttons)
        {
            bool active = string.Equals(Convert.ToString(button.Tag), clean, StringComparison.OrdinalIgnoreCase);
            button.BackColor = active ? AppTheme.Blue : AppTheme.Panel;
            button.ForeColor = active ? Color.White : AppTheme.Navy;
            button.FlatAppearance.BorderColor = active ? AppTheme.Blue : AppTheme.Border;
            button.FlatAppearance.MouseOverBackColor = active ? AppTheme.Blue : AppTheme.LightBlue;
        }

        _hubContent.SuspendLayout();
        try
        {
            _hubContent.Controls.Clear();
            Panel card = clean switch
            {
                "Compra" => BuildListaCompraCard(),
                "Auditoria" => BuildPriceAuditCard(),
                _ => BuildMaterialSearchCard()
            };
            _hubContent.Controls.Add(card);
        }
        finally
        {
            _hubContent.ResumeLayout(true);
        }
    }

    // ── Catalog tab ─────────────────────────────────────────────────────────

    private Panel BuildMaterialSearchCard()
    {
        var card = CleanCard("CATÁLOGO DE MATERIALES", "Buscar, categorizar, filtrar y editar precios con especificación técnica");

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = BudgetSurface,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(body);
        body.BringToFront();

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 10,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 8)
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 430));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        txtMaterialGridSearch = new SearchBox
        {
            Dock = DockStyle.Fill,
            Text = materialGridFilter,
            PlaceholderText = "Buscar código, descripción, marca, equivalencia o especificación..."
        };
        txtMaterialGridSearch.TextChanged += (_, _) =>
        {
            if (updatingMaterialFilterControls) return;
            if (!loadingMaterialGrid) SaveMaterialesFromGrid();
            ScheduleMaterialGridSearch(txtMaterialGridSearch.Text, resetPage: true);
        };

        var plantillas = ActionButton("Plantillas", AppTheme.Blue, Color.White, 108);
        var importar = ActionButton("Importar", AppTheme.Green, Color.White, 100);
        var add = ActionButton("Precio", AppTheme.Navy, Color.White, 88);
        var clpUf = ActionButton("CLP-UF", AppTheme.Orange, Color.White, 88);
        var save = ActionButton("Guardar", Color.White, AppTheme.Navy, 88);
        var del = ActionButton("Eliminar", AppTheme.Red, Color.White, 88);
        var clear = ActionButton("Vaciar", Color.White, AppTheme.Red, 75);
        var syncBtn = ActionButton("Sincronizar precios ↓", AppTheme.Blue, Color.White, 140);

        plantillas.Click += (_, _) => Navigate("Plantillas");
        importar.Click += (_, _) => ImportMaterialesFromExcel();
        add.Click += (_, _) => { PushUndoPoint("Agregar material a lista de precios"); AddMaterialPrice(); };
        clpUf.Click += (_, _) => { PushUndoPoint("Convertir CLP a UF"); ConvertMaterialesClpToUf(); };
        save.Click += (_, _) => SaveMaterialesFromGrid();
        del.Click += (_, _) => { PushUndoPoint("Eliminar material de lista de precios"); DeleteSelectedMaterialPrice(); };
        clear.Click += (_, _) => { PushUndoPoint("Vaciar lista de precios"); ClearMateriales(); };
        syncBtn.Click += async (_, _) => await SyncPriceFeedAsync(syncBtn);

        top.Controls.Add(txtMaterialGridSearch, 0, 0);
        top.Controls.Add(plantillas, 1, 0);
        top.Controls.Add(importar, 2, 0);
        top.Controls.Add(add, 3, 0);
        top.Controls.Add(clpUf, 4, 0);
        top.Controls.Add(save, 5, 0);
        top.Controls.Add(del, 6, 0);
        top.Controls.Add(clear, 7, 0);
        top.Controls.Add(syncBtn, 8, 0);
        body.Controls.Add(top, 0, 0);
        body.Controls.Add(BuildMaterialAdvancedFilterBar(), 0, 1);
        body.Controls.Add(BuildMaterialPagerBar(), 0, 2);

        gridMateriales = MakeGrid();
        gridMateriales.Dock = DockStyle.Fill;
        gridMateriales.ReadOnly = false;
        gridMateriales.AllowUserToAddRows = true;
        gridMateriales.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        gridMateriales.CellBeginEdit += (_, _) => PushUndoPoint("Editar lista de precios", captureUiState: false);
        gridMateriales.CellEndEdit += (_, _) => SaveMaterialesFromGrid();
        EnableDoubleBuffer(gridMateriales);
        InstallMaterialesVirtualMode();
        InstallMaterialesExcelPasteHook();
        body.Controls.Add(gridMateriales, 0, 3);

        LoadMaterialesGrid(materialGridFilter, resetPage: false);
        return card;
    }

    // ── Filter bar ──────────────────────────────────────────────────────────

    private Panel BuildMaterialAdvancedFilterBar()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 10,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0, 0, 0, 6),
            Padding = AppTheme.Pad(8, 8, 8, 8)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));

        cboMaterialCategoria = CreateMaterialFilterCombo();
        cboMaterialSubcategoria = CreateMaterialFilterCombo();
        cboMaterialSubcategoria2 = CreateMaterialFilterCombo();
        cboMaterialTipoInstalacion = CreateMaterialFilterCombo();
        txtMaterialSpecFilter = new SearchBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "Especificación técnica...",
            Font = AppTheme.Fonts.BodySmall()
        };

        cboMaterialCategoria.SelectedIndexChanged += (_, _) => MaterialFilterChanged(reloadOptions: true);
        cboMaterialSubcategoria.SelectedIndexChanged += (_, _) => MaterialFilterChanged(reloadOptions: true);
        cboMaterialSubcategoria2.SelectedIndexChanged += (_, _) => MaterialFilterChanged(reloadOptions: false);
        cboMaterialTipoInstalacion.SelectedIndexChanged += (_, _) => MaterialFilterChanged(reloadOptions: false);
        txtMaterialSpecFilter.TextChanged += (_, _) => MaterialFilterChanged(reloadOptions: false);

        var clear = ActionButton("Limpiar", Color.White, AppTheme.Navy, 82);
        clear.Click += (_, _) => ClearMaterialAdvancedFilters();

        panel.Controls.Add(FilterLabel("Categoría"), 0, 0);
        panel.Controls.Add(cboMaterialCategoria, 1, 0);
        panel.Controls.Add(FilterLabel("Subcategoría"), 2, 0);
        panel.Controls.Add(cboMaterialSubcategoria, 3, 0);
        panel.Controls.Add(FilterLabel("Familia"), 4, 0);
        panel.Controls.Add(cboMaterialSubcategoria2, 5, 0);
        panel.Controls.Add(FilterLabel("Instalación"), 6, 0);
        panel.Controls.Add(cboMaterialTipoInstalacion, 7, 0);
        panel.Controls.Add(txtMaterialSpecFilter, 8, 0);
        panel.Controls.Add(clear, 9, 0);

        ReloadMaterialAdvancedFilterOptions(force: true);
        return panel;
    }

    private Label FilterLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            Padding = AppTheme.Pad(0, 0, 6, 0)
        };
    }

    private ComboBox CreateMaterialFilterCombo()
    {
        return new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.Fonts.BodySmall()
        };
    }

    private void MaterialFilterChanged(bool reloadOptions)
    {
        if (updatingMaterialFilterControls || loadingMaterialGrid) return;
        SaveMaterialesFromGrid();
        if (reloadOptions) ReloadMaterialAdvancedFilterOptions(force: true);
        materialGridPageIndex = 0;
        if (reloadOptions)
            LoadMaterialesGrid(materialGridFilter, resetPage: false);
        else
            ScheduleMaterialGridSearch(materialGridFilter, resetPage: false);
    }

    private void ClearMaterialAdvancedFilters()
    {
        updatingMaterialFilterControls = true;
        try
        {
            if (cboMaterialCategoria != null) cboMaterialCategoria.SelectedIndex = 0;
            if (cboMaterialSubcategoria != null) cboMaterialSubcategoria.SelectedIndex = 0;
            if (cboMaterialSubcategoria2 != null) cboMaterialSubcategoria2.SelectedIndex = 0;
            if (cboMaterialTipoInstalacion != null) cboMaterialTipoInstalacion.SelectedIndex = 0;
            if (txtMaterialSpecFilter != null) txtMaterialSpecFilter.Text = "";
            if (txtMaterialGridSearch != null) txtMaterialGridSearch.Text = "";
            materialGridFilter = string.Empty;
        }
        finally
        {
            updatingMaterialFilterControls = false;
        }
        materialGridPageIndex = 0;
        LoadMaterialesGrid(string.Empty, resetPage: true);
    }

    private void ReloadMaterialAdvancedFilterOptions(bool force = false)
    {
        if (cboMaterialCategoria == null || cboMaterialSubcategoria == null || cboMaterialSubcategoria2 == null || cboMaterialTipoInstalacion == null)
            return;
        if (!force && !materialFilterOptionsDirty) return;

        string categoria = SelectedMaterialFilterValue(cboMaterialCategoria);
        string subcategoria = SelectedMaterialFilterValue(cboMaterialSubcategoria);
        string familia = SelectedMaterialFilterValue(cboMaterialSubcategoria2);
        string tipo = SelectedMaterialFilterValue(cboMaterialTipoInstalacion);

        var categorias = NewFilterSet();
        var subcategoriasTodas = NewFilterSet();
        var subcategoriasPorCategoria = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var familiasTodas = NewFilterSet();
        var familiasPorCategoria = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var familiasPorSubcategoria = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var familiasPorCategoriaSubcategoria = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var tiposInstalacion = NewFilterSet();

        foreach (var material in Materiales)
        {
            string cat = CleanFilterValue(material.Categoria);
            string sub = CleanFilterValue(material.Subcategoria);
            string fam = CleanFilterValue(material.Subcategoria2);
            string inst = CleanFilterValue(material.TipoInstalacion);
            AddFilterValue(categorias, cat);
            AddFilterValue(subcategoriasTodas, sub);
            AddFilterValue(familiasTodas, fam);
            AddFilterValue(tiposInstalacion, inst);
            if (!string.IsNullOrWhiteSpace(cat))
            {
                AddFilterValue(GetFilterSet(subcategoriasPorCategoria, cat), sub);
                AddFilterValue(GetFilterSet(familiasPorCategoria, cat), fam);
            }
            if (!string.IsNullOrWhiteSpace(sub))
                AddFilterValue(GetFilterSet(familiasPorSubcategoria, sub), fam);
            if (!string.IsNullOrWhiteSpace(cat) && !string.IsNullOrWhiteSpace(sub))
                AddFilterValue(GetFilterSet(familiasPorCategoriaSubcategoria, FilterPairKey(cat, sub)), fam);
        }

        updatingMaterialFilterControls = true;
        try
        {
            FillMaterialFilterCombo(cboMaterialCategoria, categorias, categoria);
            categoria = SelectedMaterialFilterValue(cboMaterialCategoria);
            HashSet<string> subcategorias = string.IsNullOrWhiteSpace(categoria)
                ? subcategoriasTodas
                : GetExistingFilterSet(subcategoriasPorCategoria, categoria);
            FillMaterialFilterCombo(cboMaterialSubcategoria, subcategorias, subcategoria);
            subcategoria = SelectedMaterialFilterValue(cboMaterialSubcategoria);
            HashSet<string> familias = ResolveMaterialFamilyFilterSet(categoria, subcategoria, familiasTodas, familiasPorCategoria, familiasPorSubcategoria, familiasPorCategoriaSubcategoria);
            FillMaterialFilterCombo(cboMaterialSubcategoria2, familias, familia);
            FillMaterialFilterCombo(cboMaterialTipoInstalacion, tiposInstalacion, tipo);
            materialFilterOptionsDirty = false;
        }
        finally
        {
            updatingMaterialFilterControls = false;
        }
    }

    private static HashSet<string> NewFilterSet() => new(StringComparer.OrdinalIgnoreCase);
    private static string CleanFilterValue(string? value) => (value ?? "").Trim();

    private static void AddFilterValue(HashSet<string> target, string value)
    {
        if (!string.IsNullOrWhiteSpace(value)) target.Add(value);
    }

    private static HashSet<string> GetFilterSet(Dictionary<string, HashSet<string>> source, string key)
    {
        if (!source.TryGetValue(key, out var set))
        {
            set = NewFilterSet();
            source[key] = set;
        }
        return set;
    }

    private static HashSet<string> GetExistingFilterSet(Dictionary<string, HashSet<string>> source, string key)
    {
        return source.TryGetValue(key, out var set) ? set : NewFilterSet();
    }

    private static string FilterPairKey(string categoria, string subcategoria) => $"{categoria}\u001F{subcategoria}";

    private static HashSet<string> ResolveMaterialFamilyFilterSet(
        string categoria, string subcategoria,
        HashSet<string> familiasTodas,
        Dictionary<string, HashSet<string>> familiasPorCategoria,
        Dictionary<string, HashSet<string>> familiasPorSubcategoria,
        Dictionary<string, HashSet<string>> familiasPorCategoriaSubcategoria)
    {
        if (!string.IsNullOrWhiteSpace(categoria) && !string.IsNullOrWhiteSpace(subcategoria))
            return GetExistingFilterSet(familiasPorCategoriaSubcategoria, FilterPairKey(categoria, subcategoria));
        if (!string.IsNullOrWhiteSpace(categoria))
            return GetExistingFilterSet(familiasPorCategoria, categoria);
        if (!string.IsNullOrWhiteSpace(subcategoria))
            return GetExistingFilterSet(familiasPorSubcategoria, subcategoria);
        return familiasTodas;
    }

    private void FillMaterialFilterCombo(ComboBox combo, IEnumerable<string> values, string selected)
    {
        combo.BeginUpdate();
        try
        {
            combo.Items.Clear();
            combo.Items.Add("Todas");
            foreach (var value in values.Select(x => (x ?? "").Trim())
                         .Where(x => !string.IsNullOrWhiteSpace(x))
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                combo.Items.Add(value);
            int index = 0;
            if (!string.IsNullOrWhiteSpace(selected))
            {
                for (int i = 1; i < combo.Items.Count; i++)
                {
                    if (string.Equals(Convert.ToString(combo.Items[i]), selected, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }
            }
            combo.SelectedIndex = index;
        }
        finally
        {
            combo.EndUpdate();
        }
    }

    private string SelectedMaterialFilterValue(ComboBox? combo)
    {
        string value = Convert.ToString(combo?.SelectedItem) ?? "";
        return string.Equals(value, "Todas", StringComparison.OrdinalIgnoreCase) ? "" : value.Trim();
    }

    private MaterialCatalogFilter GetCurrentMaterialCatalogFilter()
    {
        return new MaterialCatalogFilter
        {
            Categoria = SelectedMaterialFilterValue(cboMaterialCategoria),
            Subcategoria = SelectedMaterialFilterValue(cboMaterialSubcategoria),
            Subcategoria2 = SelectedMaterialFilterValue(cboMaterialSubcategoria2),
            TipoInstalacion = SelectedMaterialFilterValue(cboMaterialTipoInstalacion),
            EspecificacionTecnica = txtMaterialSpecFilter?.Text?.Trim() ?? ""
        };
    }

    private string MaterialAdvancedFilterInfo()
    {
        var filter = GetCurrentMaterialCatalogFilter();
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(filter.Categoria)) parts.Add($"cat: {filter.Categoria}");
        if (!string.IsNullOrWhiteSpace(filter.Subcategoria)) parts.Add($"sub: {filter.Subcategoria}");
        if (!string.IsNullOrWhiteSpace(filter.Subcategoria2)) parts.Add($"familia: {filter.Subcategoria2}");
        if (!string.IsNullOrWhiteSpace(filter.TipoInstalacion)) parts.Add($"instalación: {filter.TipoInstalacion}");
        if (!string.IsNullOrWhiteSpace(filter.EspecificacionTecnica)) parts.Add($"esp: {filter.EspecificacionTecnica}");
        return parts.Count == 0 ? "sin filtros técnicos" : string.Join(" · ", parts);
    }

    // ── Pager bar ───────────────────────────────────────────────────────────

    private Panel BuildMaterialPagerBar()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0, 0, 0, 6),
            Padding = AppTheme.Pad(8, 8, 8, 8)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 520));

        lblMaterialGridPageInfo = new Label
        {
            Dock = DockStyle.Fill,
            Text = "",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        panel.Controls.Add(lblMaterialGridPageInfo, 0, 0);

        var right = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppTheme.PanelSoft
        };

        btnMaterialLastPage = ActionButton("Última", Color.White, AppTheme.Navy, 78);
        btnMaterialNextPage = ActionButton("Siguiente", Color.White, AppTheme.Navy, 92);
        btnMaterialPrevPage = ActionButton("Anterior", Color.White, AppTheme.Navy, 92);
        btnMaterialFirstPage = ActionButton("Primera", Color.White, AppTheme.Navy, 78);

        btnMaterialFirstPage.Click += (_, _) => ChangeMaterialPage(0);
        btnMaterialPrevPage.Click += (_, _) => ChangeMaterialPage(materialGridPageIndex - 1);
        btnMaterialNextPage.Click += (_, _) => ChangeMaterialPage(materialGridPageIndex + 1);
        btnMaterialLastPage.Click += (_, _) => ChangeMaterialPage(MaterialGridPageCount() - 1);

        cboMaterialPageSize = new ComboBox
        {
            Width = 86,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = AppTheme.Fonts.BodySmall()
        };
        cboMaterialPageSize.Items.AddRange(new object[] { "100", "250", "500", "1000" });
        cboMaterialPageSize.SelectedItem = materialGridPageSize.ToString(CultureInfo.InvariantCulture);
        cboMaterialPageSize.SelectedIndexChanged += (_, _) =>
        {
            if (loadingMaterialGrid) return;
            if (int.TryParse(Convert.ToString(cboMaterialPageSize.SelectedItem), out int size) && size > 0)
            {
                SaveMaterialesFromGrid();
                materialGridPageSize = size;
                materialGridPageIndex = 0;
                LoadMaterialesGrid(materialGridFilter, resetPage: false);
            }
        };

        var pageSizeLabel = new Label
        {
            Text = "Filas:",
            AutoSize = false,
            Width = 42,
            Height = 28,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall()
        };

        right.Controls.Add(btnMaterialLastPage);
        right.Controls.Add(btnMaterialNextPage);
        right.Controls.Add(btnMaterialPrevPage);
        right.Controls.Add(btnMaterialFirstPage);
        right.Controls.Add(cboMaterialPageSize);
        right.Controls.Add(pageSizeLabel);
        panel.Controls.Add(right, 1, 0);
        return panel;
    }

    private int MaterialGridPageCount()
    {
        if (materialGridPageSize <= 0) materialGridPageSize = 250;
        return Math.Max(1, (int)Math.Ceiling(materialGridTotalVisible / (double)materialGridPageSize));
    }

    private void ChangeMaterialPage(int newPageIndex)
    {
        FlushPendingMaterialGridSearch();
        SaveMaterialesFromGrid();
        materialGridPageIndex = Math.Max(0, Math.Min(newPageIndex, MaterialGridPageCount() - 1));
        LoadMaterialesGrid(materialGridFilter, resetPage: false);
    }

    private void UpdateMaterialPagerInfo(int firstVisibleRow, int lastVisibleRow)
    {
        int pageCount = MaterialGridPageCount();
        bool hasPrevious = materialGridPageIndex > 0;
        bool hasNext = materialGridPageIndex < pageCount - 1;

        if (lblMaterialGridPageInfo != null)
        {
            string filterInfo = string.IsNullOrWhiteSpace(materialGridFilter)
                ? MaterialAdvancedFilterInfo()
                : $"búsqueda: {materialGridFilter} · {MaterialAdvancedFilterInfo()}";
            string rangeInfo = materialGridTotalVisible == 0
                ? "Sin materiales para mostrar"
                : $"Mostrando {firstVisibleRow:N0}-{lastVisibleRow:N0} de {materialGridTotalVisible:N0}";
            lblMaterialGridPageInfo.Text = $"{rangeInfo} · Página {materialGridPageIndex + 1:N0}/{pageCount:N0} · {filterInfo}";
        }
        if (btnMaterialFirstPage != null) btnMaterialFirstPage.Enabled = hasPrevious;
        if (btnMaterialPrevPage != null) btnMaterialPrevPage.Enabled = hasPrevious;
        if (btnMaterialNextPage != null) btnMaterialNextPage.Enabled = hasNext;
        if (btnMaterialLastPage != null) btnMaterialLastPage.Enabled = hasNext;
    }

    // ── Grid column config ──────────────────────────────────────────────────

    private void ConfigureMaterialesGridColumns()
    {
        if (gridMateriales == null) return;
        string currencyLabel = ProjectCurrencyLabel();

        if (gridMateriales.Columns.Count > 0 && gridMateriales.Columns.Contains("Mat") && gridMateriales.Columns.Contains("Mo"))
        {
            UpdateMaterialesGridCurrencyHeaders(currencyLabel);
            return;
        }

        BeginSmoothUpdate(gridMateriales);
        try
        {
            gridMateriales.Columns.Clear();
            gridMateriales.Columns.Add("Codigo", "CÓDIGO");
            gridMateriales.Columns.Add("Descripcion", "DESCRIPCIÓN");
            gridMateriales.Columns.Add("Unidad", "UN");
            gridMateriales.Columns.Add("Categoria", "CATEGORÍA");
            gridMateriales.Columns.Add("Subcategoria", "SUBCATEGORÍA");
            gridMateriales.Columns.Add("Subcategoria2", "FAMILIA / MATERIAL");
            gridMateriales.Columns.Add("TipoInstalacion", "INSTALACIÓN");
            gridMateriales.Columns.Add("EspecificacionTecnica", "ESPECIFICACIÓN TÉCNICA");
            gridMateriales.Columns.Add("Marca", "MARCA");
            gridMateriales.Columns.Add("Equivalencia", "EQUIV.");
            gridMateriales.Columns.Add("Proveedor", "PROVEEDOR");
            gridMateriales.Columns.Add("FechaPrecio", "FECHA PRECIO");
            gridMateriales.Columns.Add("Antiguedad", "DÍAS");
            gridMateriales.Columns.Add("Mat", $"MAT {currencyLabel}");
            gridMateriales.Columns.Add("Mo", $"M/O {currencyLabel}");

            gridMateriales.Columns["Codigo"].Width = 115;
            gridMateriales.Columns["Descripcion"].Width = 330;
            gridMateriales.Columns["Unidad"].Width = 55;
            gridMateriales.Columns["Categoria"].Width = 130;
            gridMateriales.Columns["Subcategoria"].Width = 140;
            gridMateriales.Columns["Subcategoria2"].Width = 145;
            gridMateriales.Columns["TipoInstalacion"].Width = 120;
            gridMateriales.Columns["EspecificacionTecnica"].Width = 250;
            gridMateriales.Columns["Marca"].Width = 105;
            gridMateriales.Columns["Equivalencia"].Width = 115;
            gridMateriales.Columns["Proveedor"].Width = 125;
            gridMateriales.Columns["FechaPrecio"].Width = 105;
            gridMateriales.Columns["Antiguedad"].Width = 65;
            gridMateriales.Columns["Antiguedad"].ReadOnly = true;
            gridMateriales.Columns["Mat"].Width = 90;
            gridMateriales.Columns["Mo"].Width = 90;

            materialGridColumnsCurrencyLabel = currencyLabel;
            AppTheme.ApplyGridHeaderTypography(gridMateriales);

            gridMateriales.Columns["Descripcion"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            gridMateriales.Columns["Descripcion"].FillWeight = 100;
            gridMateriales.Columns["Descripcion"].MinimumWidth = 240;
        }
        finally
        {
            EndSmoothUpdate(gridMateriales);
        }
    }

    private void UpdateMaterialesGridCurrencyHeaders(string currencyLabel)
    {
        if (string.Equals(materialGridColumnsCurrencyLabel, currencyLabel, StringComparison.Ordinal)) return;
        if (gridMateriales == null || gridMateriales.Columns.Count == 0) return;
        if (gridMateriales.Columns.Contains("Mat"))
            gridMateriales.Columns["Mat"].HeaderText = AppTheme.ToDisplaySentenceCase($"MAT {currencyLabel}");
        if (gridMateriales.Columns.Contains("Mo"))
            gridMateriales.Columns["Mo"].HeaderText = AppTheme.ToDisplaySentenceCase($"M/O {currencyLabel}");
        materialGridColumnsCurrencyLabel = currencyLabel;
    }

    // ── Load grid ───────────────────────────────────────────────────────────

    private void LoadMaterialesGrid(string filter)
    {
        LoadMaterialesGrid(filter, resetPage: true);
    }

    private async void LoadMaterialesGrid(string filter, bool resetPage)
    {
        if (gridMateriales == null) return;

        int requestId = ++materialGridSearchRequestId;
        loadingMaterialGrid = true;

        try
        {
            materialGridFilter = (filter ?? "").Trim();
            if (txtMaterialGridSearch != null && !string.Equals(txtMaterialGridSearch.Text, materialGridFilter, StringComparison.Ordinal))
                txtMaterialGridSearch.Text = materialGridFilter;
            if (resetPage) materialGridPageIndex = 0;

            ConfigureMaterialesGridColumns();

            var advancedFilter = GetCurrentMaterialCatalogFilter();
            EnsureMaterialSearchIndex();

            var materialSnapshot = Materiales.ToList();
            var searchIndexSnapshot = materialSearchIndex.ToList();
            string searchText = materialGridFilter;
            List<MaterialRow> visible = await RunBackgroundAsync("Búsqueda de materiales", () =>
                string.IsNullOrWhiteSpace(searchText) && advancedFilter.IsEmpty
                    ? materialSnapshot
                    : services.MaterialSearch.FindMatches(searchText, materialSnapshot, searchIndexSnapshot, advancedFilter, Math.Max(materialSnapshot.Count, 1)));

            if (requestId != materialGridSearchRequestId || gridMateriales == null || gridMateriales.IsDisposed)
                return;

            materialGridTotalVisible = visible.Count;
            int pageCount = MaterialGridPageCount();
            materialGridPageIndex = Math.Max(0, Math.Min(materialGridPageIndex, pageCount - 1));

            int skip = materialGridPageIndex * materialGridPageSize;
            var pageRows = visible.Skip(skip).Take(materialGridPageSize).ToList();

            LoadMaterialesVirtualRows(pageRows);

            int first = materialGridTotalVisible == 0 ? 0 : skip + 1;
            int last = materialGridTotalVisible == 0 ? 0 : Math.Min(skip + pageRows.Count, materialGridTotalVisible);
            UpdateMaterialPagerInfo(first, last);

            bool emptyCatalog = Materiales.Count == 0;
            UpdateGridEmptyState(
                gridMateriales,
                "Materiales",
                emptyCatalog ? "Catálogo de materiales vacío" : "Sin materiales para mostrar",
                emptyCatalog
                    ? "Importa una lista de precios Excel para empezar a presupuestar con códigos, unidades y precios reales."
                    : "No hay coincidencias con la búsqueda o los filtros técnicos actuales.",
                emptyCatalog ? "Importar precios" : "Limpiar filtros",
                emptyCatalog ? (Action)ImportMaterialesFromExcel : (Action)(() =>
                {
                    materialGridFilter = "";
                    if (txtMaterialGridSearch != null) txtMaterialGridSearch.Text = "";
                    ClearMaterialAdvancedFilters();
                }));

            _deps.Host.SetStatus($"Catálogo: {materialGridTotalVisible:N0} materiales visibles de {Materiales.Count:N0} totales · página {materialGridPageIndex + 1:N0}/{MaterialGridPageCount():N0} · {MaterialAdvancedFilterInfo()}.");
        }
        catch (Exception ex)
        {
            _deps.Host.SetStatus("No se pudo actualizar la tabla de materiales.");
            ReportHandledException(ex, "Actualizar tabla de materiales", showUser: true);
        }
        finally
        {
            if (requestId == materialGridSearchRequestId)
                loadingMaterialGrid = false;
        }
    }

    // ── Search debounce ─────────────────────────────────────────────────────

    private void ScheduleMaterialGridSearch(string filter, bool resetPage)
    {
        pendingMaterialGridFilter = (filter ?? "").Trim();
        pendingMaterialGridResetPage = resetPage;
        materialGridSearchDebounceTimer ??= new System.Windows.Forms.Timer { Interval = 180 };
        materialGridSearchDebounceTimer.Tick -= MaterialGridSearchDebounceTimer_Tick;
        materialGridSearchDebounceTimer.Tick += MaterialGridSearchDebounceTimer_Tick;
        materialGridSearchDebounceTimer.Stop();
        materialGridSearchDebounceTimer.Start();
    }

    private void MaterialGridSearchDebounceTimer_Tick(object? sender, EventArgs e)
    {
        materialGridSearchDebounceTimer?.Stop();
        LoadMaterialesGrid(pendingMaterialGridFilter, pendingMaterialGridResetPage);
    }

    private void FlushPendingMaterialGridSearch()
    {
        if (materialGridSearchDebounceTimer == null || !materialGridSearchDebounceTimer.Enabled) return;
        materialGridSearchDebounceTimer.Stop();
        LoadMaterialesGrid(pendingMaterialGridFilter, pendingMaterialGridResetPage);
    }

    // ── Excel paste hook ───────────────────────────────────────────────────

    private void InstallMaterialesExcelPasteHook()
    {
        if (gridMateriales == null || gridMateriales.IsDisposed) return;
        gridMateriales.KeyDown += MaterialesGrid_ExcelPasteKeyDown;
    }

    private void MaterialesGrid_ExcelPasteKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.V)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            SaveMaterialesFromGrid();
            PasteExcelDataToMaterialesGrid();
        }
    }

    private void PasteExcelDataToMaterialesGrid()
    {
        if (!Clipboard.ContainsText()) return;
        string text = Clipboard.GetText();
        if (string.IsNullOrWhiteSpace(text)) return;

        string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return;

        bool materialChanged = false;
        foreach (string line in lines)
        {
            string[] cells = line.Split('\t');
            if (cells.Length < 2) continue;
            string code = cells[0].Trim();
            string desc = cells[1].Trim();
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(desc)) continue;

            var existing = Materiales.FirstOrDefault(m => m.Codigo.Equals(code, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (cells.Length >= 2) existing.Descripcion = desc;
                if (cells.Length >= 3) existing.Unidad = string.IsNullOrWhiteSpace(cells[2].Trim()) ? "UN" : cells[2].Trim();
                if (cells.Length >= 4) existing.Categoria = string.IsNullOrWhiteSpace(cells[3].Trim()) ? "General" : cells[3].Trim();
                if (cells.Length >= 5) existing.Subcategoria = cells[4].Trim();
                if (cells.Length >= 6) existing.Subcategoria2 = cells[5].Trim();
                if (cells.Length >= 7) existing.TipoInstalacion = cells[6].Trim();
                if (cells.Length >= 8) existing.EspecificacionTecnica = cells[7].Trim();
                if (cells.Length >= 9) existing.Marca = cells[8].Trim();
                if (cells.Length >= 10) existing.EquivalenciaKey = cells[9].Trim();
                if (cells.Length >= 11) existing.Proveedor = cells[10].Trim();
                if (cells.Length >= 12 && DateTime.TryParse(cells[11].Trim(), out var fp)) existing.FechaPrecio = fp;
                if (cells.Length >= 13) existing.MatUf = ConvertProjectCurrencyToUf(ParseDecimal(cells[12].Trim()));
                if (cells.Length >= 14) existing.MoUf = ConvertProjectCurrencyToUf(ParseDecimal(cells[13].Trim()));
                existing.UltimaActualizacionPrecio = DateTime.Now;
            }
            else
            {
                Materiales.Add(new MaterialRow
                {
                    Codigo = string.IsNullOrWhiteSpace(code) ? NextNewMaterialCode() : code,
                    Descripcion = desc,
                    Unidad = cells.Length >= 3 && !string.IsNullOrWhiteSpace(cells[2].Trim()) ? cells[2].Trim() : "UN",
                    Categoria = cells.Length >= 4 && !string.IsNullOrWhiteSpace(cells[3].Trim()) ? cells[3].Trim() : "General",
                    Subcategoria = cells.Length >= 5 ? cells[4].Trim() : "",
                    Subcategoria2 = cells.Length >= 6 ? cells[5].Trim() : "",
                    TipoInstalacion = cells.Length >= 7 ? cells[6].Trim() : "",
                    EspecificacionTecnica = cells.Length >= 8 ? cells[7].Trim() : "",
                    Marca = cells.Length >= 9 ? cells[8].Trim() : "",
                    EquivalenciaKey = cells.Length >= 10 ? cells[9].Trim() : "",
                    Proveedor = cells.Length >= 11 ? cells[10].Trim() : "",
                    FechaPrecio = cells.Length >= 12 && DateTime.TryParse(cells[11].Trim(), out var fecha) ? fecha : DateTime.Today,
                    MatUf = cells.Length >= 13 ? ConvertProjectCurrencyToUf(ParseDecimal(cells[12].Trim())) : 0m,
                    MoUf = cells.Length >= 14 ? ConvertProjectCurrencyToUf(ParseDecimal(cells[13].Trim())) : 0m
                });
            }
            materialChanged = true;
        }

        if (!materialChanged) return;
        InvalidateMaterialSearchIndex();
        ReloadMaterialAdvancedFilterOptions(force: true);
        LoadMaterialesGrid(materialGridFilter, resetPage: false);
        showToast("Materiales pegados", $"{lines.Length} línea(s) procesada(s).", ToastKind.Success);
    }

    private void showToast(string title, string message, ToastKind kind, int duration = 3200)
    {
        _deps.Host.ShowToast(title, message, kind, duration);
    }

    // ── Excel import ────────────────────────────────────────────────────────

    private void ImportMaterialesFromExcel()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Importar lista de precios desde Excel",
            Filter = "Excel (*.xlsx;*.xls)|*.xlsx;*.xls|Todos los archivos (*.*)|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        string path = dialog.FileName;
        ImportMaterialesExcelFile(path);
    }

    private void ImportMaterialesExcelFile(string path)
    {
        try
        {
            using var wb = new ClosedXML.Excel.XLWorkbook(path);
            var ws = wb.Worksheet(1);
            if (ws == null) { _deps.Host.SetStatus("El archivo Excel no tiene hojas."); return; }

            int imported = 0;
            int updated = 0;
            int firstRow = ws.FirstRowUsed().RowNumber();
            int lastRow = ws.LastRowUsed().RowNumber();

            int colCodigo = FindExcelColumn(ws, firstRow, "CÓDIGO", "CODIGO", "CODE");
            int colDesc = FindExcelColumn(ws, firstRow, "DESCRIPCIÓN", "DESCRIPCION", "DESC", "NOMBRE", "NAME");
            int colUnidad = FindExcelColumn(ws, firstRow, "UNIDAD", "UN", "UD", "U.");
            int colMat = FindExcelColumn(ws, firstRow, "MAT", "MATERIAL", "PRECIO", "COSTO");
            int colMo = FindExcelColumn(ws, firstRow, "M/O", "MO", "MANO", "MONTO");

            if (colCodigo < 0 || colDesc < 0)
            {
                _deps.Host.SetStatus("Formato no reconocido: no se encontraron columnas CÓDIGO y DESCRIPCIÓN.");
                MessageBox.Show("No se encontraron las columnas esperadas (CÓDIGO y DESCRIPCIÓN) en la primera fila.",
                    "Importar materiales", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            for (int r = firstRow + 1; r <= lastRow; r++)
            {
                string code = Convert.ToString(ws.Cell(r, colCodigo).Value)?.Trim() ?? "";
                string desc = Convert.ToString(ws.Cell(r, colDesc).Value)?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(desc)) continue;
                if (string.IsNullOrWhiteSpace(code)) continue;

                string unidad = colUnidad > 0 ? (Convert.ToString(ws.Cell(r, colUnidad).Value) ?? "UN").Trim() : "UN";
                if (string.IsNullOrWhiteSpace(unidad)) unidad = "UN";
                decimal matUf = colMat > 0 ? ParseDecimal(Convert.ToString(ws.Cell(r, colMat).Value) ?? "0") : 0m;
                decimal moUf = colMo > 0 ? ParseDecimal(Convert.ToString(ws.Cell(r, colMo).Value) ?? "0") : 0m;

                var existing = Materiales.FirstOrDefault(m => m.Codigo.Equals(code, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    existing.Descripcion = desc;
                    existing.Unidad = unidad;
                    existing.MatUf = ConvertProjectCurrencyToUf(matUf);
                    existing.MoUf = ConvertProjectCurrencyToUf(moUf);
                    existing.UltimaActualizacionPrecio = DateTime.Now;
                    updated++;
                }
                else
                {
                    Materiales.Add(new MaterialRow
                    {
                        Codigo = code,
                        Descripcion = desc,
                        Unidad = unidad,
                        Categoria = "General",
                        Subcategoria = "Sin clasificar",
                        MatUf = ConvertProjectCurrencyToUf(matUf),
                        MoUf = ConvertProjectCurrencyToUf(moUf),
                        FechaPrecio = DateTime.Today
                    });
                    imported++;
                }
            }

            if (imported > 0 || updated > 0)
            {
                InvalidateMaterialSearchIndex();
                ReloadMaterialAdvancedFilterOptions(force: true);
                LoadMaterialesGrid("", resetPage: true);
                _deps.Host.SetStatus($"Importación completada: {imported} nuevo(s), {updated} actualizado(s).");
                ShowToast("Importación completada", $"{imported} material(es) nuevo(s), {updated} actualizado(s).", ToastKind.Success);
                MarkProjectDirty("materiales");
            }
            else
            {
                _deps.Host.SetStatus("No se encontraron materiales nuevos en el archivo.");
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importar materiales desde Excel", showUser: true);
            _deps.Host.SetStatus("Error al importar materiales.");
        }
    }

    private static int FindExcelColumn(ClosedXML.Excel.IXLWorksheet ws, int headerRow, params string[] names)
    {
        int lastCol = ws.LastColumnUsed().ColumnNumber();
        for (int c = 1; c <= lastCol; c++)
        {
            string val = Convert.ToString(ws.Cell(headerRow, c).Value)?.Trim().ToUpperInvariant() ?? "";
            foreach (var name in names)
            {
                if (val == name.ToUpperInvariant() || val.StartsWith(name.ToUpperInvariant()))
                    return c;
            }
        }
        return -1;
    }

    // ── CLP-UF conversion ──────────────────────────────────────────────────

    private void ConvertMaterialesClpToUf()
    {
        decimal valorUf = projectSession.ProjectInfo.ValorUfClp;
        string moneda = projectSession.ProjectInfo.MonedaPresupuesto;

        if (moneda.Equals("UF", StringComparison.OrdinalIgnoreCase) || valorUf <= 0)
        {
            _deps.Host.SetStatus("El proyecto ya está en UF. No es necesario convertir.");
            return;
        }

        int converted = 0;
        foreach (var mat in Materiales)
        {
            if (mat.MatUf != 0 || mat.MoUf != 0)
            {
                mat.MatUf = mat.MatUf / valorUf;
                mat.MoUf = mat.MoUf / valorUf;
                mat.UltimaActualizacionPrecio = DateTime.Now;
                converted++;
            }
        }

        if (converted > 0)
        {
            InvalidateMaterialSearchIndex();
            LoadMaterialesGrid(materialGridFilter, resetPage: false);
            MarkProjectDirty("materiales");
            _deps.Host.SetStatus($"Conversión CLP → UF completada: {converted} material(es) convertido(s).");
            ShowToast("Conversión completada", $"{converted} material(es) convertido(s) de CLP a UF.", ToastKind.Success);
        }
        else
        {
            _deps.Host.SetStatus("No se encontraron materiales con precio para convertir.");
        }
    }

    // ── Background helpers ──────────────────────────────────────────────────

    private async Task RunBackgroundAsync(string context, Action action)
    {
        await Task.Run(() => action());
    }

    private async Task<T> RunBackgroundAsync<T>(string context, Func<T> action)
    {
        return await Task.Run(action);
    }

    // ── Grid/UI helpers ─────────────────────────────────────────────────────

    private static Panel CleanCard(string title, string subtitle = "")
    {
        var p = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };
        p.Paint += (_, e) =>
        {
            AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, p.Width - 1, p.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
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
                Size = new Size(600, 18), Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted, BackColor = AppTheme.Panel, AutoEllipsis = true
            };
            p.Controls.Add(sub);
        }
        return p;
    }

    private static Button ActionButton(string text, Color bg, Color fg, int width)
    {
        return new Button
        {
            Text = text,
            BackColor = bg,
            ForeColor = fg,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            Width = width,
            Height = 32,
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = AppTheme.Pad(0)
        };
    }

    private DataGridView MakeGrid()
    {
        return new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            BorderStyle = BorderStyle.None,
            BackgroundColor = AppTheme.Panel,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = AppTheme.Border,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            ReadOnly = true,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            ColumnHeadersHeight = 36,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = AppTheme.PanelSoft,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
                SelectionBackColor = AppTheme.PanelSoft,
                SelectionForeColor = AppTheme.TextDark,
                Padding = AppTheme.Pad(0, 0, 0, 2)
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.White,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.BodySmall(),
                SelectionBackColor = AppTheme.LightBlue,
                SelectionForeColor = AppTheme.TextDark,
                Padding = AppTheme.Pad(0)
            },
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            AllowDrop = false,
            EnableHeadersVisualStyles = false
        };
    }

    private static void EnableDoubleBuffer(Control control)
    {
        if (control == null) return;
        typeof(Control).InvokeMember(
            "DoubleBuffered",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
            null, control, new object[] { true });
    }

    private static void BeginSmoothUpdate(Control control)
    {
        if (control == null) return;
        control.SuspendLayout();
        if (control is DataGridView grid)
        {
            try { grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None; } catch { }
        }
    }

    private static void EndSmoothUpdate(Control control)
    {
        if (control == null) return;
        if (control is DataGridView grid)
        {
            try { if (grid.Columns.Count > 0) grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None; } catch { }
        }
        control.ResumeLayout(true);
        if (control is DataGridView dgv)
        {
            try { dgv.Refresh(); } catch { }
        }
    }

    private static Color BudgetSurface => Color.FromArgb(248, 250, 252);

    private void UpdateGridEmptyState(DataGridView grid, string key, string title, string subtitle, string actionLabel, Action? action)
    {
        if (grid == null) return;
        bool showEmpty = grid.Rows.Count == 0 || (grid.VirtualMode && materialGridVirtualRows.Count == 0);
        if (!showEmpty)
        {
            grid.Controls.Clear();
            return;
        }
        string currentText = grid.Controls.Count > 0 && grid.Controls[0] is Label existingLabel
            ? existingLabel.Text
            : "";
        string newText = title;
        if (currentText == newText) return;
        grid.Controls.Clear();
        var overlay = new Label
        {
            Text = title + "\n\n" + subtitle,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(),
            BackColor = Color.White,
            Padding = AppTheme.Pad(20),
            Cursor = Cursors.Default
        };
        if (!string.IsNullOrWhiteSpace(actionLabel) && action != null)
        {
            overlay.Click += (_, _) => action();
            overlay.Cursor = Cursors.Hand;
            overlay.Text += $"\n\n← {actionLabel} →";
            overlay.ForeColor = AppTheme.Blue;
        }
        grid.Controls.Add(overlay);
        overlay.BringToFront();
    }
}

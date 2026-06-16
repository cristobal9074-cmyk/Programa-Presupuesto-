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

public sealed partial class MainForm
{
    private void ShowBuscador()
    {
        workspace.Controls.Add(BuildMaterialesHub());
    }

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

        // Hist.: buscador compacto + botón Plantillas al lado; los demás botones quedan
        // juntos a continuación y el espacio sobrante va al final (columna de relleno).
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
            if (updatingMaterialFilterControls)
            {
                return;
            }

            if (!loadingMaterialGrid)
                SaveMaterialesFromGrid();

            // Hist.: debounce real. Antes cada tecla lanzaba búsqueda + logs + repintado.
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

        if (!force && !materialFilterOptionsDirty)
            return;

        string categoria = SelectedMaterialFilterValue(cboMaterialCategoria);
        string subcategoria = SelectedMaterialFilterValue(cboMaterialSubcategoria);
        string familia = SelectedMaterialFilterValue(cboMaterialSubcategoria2);
        string tipo = SelectedMaterialFilterValue(cboMaterialTipoInstalacion);

        // PERF Hist.: Build filter option sets in a single pass.
        // Before, this method enumerated Materiales several times and was called from LoadMaterialesGrid(),
        // so every keypress in the search box rebuilt four ComboBoxes. Now it only runs when taxonomy
        // options actually need to change: first render, category/subcategory cascade, import, delete or
        // a real edit of category/subcategory/installation fields.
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

            HashSet<string> familias = ResolveMaterialFamilyFilterSet(
                categoria,
                subcategoria,
                familiasTodas,
                familiasPorCategoria,
                familiasPorSubcategoria,
                familiasPorCategoriaSubcategoria);
            FillMaterialFilterCombo(cboMaterialSubcategoria2, familias, familia);
            FillMaterialFilterCombo(cboMaterialTipoInstalacion, tiposInstalacion, tipo);

            materialFilterOptionsDirty = false;
        }
        finally
        {
            updatingMaterialFilterControls = false;
        }
    }


    private static HashSet<string> NewFilterSet()
    {
        return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }


    private static string CleanFilterValue(string? value)
    {
        return (value ?? "").Trim();
    }


    private static void AddFilterValue(HashSet<string> target, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            target.Add(value);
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


    private static string FilterPairKey(string categoria, string subcategoria)
    {
        return $"{categoria}\u001F{subcategoria}";
    }


    private static HashSet<string> ResolveMaterialFamilyFilterSet(
        string categoria,
        string subcategoria,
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
            {
                combo.Items.Add(value);
            }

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


    private bool SameFilterValue(string left, string right)
    {
        return string.Equals((left ?? "").Trim(), (right ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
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
            string filterInfo = string.IsNullOrWhiteSpace(materialGridFilter) ? MaterialAdvancedFilterInfo() : $"búsqueda: {materialGridFilter} · {MaterialAdvancedFilterInfo()}";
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


    private void ClearMateriales()
    {
        if (Materiales.Count == 0) return;

        if (MessageBox.Show(
                "¿Vaciar toda la lista de precios?",
                "Vaciar lista de precios",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        Materiales.Clear();
        InvalidateMaterialSearchIndex();
        ReloadMaterialAdvancedFilterOptions(force: true);
        materialGridFilter = "";
        materialGridPageIndex = 0;
        ClearMaterialAdvancedFilters();
        if (txtMaterialGridSearch != null) txtMaterialGridSearch.Text = "";
        else LoadMaterialesGrid("", resetPage: true);
        status.Text = "Lista de precios vaciada.";
    }


    private void ConfigureMaterialesGridColumns()
    {
        if (gridMateriales == null) return;

        string currencyLabel = ProjectCurrencyLabel();

        // PERF Hist.:
        // Antes LoadMaterialesGrid() limpiaba y reconstruía todas las columnas en cada carga.
        // Eso reescribía anchos, estilos y preferencias incluso al tipear en el buscador o
        // al refrescar por moneda. Ahora la estructura se crea una sola vez por instancia
        // del grid; las recargas posteriores solo actualizan filas y, si cambia la moneda,
        // los textos de las columnas monetarias.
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
            ApplyGridPreferences("Materiales", gridMateriales);

            // Hist. UI: la descripción absorbe el ancho sobrante para que la tabla
            // ocupe todo el ancho disponible y no quede una franja blanca a la derecha.
            // El ancho fijo de arriba pasa a ser solo el mínimo de la columna.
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

            // Hist.: La búsqueda del catálogo puede recorrer miles de materiales.
            // Se calcula fuera del hilo UI y solo se vuelve al hilo UI para pintar la página visible.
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

            // Hist.: VirtualMode real. El DataGridView ya no crea una celda por valor;
            // solo pide los valores visibles mediante CellValueNeeded/CellValuePushed.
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

            UpdateHeaderBreadcrumbText();
            status.Text = $"Catálogo: {materialGridTotalVisible:N0} materiales visibles de {Materiales.Count:N0} totales · página {materialGridPageIndex + 1:N0}/{MaterialGridPageCount():N0} · {MaterialAdvancedFilterInfo()}.";
        }
        catch (Exception ex)
        {
            status.Text = "No se pudo actualizar la tabla de materiales.";
            ReportHandledException(ex, "Actualizar tabla de materiales", showUser: true);
        }
        finally
        {
            if (requestId == materialGridSearchRequestId)
                loadingMaterialGrid = false;
        }
    }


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

        // En grillas grandes, el material nuevo podría quedar en otra página.
        // Filtramos por su código para abrirlo y editarlo inmediatamente.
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
        status.Text = $"Material eliminado: {code}";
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

            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(desc))
                continue;

            if (string.IsNullOrWhiteSpace(code))
                code = NextNewMaterialCode();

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
                status.Text = $"Código duplicado no guardado: {code}. Cambia el código para evitar sobrescribir otro material.";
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
            if (rowChanged)
                mat.UltimaActualizacionPrecio = DateTime.Now;

            if (rowChanged)
                materialChanged = true;

            if (rowTaxonomyChanged)
                taxonomyChanged = true;

            row.Tag = mat.Codigo;
        }

        if (!materialChanged)
            return;

        InvalidateMaterialSearchIndex();

        if (taxonomyChanged)
            ReloadMaterialAdvancedFilterOptions(force: true);

        status.Text = taxonomyChanged
            ? "Catálogo actualizado: filtros técnicos recalculados."
            : "Catálogo de materiales actualizado en memoria.";
    }

    private async System.Threading.Tasks.Task SyncPriceFeedAsync(Button btn)
    {
        var urls = _prefs.PriceFeedUrls ?? new();
        if (urls.Count == 0)
        {
            MessageBox.Show(
                "No hay URLs de precios configuradas.\n\nVe a Preferencias → URLs de precios e ingresa al menos una URL JSON.",
                "Sin URLs configuradas", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        btn.Enabled = false;
        btn.Text = "Sincronizando…";
        status.Text = "Sincronizando banco de precios…";

        int updated = 0;
        int errors  = 0;

        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            foreach (string url in urls)
            {
                try
                {
                    string json = await http.GetStringAsync(url);
                    var rows = System.Text.Json.JsonSerializer.Deserialize<List<PriceFeedRow>>(json,
                        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (rows == null) continue;

                    PushUndoPoint("Sincronizar banco de precios");
                    foreach (var row in rows)
                    {
                        if (string.IsNullOrWhiteSpace(row.Codigo)) continue;
                        var mat = Materiales.FirstOrDefault(m =>
                            string.Equals(m.Codigo, row.Codigo, StringComparison.OrdinalIgnoreCase));
                        if (mat == null) continue;
                        mat.MatUf = row.MatUf;
                        mat.MoUf  = row.MoUf;
                        updated++;
                    }
                }
                catch
                {
                    errors++;
                }
            }
        }
        finally
        {
            btn.Enabled = true;
            btn.Text    = "Sincronizar precios ↓";
        }

        if (updated > 0)
        {
            MarkProjectDirty("materiales");
            LoadMaterialesGrid(materialGridFilter, resetPage: false);
        }

        status.Text = errors > 0
            ? $"Sincronización completada con errores: {updated} precios actualizados, {errors} URLs fallidas."
            : $"Precios actualizados: {updated} materiales sincronizados.";
    }

    private sealed record PriceFeedRow(string Codigo, decimal MatUf, decimal MoUf, string? Fecha);
}

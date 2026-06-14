using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private string currentItemId
    {
        get => cubicacionUiState.CurrentItemId;
        set => cubicacionUiState.CurrentItemId = value ?? "";
    }

    private string currentTemplate
    {
        get => cubicacionUiState.CurrentTemplate;
        set => cubicacionUiState.CurrentTemplate = value ?? "";
    }

    private bool loadingCubicacion
    {
        get => cubicacionUiState.LoadingCubicacion;
        set => cubicacionUiState.LoadingCubicacion = value;
    }

    private bool internalNavigation
    {
        get => cubicacionUiState.InternalNavigation;
        set => cubicacionUiState.InternalNavigation = value;
    }

    private string partidasItemFilter
    {
        get => cubicacionUiState.PartidasItemFilter;
        set => cubicacionUiState.PartidasItemFilter = value ?? "";
    }

    private Panel? inlineMaterialPanel
    {
        get => cubicacionUiState.InlineMaterialPanel;
        set => cubicacionUiState.InlineMaterialPanel = value;
    }

    private FlowLayoutPanel? inlineMaterialChipBar
    {
        get => cubicacionUiState.InlineMaterialChipBar;
        set => cubicacionUiState.InlineMaterialChipBar = value;
    }

    private ListBox? inlineMaterialList
    {
        get => cubicacionUiState.InlineMaterialList;
        set => cubicacionUiState.InlineMaterialList = value;
    }

    private TextBox? currentCodigoEditor
    {
        get => cubicacionUiState.CurrentCodigoEditor;
        set => cubicacionUiState.CurrentCodigoEditor = value;
    }

    private int inlineMaterialRowIndex
    {
        get => cubicacionUiState.InlineMaterialRowIndex;
        set => cubicacionUiState.InlineMaterialRowIndex = value;
    }

    private List<MaterialRow> inlineMaterialMatches
    {
        get => cubicacionUiState.InlineMaterialMatches;
        set => cubicacionUiState.InlineMaterialMatches = value ?? new List<MaterialRow>();
    }

    private MaterialCatalogFilter inlineMaterialActiveFilter
    {
        get => cubicacionUiState.InlineMaterialActiveFilter;
        set => cubicacionUiState.InlineMaterialActiveFilter = value ?? new MaterialCatalogFilter();
    }

    private string inlineMaterialRawQuery
    {
        get => cubicacionUiState.InlineMaterialRawQuery;
        set => cubicacionUiState.InlineMaterialRawQuery = value ?? "";
    }

    private int editingFixedRow
    {
        get => cubicacionUiState.EditingFixedRow;
        set => cubicacionUiState.EditingFixedRow = value;
    }

    private int editingQtyRow
    {
        get => cubicacionUiState.EditingQtyRow;
        set => cubicacionUiState.EditingQtyRow = value;
    }

    // Hist.: valor original de la celda al iniciar edición; permite saltarse
    // todo el guardado/recalculado/undo cuando el usuario solo hizo clic sin cambiar nada.
    private string? cubicacionEditOriginalValue;


    private int cubicacionGridPageIndex
    {
        get => cubicacionUiState.CubicacionPageIndex;
        set => cubicacionUiState.CubicacionPageIndex = Math.Max(0, value);
    }

    private int cubicacionGridPageSize
    {
        get => cubicacionUiState.CubicacionPageSize <= 0 ? 200 : cubicacionUiState.CubicacionPageSize;
        set => cubicacionUiState.CubicacionPageSize = Math.Max(50, value);
    }

    private int cubicacionGridTotalRows
    {
        get => cubicacionUiState.CubicacionTotalRows;
        set => cubicacionUiState.CubicacionTotalRows = Math.Max(0, value);
    }

    private Label? lblCubicacionPageInfo
    {
        get => cubicacionUiState.LblCubicacionPageInfo;
        set => cubicacionUiState.LblCubicacionPageInfo = value;
    }

    private Button? btnCubicacionFirstPage
    {
        get => cubicacionUiState.BtnCubicacionFirstPage;
        set => cubicacionUiState.BtnCubicacionFirstPage = value;
    }

    private Button? btnCubicacionPrevPage
    {
        get => cubicacionUiState.BtnCubicacionPrevPage;
        set => cubicacionUiState.BtnCubicacionPrevPage = value;
    }

    private Button? btnCubicacionNextPage
    {
        get => cubicacionUiState.BtnCubicacionNextPage;
        set => cubicacionUiState.BtnCubicacionNextPage = value;
    }

    private Button? btnCubicacionLastPage
    {
        get => cubicacionUiState.BtnCubicacionLastPage;
        set => cubicacionUiState.BtnCubicacionLastPage = value;
    }

    private ComboBox? cboCubicacionPageSize
    {
        get => cubicacionUiState.CboCubicacionPageSize;
        set => cubicacionUiState.CboCubicacionPageSize = value;
    }

    private bool materialSearchDirty
    {
        get => materialesUiState.MaterialSearchDirty;
        set => materialesUiState.MaterialSearchDirty = value;
    }

    private bool loadingMaterialGrid
    {
        get => materialesUiState.LoadingMaterialGrid;
        set => materialesUiState.LoadingMaterialGrid = value;
    }

    private string materialGridFilter
    {
        get => materialesUiState.MaterialGridFilter;
        set => materialesUiState.MaterialGridFilter = value ?? "";
    }

    private int materialGridPageIndex
    {
        get => materialesUiState.MaterialGridPageIndex;
        set => materialesUiState.MaterialGridPageIndex = value;
    }

    private int materialGridPageSize
    {
        get => materialesUiState.MaterialGridPageSize;
        set => materialesUiState.MaterialGridPageSize = value;
    }

    private int materialGridTotalVisible
    {
        get => materialesUiState.MaterialGridTotalVisible;
        set => materialesUiState.MaterialGridTotalVisible = value;
    }

    private SearchBox? txtMaterialGridSearch
    {
        get => materialesUiState.TxtMaterialGridSearch;
        set => materialesUiState.TxtMaterialGridSearch = value;
    }

    private Label? lblMaterialGridPageInfo
    {
        get => materialesUiState.LblMaterialGridPageInfo;
        set => materialesUiState.LblMaterialGridPageInfo = value;
    }

    private Button? btnMaterialFirstPage
    {
        get => materialesUiState.BtnMaterialFirstPage;
        set => materialesUiState.BtnMaterialFirstPage = value;
    }

    private Button? btnMaterialPrevPage
    {
        get => materialesUiState.BtnMaterialPrevPage;
        set => materialesUiState.BtnMaterialPrevPage = value;
    }

    private Button? btnMaterialNextPage
    {
        get => materialesUiState.BtnMaterialNextPage;
        set => materialesUiState.BtnMaterialNextPage = value;
    }

    private Button? btnMaterialLastPage
    {
        get => materialesUiState.BtnMaterialLastPage;
        set => materialesUiState.BtnMaterialLastPage = value;
    }

    private ComboBox? cboMaterialPageSize
    {
        get => materialesUiState.CboMaterialPageSize;
        set => materialesUiState.CboMaterialPageSize = value;
    }

    private ComboBox? cboMaterialCategoria
    {
        get => materialesUiState.CboMaterialCategoria;
        set => materialesUiState.CboMaterialCategoria = value;
    }

    private ComboBox? cboMaterialSubcategoria
    {
        get => materialesUiState.CboMaterialSubcategoria;
        set => materialesUiState.CboMaterialSubcategoria = value;
    }

    private ComboBox? cboMaterialSubcategoria2
    {
        get => materialesUiState.CboMaterialSubcategoria2;
        set => materialesUiState.CboMaterialSubcategoria2 = value;
    }

    private ComboBox? cboMaterialTipoInstalacion
    {
        get => materialesUiState.CboMaterialTipoInstalacion;
        set => materialesUiState.CboMaterialTipoInstalacion = value;
    }

    private SearchBox? txtMaterialSpecFilter
    {
        get => materialesUiState.TxtMaterialSpecFilter;
        set => materialesUiState.TxtMaterialSpecFilter = value;
    }

    private bool updatingMaterialFilterControls
    {
        get => materialesUiState.UpdatingMaterialFilterControls;
        set => materialesUiState.UpdatingMaterialFilterControls = value;
    }

    private bool materialFilterOptionsDirty
    {
        get => materialesUiState.MaterialFilterOptionsDirty;
        set => materialesUiState.MaterialFilterOptionsDirty = value;
    }

    private string materialGridColumnsCurrencyLabel
    {
        get => materialesUiState.MaterialGridColumnsCurrencyLabel;
        set => materialesUiState.MaterialGridColumnsCurrencyLabel = value ?? "";
    }

    private List<(MaterialRow Material, string CodigoKey, string DescripcionKey, string SearchKey)> materialSearchIndex
        => materialesUiState.MaterialSearchIndex;

    private Dictionary<MaterialRow, bool> materialPvcHighlightCache
        => materialesUiState.MaterialPvcHighlightCache;
}

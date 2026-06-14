using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Estado transitorio del catálogo de materiales.
/// Mantiene filtros, paginación e índice de búsqueda fuera de MainForm.
/// </summary>
public sealed class MaterialesUiState
{
    public bool MaterialSearchDirty { get; set; } = true;
    public bool LoadingMaterialGrid { get; set; }
    public string MaterialGridFilter { get; set; } = "";
    public int MaterialGridPageIndex { get; set; }
    public int MaterialGridPageSize { get; set; } = 250;
    public int MaterialGridTotalVisible { get; set; }

    public SearchBox? TxtMaterialGridSearch { get; set; }
    public Label? LblMaterialGridPageInfo { get; set; }
    public Button? BtnMaterialFirstPage { get; set; }
    public Button? BtnMaterialPrevPage { get; set; }
    public Button? BtnMaterialNextPage { get; set; }
    public Button? BtnMaterialLastPage { get; set; }
    public ComboBox? CboMaterialPageSize { get; set; }
    public ComboBox? CboMaterialCategoria { get; set; }
    public ComboBox? CboMaterialSubcategoria { get; set; }
    public ComboBox? CboMaterialSubcategoria2 { get; set; }
    public ComboBox? CboMaterialTipoInstalacion { get; set; }
    public SearchBox? TxtMaterialSpecFilter { get; set; }

    public bool UpdatingMaterialFilterControls { get; set; }
    public bool MaterialFilterOptionsDirty { get; set; } = true;
    public string MaterialGridColumnsCurrencyLabel { get; set; } = "";
    public List<(MaterialRow Material, string CodigoKey, string DescripcionKey, string SearchKey)> MaterialSearchIndex { get; } = new();
    public Dictionary<MaterialRow, bool> MaterialPvcHighlightCache { get; } = new();
}

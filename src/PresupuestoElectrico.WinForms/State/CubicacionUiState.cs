using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Estado transitorio de la pantalla de Cubicación.
/// No contiene datos persistentes del presupuesto; solo selección, navegación,
/// edición y autocompletado de la UI.
/// </summary>
public sealed class CubicacionUiState
{
    public string CurrentItemId { get; set; } = "";
    public string CurrentTemplate { get; set; } = "";
    public bool LoadingCubicacion { get; set; }
    public bool InternalNavigation { get; set; }
    public string PartidasItemFilter { get; set; } = "";

    public Panel? InlineMaterialPanel { get; set; }
    public FlowLayoutPanel? InlineMaterialChipBar { get; set; }
    public ListBox? InlineMaterialList { get; set; }
    public TextBox? CurrentCodigoEditor { get; set; }
    public int InlineMaterialRowIndex { get; set; } = -1;
    public List<MaterialRow> InlineMaterialMatches { get; set; } = new();
    public MaterialCatalogFilter InlineMaterialActiveFilter { get; set; } = new();
    public string InlineMaterialRawQuery { get; set; } = "";

    public int EditingFixedRow { get; set; } = -1;
    public int EditingQtyRow { get; set; } = -1;

    public int CubicacionPageIndex { get; set; } = 0;
    public int CubicacionPageSize { get; set; } = 200;
    public int CubicacionTotalRows { get; set; } = 0;
    public Label? LblCubicacionPageInfo { get; set; }
    public Button? BtnCubicacionFirstPage { get; set; }
    public Button? BtnCubicacionPrevPage { get; set; }
    public Button? BtnCubicacionNextPage { get; set; }
    public Button? BtnCubicacionLastPage { get; set; }
    public ComboBox? CboCubicacionPageSize { get; set; }
}

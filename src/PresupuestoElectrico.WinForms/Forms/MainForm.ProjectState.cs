using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectInfoRow ProjectInfo => projectSession.ProjectInfo;

    private List<ItemizadoRow> Itemizado => projectSession.Itemizado;
    private List<MaterialRow> Materiales => projectSession.Materiales;
    private List<CubicacionRow> Cubicacion => projectSession.Cubicacion;
    private List<TemplateRow> Plantillas => projectSession.Plantillas;
    private List<BudgetVersionRow> BudgetVersions => projectSession.Versiones;
    private List<ApuRow> Apus => projectSession.Apus;
    private List<ChangeOrderRow> OrdenesCambio => projectSession.OrdenesCambio;
    private List<BudgetStatusHistoryRow> BudgetStatusHistory => projectSession.BudgetStatusHistory;
    private List<CubicacionCellCommentRow> CubicacionCellComments => projectSession.CubicacionCellComments;
    private List<RealCostRow> RealCosts => projectSession.RealCosts;
    private List<TechnicalValidationRuleRow> TechnicalValidationRules => projectSession.TechnicalValidationRules;
    private List<PartidaWorkflowRow> PartidaWorkflow => projectSession.PartidaWorkflow;
    private List<PartidaChangeTimelineRow> PartidaTimeline => projectSession.PartidaTimeline;
    private List<ProactiveAlertRuleRow> ProactiveAlertRules => projectSession.ProactiveAlertRules;
    private LaborDaySettingsRow LaborDaySettings => projectSession.LaborDaySettings;
    private Dictionary<string, string[]> qtyHeadersByItem => projectSession.QtyHeadersByItem;
    private List<ZonaProyecto> ZonasProyecto => projectSession.ZonasProyecto;
    private List<MeasurementLineRow> Mediciones => projectSession.Mediciones;
    private Dictionary<string, decimal> projectVariables => projectSession.ProjectVariables;

    private string activeBudgetVersionId
    {
        get => projectSession.ActiveVersionId;
        set => projectSession.ActiveVersionId = value ?? "";
    }

    private string currentProjectPath
    {
        get => projectSession.CurrentProjectPath;
        set => projectSession.CurrentProjectPath = value ?? "";
    }
}

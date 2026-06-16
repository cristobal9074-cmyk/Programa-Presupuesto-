using System;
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

    private string currentProjectName
    {
        get => ProjectInfo.Nombre;
        set => ProjectInfo.Nombre = string.IsNullOrWhiteSpace(value) ? "Proyecto sin nombre" : value;
    }

    private string currentClientName
    {
        get => ProjectInfo.Cliente;
        set => ProjectInfo.Cliente = string.IsNullOrWhiteSpace(value) ? "Cliente sin nombre" : value;
    }

    private string currentLocation
    {
        get => ProjectInfo.Ubicacion;
        set => ProjectInfo.Ubicacion = string.IsNullOrWhiteSpace(value) ? "Sin ubicación" : value;
    }

    private string currentUserName
    {
        get => ProjectInfo.UsuarioNombre;
        set => ProjectInfo.UsuarioNombre = string.IsNullOrWhiteSpace(value) ? Environment.UserName : value;
    }

    private string currentUserRole
    {
        get => ProjectInfo.UsuarioRol;
        set => ProjectInfo.UsuarioRol = string.IsNullOrWhiteSpace(value) ? "Usuario" : value;
    }

    private string currentBudgetStatus
    {
        get => ProjectInfo.EstadoPresupuesto;
        set => ProjectInfo.EstadoPresupuesto = string.IsNullOrWhiteSpace(value) ? "Borrador" : value;
    }

    private DateTime projectCreatedAt
    {
        get => ProjectInfo.FechaCreacion;
        set => ProjectInfo.FechaCreacion = value == default ? DateTime.Now : value;
    }

    private DateTime projectModifiedAt
    {
        get => ProjectInfo.FechaModificacion;
        set => ProjectInfo.FechaModificacion = value == default ? DateTime.Now : value;
    }

    private decimal valorUfClp
    {
        get => ProjectInfo.ValorUfClp;
        set => ProjectInfo.ValorUfClp = value;
    }

    private string projectCurrency
    {
        get => ProjectInfo.MonedaPresupuesto;
        set => ProjectInfo.MonedaPresupuesto = string.IsNullOrWhiteSpace(value) ? "UF" : value;
    }

    private decimal tipoCambioUsdClp
    {
        get => ProjectInfo.TipoCambioUsdClp;
        set => ProjectInfo.TipoCambioUsdClp = value;
    }

    private DateTime fechaTipoCambio
    {
        get => ProjectInfo.FechaTipoCambio;
        set => ProjectInfo.FechaTipoCambio = value;
    }

    private bool autoActualizarIndicadores
    {
        get => ProjectInfo.AutoActualizarIndicadores;
        set => ProjectInfo.AutoActualizarIndicadores = value;
    }

    private decimal gastosGeneralesPct
    {
        get => ProjectInfo.GastosGeneralesPct;
        set => ProjectInfo.GastosGeneralesPct = value;
    }

    private decimal utilidadPct
    {
        get => ProjectInfo.UtilidadPct;
        set => ProjectInfo.UtilidadPct = value;
    }

    // Hist.: variables del motor único de costos.
    // Por defecto no alteran proyectos existentes.
    private decimal herramientasPct
    {
        get => ProjectInfo.HerramientasPct;
        set => ProjectInfo.HerramientasPct = value;
    }

    private decimal mermasPct
    {
        get => ProjectInfo.MermasPct;
        set => ProjectInfo.MermasPct = value;
    }

    private BudgetApuMode apuCostingMode
    {
        get => BudgetSettings.ParseApuMode(ProjectInfo.ApuCostingMode);
        set => ProjectInfo.ApuCostingMode = value.ToString();
    }

    private decimal riesgoPct
    {
        get => ProjectInfo.RiesgoPct;
        set => ProjectInfo.RiesgoPct = value;
    }

    private decimal descuentoPct
    {
        get => ProjectInfo.DescuentoPct;
        set => ProjectInfo.DescuentoPct = value;
    }

    private decimal ivaPct
    {
        get => ProjectInfo.IvaPct;
        set => ProjectInfo.IvaPct = value;
    }

    private bool incluirIvaEnTotal
    {
        get => ProjectInfo.IncluirIvaEnTotal;
        set => ProjectInfo.IncluirIvaEnTotal = value;
    }

    private decimal metrosCuadrados
    {
        get => ProjectInfo.MetrosCuadrados;
        set => ProjectInfo.MetrosCuadrados = value;
    }

    private OfferPdfSettings offerPdfSettings
    {
        get => projectSession.OfferPdfSettings;
        set => projectSession.OfferPdfSettings = value;
    }
}

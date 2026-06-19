namespace PresupuestoElectrico;

public static class ProjectSnapshotIntegrity
{
    public static void Ensure(ProjectFileData value)
    {
        value.Proyecto ??= new ProjectInfoRow();
        value.Itemizado ??= new List<ItemizadoRow>();
        value.Materiales ??= new List<MaterialRow>();
        value.Cubicacion ??= new List<CubicacionRow>();
        value.Plantillas ??= new List<TemplateRow>();
        value.ConjuntosElectricos ??= new List<ConjuntoElectricoRow>();
        value.CubicacionRecursos ??= new List<CubicacionRecursoRow>();
        value.CubicacionZonaCantidades ??= new List<CubicacionZonaCantidadRow>();
        value.CubicacionValorizaciones ??= new List<CubicacionValorizacionRow>();
        value.PartidaApuVinculos ??= new List<PartidaApuVinculoRow>();
        value.QtyHeadersByItem ??= new Dictionary<string, string[]>();
        value.Zonas ??= new List<ZonaProyecto>();
        value.Mediciones ??= new List<MeasurementLineRow>();
        value.Calculadora ??= new List<CalcCellRow>();
        value.Versiones ??= new List<BudgetVersionRow>();
        value.Apus ??= new List<ApuRow>();
        value.OrdenesCambio ??= new List<ChangeOrderRow>();
        value.CubicacionSC ??= new List<CuadroCargaSCRow>();
        value.CubicacionScConfig ??= CubicacionScConfig.Default();
        value.ActiveVersionId ??= "";

        EnsureProjectInfo(value.Proyecto);
        EnsureApus(value.Apus);
        EnsureConjuntos(value.ConjuntosElectricos);
    }

    private static void EnsureProjectInfo(ProjectInfoRow project)
    {
        project.AntecedentesTecnicos ??= new List<AntecedenteTecnicoRow>();
        project.LaborDaySettings ??= new LaborDaySettingsRow();
        project.Variables ??= new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        project.OfertaPdf ??= new OfferPdfSettings();
        project.HistorialEstados ??= new List<BudgetStatusHistoryRow>();
        project.EstadosPago ??= new List<EstadoPagoRow>();
        project.CubicacionCellComments ??= new List<CubicacionCellCommentRow>();
        project.TechnicalValidationRules ??= new List<TechnicalValidationRuleRow>();
        project.RealCosts ??= new List<RealCostRow>();
        project.PartidaWorkflow ??= new List<PartidaWorkflowRow>();
        project.PartidaTimeline ??= new List<PartidaChangeTimelineRow>();
        project.ProactiveAlertRules ??= new List<ProactiveAlertRuleRow>();
    }

    private static void EnsureApus(IEnumerable<ApuRow> apus)
    {
        foreach (var apu in apus)
        {
            apu.CondicionesLaborales ??= new ApuCondicionesLaboralesRow();
            apu.Recursos ??= new List<ApuRecursoRow>();
        }
    }

    private static void EnsureConjuntos(IEnumerable<ConjuntoElectricoRow> conjuntos)
    {
        foreach (var conjunto in conjuntos)
            conjunto.Recursos ??= new List<ConjuntoRecursoRow>();
    }
}

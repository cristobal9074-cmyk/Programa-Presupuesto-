namespace QubiCostElectrical;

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
        value.Versiones ??= new List<BudgetVersionRow>();
        value.Apus ??= new List<ApuRow>();
        value.OrdenesCambio ??= new List<ChangeOrderRow>();
        value.CubicacionSC ??= new List<CuadroCargaSCRow>();
        value.CubicacionScConfig ??= CubicacionScConfig.Default();
        EnsureScConfigSistemas(value.CubicacionScConfig);
        value.HojaCubicacion ??= new List<HojaCubicacionItem>();
        value.ActiveVersionId ??= "";

        EnsureProjectInfo(value.Proyecto);
        EnsureApus(value.Apus);
        EnsureConjuntos(value.ConjuntosElectricos);
        EnsureCubicacionSC(value.CubicacionSC);
        EnsureMaterialesClp(value.Materiales, value.Proyecto.ValorUfClp);
        EnsureCubicacionClp(value.Cubicacion, value.Proyecto.ValorUfClp);
    }

    // Mismo patrón que EnsureMaterialesClp, pero para las líneas ya cubicadas (recursos por
    // partida): siembra MatClp/MoClp desde MatUf/MoUf × ValorUfClp una sola vez, para no perder
    // el precio de recursos ya cubicados antes de este cambio.
    private static void EnsureCubicacionClp(IEnumerable<CubicacionRow> filas, decimal valorUfClp)
    {
        foreach (var r in filas)
        {
            if (r.MatClp == 0m && r.MoClp == 0m && (r.MatUf > 0m || r.MoUf > 0m) && valorUfClp > 0m)
            {
                r.MatClp = Math.Round(r.MatUf * valorUfClp, 0, MidpointRounding.AwayFromZero);
                r.MoClp = Math.Round(r.MoUf * valorUfClp, 0, MidpointRounding.AwayFromZero);
            }
        }
    }

    // Migra la lista de precios de proyectos anteriores al modelo "CLP es la fuente": si un
    // material ya tenía MatUf/MoUf cargado (en UF, como funcionaba antes) pero todavía no tiene
    // MatClp/MoClp, se siembra MatClp = MatUf × ValorUfClp para no perder el precio ya cargado.
    // Solo corre una vez por material (mientras MatClp/MoClp sigan en 0); de ahí en adelante
    // MatClp/MoClp son la fuente y MatUf/MoUf se recalculan desde ellos (ver
    // MaterialRow.RecalcularUf), así que esta siembra no vuelve a pisar ediciones del usuario.
    private static void EnsureMaterialesClp(IEnumerable<MaterialRow> materiales, decimal valorUfClp)
    {
        foreach (var m in materiales)
        {
            if (m.MatClp == 0m && m.MoClp == 0m && (m.MatUf > 0m || m.MoUf > 0m) && valorUfClp > 0m)
            {
                m.MatClp = Math.Round(m.MatUf * valorUfClp, 0, MidpointRounding.AwayFromZero);
                m.MoClp = Math.Round(m.MoUf * valorUfClp, 0, MidpointRounding.AwayFromZero);
            }
        }
    }

    // Sana el catálogo de fases/alim: garantiza que existan las fases estándar (M/T/EM) con su
    // N° de conductores y merma. Proyectos guardados con un catálogo viejo o incompleto (p. ej.
    // con las fases con nombre largo "Monofásico"/"Trifásico", que ApplySistema ya no reconoce)
    // dejaban de multiplicar por el alim y caían al valor por defecto (3 conductores). Solo AGREGA
    // las fases faltantes; no toca las que el usuario ya configuró.
    private static void EnsureScConfigSistemas(CubicacionScConfig config)
    {
        config.Sistemas ??= new List<SistemaSC>();
        foreach (var def in CubicacionScConfig.Default().Sistemas)
        {
            if (!config.Sistemas.Any(s => string.Equals(s.Nombre, def.Nombre, StringComparison.OrdinalIgnoreCase)))
                config.Sistemas.Add(new SistemaSC { Nombre = def.Nombre, NumConductores = def.NumConductores, MermaPct = def.MermaPct });
        }
    }

    // Migra circuitos SC de proyectos anteriores a los dos tramos independientes: si tienen el
    // largo único legacy (LargoCircuito) pero aún no los metrajes por tramo, se siembra el tramo
    // que corresponda según cómo se canalizaba el circuito. LargoCircuito se conserva (el
    // ViewModel lo mantiene = suma de ambos tramos), así que la siembra ocurre una sola vez.
    private static void EnsureCubicacionSC(IEnumerable<CuadroCargaSCRow> cuadros)
    {
        foreach (var cuadro in cuadros)
        {
            cuadro.Circuitos ??= new List<CircuitoSCRow>();
            foreach (var c in cuadro.Circuitos)
            {
                c.Artefactos ??= new List<ArtefactoSCRow>();
                c.PisosTramos ??= new List<CircuitoPisoTramo>();
                if (c.MetrosBandeja == 0m && c.MetrosTuberia == 0m && c.LargoCircuito > 0m)
                {
                    if (c.EsPorBandeja) c.MetrosBandeja = c.LargoCircuito;
                    else c.MetrosTuberia = c.LargoCircuito;
                }
            }
        }
    }

    private static void EnsureProjectInfo(ProjectInfoRow project)
    {
        project.AntecedentesTecnicos ??= new List<AntecedenteTecnicoRow>();
        project.LaborDaySettings ??= new LaborDaySettingsRow();
        project.Variables ??= new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        project.OfertaPdf ??= new OfferPdfSettings();
        project.HistorialEstados ??= new List<BudgetStatusHistoryRow>();
        project.CubicacionCellComments ??= new List<CubicacionCellCommentRow>();
        project.TechnicalValidationRules ??= new List<TechnicalValidationRuleRow>();
        project.RealCosts ??= new List<RealCostRow>();
        project.PartidaWorkflow ??= new List<PartidaWorkflowRow>();
        project.PartidaTimeline ??= new List<PartidaChangeTimelineRow>();
        project.AuditLog ??= new List<ProjectAuditEntryRow>();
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

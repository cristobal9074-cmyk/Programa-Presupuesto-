namespace PresupuestoElectrico;

public sealed class ItemizadoRow
{
    public string Id { get; set; } = "";
    public string Item { get; set; } = "";
    // Hist.: código WBS formal para paquetes de trabajo.
    // Mantiene compatibilidad con Item: si está vacío, la UI puede usar Item como fallback.
    public string WBSCode { get; set; } = "";
    public string ParentId { get; set; } = "";
    public int NivelJerarquico { get; set; }
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = Unidades.GL;
    public decimal Cantidad { get; set; } = 1;
    public bool EsTitulo { get; set; }
    // Hist.: observación libre de la partida. Editable en Cubicación y exportada en la
    // columna OBSERVACIONES de la hoja de resumen.
    public string Observaciones { get; set; } = "";
}

public sealed class MaterialRow
{
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    public string Categoria { get; set; } = "";
    // Hist.: catálogo profesional eléctrico con jerarquía y filtros técnicos.
    // Ej.: Categoria = "Canalización", Subcategoria = "Conduit", Subcategoria2 = "PVC".
    public string Subcategoria { get; set; } = "";
    public string Subcategoria2 { get; set; } = "";
    public string TipoInstalacion { get; set; } = ""; // Interior / Exterior / Bajo tierra / Húmedo / Industrial / etc.
    public string EspecificacionTecnica { get; set; } = "";
    public decimal MatUf { get; set; }
    public decimal MoUf { get; set; }
    // Hist.: trazabilidad profesional del precio.
    public string MonedaPrecio { get; set; } = Moneda.UF;
    public decimal UfUsadaClp { get; set; }
    public string Proveedor { get; set; } = "";
    public string Marca { get; set; } = "";
    // Hist.: agrupa alternativas equivalentes por familia técnica.
    // Ej.: THHN-2.5 puede agrupar Nexans, Madeco, Covisa, etc.
    public string EquivalenciaKey { get; set; } = "";
    public string OrigenPrecio { get; set; } = "Lista de precios";
    public DateTime FechaPrecio { get; set; } = DateTime.Today;
    [System.Text.Json.Serialization.JsonIgnore]
    public int PrecioAntiguedadDias => FechaPrecio == default ? 0 : Math.Max(0, (DateTime.Today - FechaPrecio.Date).Days);
    public string UsuarioPrecio { get; set; } = "";
    public DateTime UltimaActualizacionPrecio { get; set; } = DateTime.Now;
    public string EstadoPrecio { get; set; } = EstadoRecurso.OK;
}

public sealed class CubicacionRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ItemId { get; set; } = "";
    public string Tipo { get; set; } = TipoRecurso.MAT;
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal MatUf { get; set; }
    public decimal MoUf { get; set; }
    public string Area { get; set; } = "General";
    // Hist.: conserva lo que el presupuestista escribió en cada celda gris de cantidad.
    // Ej.: "14.5 * 2 + 3", "largo_corredor * 1.1".
    public string[] QtyExpressions { get; set; } = Array.Empty<string>();
    // Hist.: fórmula opcional que combina zonas.
    // Ej.: zona_1 + zona_2 * 1.1, q1 + q2, SUMA de pisos, etc.
    public string TotalExpression { get; set; } = "";
    // -1 significa usar regla global del proyecto. 0 significa forzar 0% en esta fila.
    public decimal MermaPctOverride { get; set; } = -1m;
    public decimal HerramientasPctOverride { get; set; } = -1m;
    // Redondeo profesional para rollos/cortes: 100 ML, 50 ML, etc.
    public decimal RedondeoMultiplo { get; set; } = 0m;
    public string RedondeoModo { get; set; } = ModoRedondeo.Ninguno;
    public decimal UfUnit => MatUf + MoUf;
    public decimal UfTotal => Cantidad * UfUnit;
}


public enum ApuTipoRecurso
{
    MAT,
    MO,
    EQ,
    SC,
    HH,
    HERR,
    TR
}

public enum ApuEstadoRevision
{
    OK,
    FaltaPrecio,
    RevisarRendimiento
}

public sealed class ApuRecursoRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ApuTipoRecurso Tipo { get; set; } = ApuTipoRecurso.MAT;
    public string CodigoMaterial { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";

    // En APU profesional, Rendimiento se usa como consumo unitario por unidad de partida.
    // Ej.: 1.05 m de PVC por 1 ML de partida, 0.18 HH por punto, 0.02 jornada de equipo por unidad.
    public decimal Rendimiento { get; set; } = 1m;
    public decimal PrecioUf { get; set; }

    public string Cuadrilla { get; set; } = "";
    public decimal RendHH { get; set; }
    public decimal ValorHHUf { get; set; }
    public decimal MermaPct { get; set; }
    public decimal ImprevistosPct { get; set; }
    public string FuentePrecio { get; set; } = "Lista de precios";
    public DateTime FechaPrecio { get; set; } = DateTime.Today;
    public string Proveedor { get; set; } = "";
    public string Estado { get; set; } = EstadoRecurso.OK;
    public string Nota { get; set; } = "";

    public decimal ConsumoUnitario => Rendimiento;
    public decimal PrecioBaseUf => Tipo == ApuTipoRecurso.MO && ValorHHUf > 0m ? ValorHHUf : PrecioUf;
    public decimal CostoBaseUf => Rendimiento * PrecioBaseUf;
    public decimal MermaUf => CostoBaseUf * MermaPct / 100m;
    public decimal ImprevistosUf => (CostoBaseUf + MermaUf) * ImprevistosPct / 100m;
    public decimal CostoUnitUf => CostoBaseUf + MermaUf + ImprevistosUf;
    public decimal HHUnitarias => Tipo == ApuTipoRecurso.MO || Tipo == ApuTipoRecurso.HH
        ? (RendHH > 0m ? RendHH : Rendimiento)
        : 0m;
}

public sealed class ApuRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ItemId { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal CantidadPartida { get; set; } = 1m;
    public decimal Rendimiento { get; set; } = 1m;
    public string CuadrillaBase { get; set; } = "";
    public decimal HHUnitarias { get; set; }
    public decimal ValorHHUf { get; set; }
    public decimal HerramientasPct { get; set; } = 3m;
    public decimal MermaPct { get; set; } = 0m;
    public decimal TransportePct { get; set; } = 0m;
    public decimal ImprevistosAlzaPct { get; set; } = 2m;
    public string FuentePrecio { get; set; } = "APU del proyecto";
    public DateTime FechaPrecio { get; set; } = DateTime.Today;
    public string Proveedor { get; set; } = "";
    public string Estado { get; set; } = EstadoRecurso.OK;
    public string NotaRevision { get; set; } = "";
    public List<ApuRecursoRow> Recursos { get; set; } = new();

    public decimal CostoMaterialUf => Recursos.Where(r => r.Tipo == ApuTipoRecurso.MAT).Sum(r => r.CostoUnitUf);
    public decimal CostoMoUf => Recursos.Where(r => r.Tipo == ApuTipoRecurso.MO).Sum(r => r.CostoUnitUf);
    public decimal CostoEquipoUf => Recursos.Where(r => r.Tipo == ApuTipoRecurso.EQ).Sum(r => r.CostoUnitUf);
    public decimal CostoScUf => Recursos.Where(r => r.Tipo == ApuTipoRecurso.SC).Sum(r => r.CostoUnitUf);
    public decimal CostoHhUf => Recursos.Where(r => r.Tipo == ApuTipoRecurso.HH).Sum(r => r.CostoUnitUf);
    public decimal CostoHerramientasRecursoUf => Recursos.Where(r => r.Tipo == ApuTipoRecurso.HERR).Sum(r => r.CostoUnitUf);
    public decimal CostoTransporteRecursoUf => Recursos.Where(r => r.Tipo == ApuTipoRecurso.TR).Sum(r => r.CostoUnitUf);
    public decimal CostoDirectoBaseUf => CostoMaterialUf + CostoMoUf + CostoEquipoUf + CostoScUf + CostoHhUf + CostoHerramientasRecursoUf + CostoTransporteRecursoUf;
    public decimal HerramientasCalculadoUf => CostoHerramientasRecursoUf > 0m ? CostoHerramientasRecursoUf : (CostoMoUf + CostoHhUf) * HerramientasPct / 100m;
    public decimal MermaUf => CostoMaterialUf * MermaPct / 100m;
    public decimal TransporteUf => CostoTransporteRecursoUf > 0m ? CostoTransporteRecursoUf : (CostoMaterialUf + CostoEquipoUf) * TransportePct / 100m;
    public decimal CostoDirectoUf => CostoDirectoBaseUf + (CostoHerramientasRecursoUf > 0m ? 0m : HerramientasCalculadoUf) + MermaUf + (CostoTransporteRecursoUf > 0m ? 0m : TransporteUf);
    public decimal ImprevistosUf => CostoDirectoUf * ImprevistosAlzaPct / 100m;
    public decimal PrecioUnitUf => CostoDirectoUf + ImprevistosUf;
    public decimal TotalPartidaUf => PrecioUnitUf * (CantidadPartida <= 0m ? 1m : CantidadPartida);
}

public sealed class TemplateItemRow
{
    // Clase = MATERIAL mantiene compatibilidad con las plantillas antiguas.
    // Clase = PLANTILLA permite crear plantillas compuestas/sub-plantillas.
    public string Clase { get; set; } = "MATERIAL";
    public string Codigo { get; set; } = "";
    public string SubPlantilla { get; set; } = "";
    public decimal Factor { get; set; } = 1;
    public decimal Minimo { get; set; }
    public string Tipo { get; set; } = TipoRecurso.MAT;
}

public sealed class TemplateRow
{
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string UnidadBase { get; set; } = Unidades.ML;
    public string Keywords { get; set; } = "";
    public string Area { get; set; } = "General";
    public List<TemplateItemRow> Items { get; set; } = new();
}



public sealed class CalcCellRow
{
    public int Row { get; set; }
    public int Col { get; set; }
    public string Value { get; set; } = "";
}


public sealed class BudgetStatusHistoryRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string EstadoAnterior { get; set; } = "";
    public string EstadoNuevo { get; set; } = EstadoPartida.Borrador;
    public DateTime Fecha { get; set; } = DateTime.Now;
    public string Usuario { get; set; } = "";
    public string Nota { get; set; } = "";
    // Hist.: aprobación trazable para auditorías.
    public string ApprovedBy { get; set; } = "";
    public DateTime? ApprovalDate { get; set; }
    public string DigitalSignatureHash { get; set; } = "";
    public string TransitionHash { get; set; } = "";
}



public sealed class OfferPlanReferenceRow
{
    public string Revision { get; set; } = "";
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Disciplina { get; set; } = "Electricidad";
}

public sealed class OfferProductSpecificationRow
{
    public string Categoria { get; set; } = "";
    public string Marca { get; set; } = "";
    public string Especificacion { get; set; } = "";
}

public sealed class OfferPdfSettings
{
    public string CompanyName { get; set; } = "";
    public string CompanyRut { get; set; } = "";
    public string CompanyAddress { get; set; } = "";
    public string CompanyPhone { get; set; } = "";
    public string CompanyEmail { get; set; } = "";
    public string CompanyWebsite { get; set; } = "";
    public string LogoPath { get; set; } = "";

    public string OfferNumber { get; set; } = "";
    public string RevisionTag { get; set; } = "Rev 0";
    public string OfferTitle { get; set; } = "PRESUPUESTO INSTALACIONES ELÉCTRICAS";
    public DateTime OfferDate { get; set; } = DateTime.Today;
    public string RecipientName { get; set; } = "Sr.";
    public string RecipientCompany { get; set; } = "";
    public string Reference { get; set; } = "Presupuesto Instalaciones Eléctricas";
    public string ProjectDuration { get; set; } = "18 meses";
    public int ValidityDays { get; set; } = 30;
    public bool IncludeIvaNote { get; set; } = true;
    public bool UseManualNetAmountUf { get; set; }
    public decimal ManualNetAmountUf { get; set; }

    public string ScopeText { get; set; } = "Suministro y montaje de tableros eléctricos.\r\nSuministro y montaje de alimentadores generales y distribución.\r\nSuministro y montaje de escalerillas y bandejas porta conductores.\r\nMontaje de equipos de iluminación.\r\nCanalización y cableado de iluminación, enchufes, fuerza, computación y climatización.\r\nCanalización y enlauchado de sistemas de corrientes débiles según proyecto.";
    public string ExclusionsText { get; set; } = "No se incluyen pagos a la compañía distribuidora, empalmes o equipos de medida no indicados.\r\nNo se incluyen obras civiles, excavaciones, retapes, pintura, cámaras, bases, calados ni compactados.\r\nNo se incluyen equipos de iluminación salvo que estén indicados expresamente en la oferta.\r\nNo se consideran circuitos no proyectados en planos, cuadros de carga o diagramas unilineales.";
    public string CommercialConditionsText { get; set; } = "Monto: de acuerdo con valor neto indicado en oferta comercial.\r\nImpuestos: se debe agregar 19% IVA cuando corresponda.\r\nMoneda del contrato: Unidades de Fomento.\r\nAnticipo: 15% contado.\r\nSaldo: estados de pago mensuales conforme a avance de obra.\r\nRetenciones: 5% de cada estado de pago hasta enterar el porcentaje acordado.";
    public string ObservationsText { get; set; } = "Las marcas indicadas podrán ser reemplazadas por equivalente técnico, previa aprobación de la ITO o mandante. La oferta considera ejecución conforme a planos y antecedentes recibidos.";

    // Hist.: carta de presentación editable del proyecto.
    // Se guarda dentro del proyecto y se imprime como primera hoja de contenido del PDF de oferta.
    public bool IncludePresentationLetter { get; set; } = true;
    public string PresentationLetterTitle { get; set; } = "CARTA DE PRESENTACIÓN";
    public string PresentationLetterText { get; set; } = "Estimados señores:\r\n\r\nJunto con saludar, presentamos nuestra oferta técnica y comercial para la ejecución de las instalaciones eléctricas del proyecto indicado. La presente propuesta considera los antecedentes recibidos, planos, especificaciones técnicas y condiciones comerciales detalladas en este documento.\r\n\r\nEl alcance, exclusiones, condiciones de pago, duración, marcas y listado de planos forman parte integral de esta oferta. Cualquier modificación de proyecto, aumento o disminución de obra deberá ser formalizada mediante orden de cambio aprobada por las partes.";

    public string SignatureName { get; set; } = "";
    public string SignatureRole { get; set; } = "";
    public string SignaturePhone { get; set; } = "";
    public string SignatureEmail { get; set; } = "";

    public List<OfferPlanReferenceRow> Planos { get; set; } = new();
    public List<OfferProductSpecificationRow> Productos { get; set; } = new();
}


public sealed class SensitivityScenarioRow
{
    public decimal MaterialVariationPct { get; set; }
    public decimal MaterialBaseUf { get; set; }
    public decimal MaterialNuevoUf { get; set; }
    public decimal ManoObraUf { get; set; }
    public decimal EquiposUf { get; set; }
    public decimal SubcontratosUf { get; set; }
    public decimal HerramientasUf { get; set; }
    public decimal MermasUf { get; set; }
    public decimal CostoDirectoUf { get; set; }
    public decimal RiesgoUf { get; set; }
    public decimal GastosGeneralesUf { get; set; }
    public decimal UtilidadUf { get; set; }
    public decimal TotalVentaUf { get; set; }
    public decimal DeltaVentaUf { get; set; }
    public decimal DeltaVentaPct { get; set; }
    public decimal UfM2 { get; set; }
    public string Estado { get; set; } = "Controlado";
}

public sealed class SensitivityAreaScenarioRow
{
    public string Area { get; set; } = "General";
    public decimal MaterialBaseUf { get; set; }
    public decimal ManoObraUf { get; set; }
    public decimal TotalVentaBaseUf { get; set; }
    public decimal TotalVentaNuevoUf { get; set; }
    public decimal DeltaVentaUf { get; set; }
    public decimal DeltaVentaPct { get; set; }
}


public enum PriceTraceStatus
{
    OK,
    FaltaPrecio,
    PrecioVencido,
    RevisarProveedor,
    ManualSinRespaldo,
    ImportadoSinValidar
}

public sealed class PriceTraceabilityRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal PrecioUf { get; set; }
    public string Moneda { get; set; } = PresupuestoElectrico.Moneda.UF;
    public decimal UfUsadaClp { get; set; }
    public string Proveedor { get; set; } = "";
    public string Origen { get; set; } = "Lista de precios";
    public string Usuario { get; set; } = "";
    public DateTime FechaPrecio { get; set; } = DateTime.Today;
    public DateTime UltimaActualizacion { get; set; } = DateTime.Now;
    public PriceTraceStatus Estado { get; set; } = PriceTraceStatus.OK;
    public string UsadoEn { get; set; } = "";
    public string Observacion { get; set; } = "";

    public string EstadoTexto => Estado switch
    {
        PriceTraceStatus.OK => "OK",
        PriceTraceStatus.FaltaPrecio => "Falta precio",
        PriceTraceStatus.PrecioVencido => "Precio vencido",
        PriceTraceStatus.RevisarProveedor => "Revisar proveedor",
        PriceTraceStatus.ManualSinRespaldo => "Manual sin respaldo",
        PriceTraceStatus.ImportadoSinValidar => "Importado sin validar",
        _ => "Revisar"
    };
}

public sealed class WorkflowStepStatusRow
{
    public string Step { get; set; } = "";
    public string Status { get; set; } = EstadoWorkflowStep.Pendiente;
    public string Detail { get; set; } = "";
    public bool IsBlocked { get; set; }
    public string NavPage { get; set; } = "";
}


public sealed class CubicacionCellCommentRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ItemId { get; set; } = "";
    public int VisualRow { get; set; }
    public string ColumnKey { get; set; } = "";
    public string Comment { get; set; } = "";
    public string Author { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public bool IsResolved { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string ResolvedBy { get; set; } = "";
}


public sealed class TechnicalValidationRuleRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nombre { get; set; } = "Regla técnica";
    public string Campo { get; set; } = "Descripcion";
    public string Contiene { get; set; } = "";
    public string UnidadEsperada { get; set; } = "";
    public string CodigoMaterialContiene { get; set; } = "";
    public string Severidad { get; set; } = "Advertencia";
    public bool Activa { get; set; } = true;
}

public sealed class RealCostRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ItemId { get; set; } = "";
    public string Concepto { get; set; } = "Costo real";
    public decimal CostoRealUf { get; set; }
    public DateTime Fecha { get; set; } = DateTime.Today;
    public string Origen { get; set; } = "Manual";
    public string Nota { get; set; } = "";
}


public sealed class PartidaWorkflowRow
{
    public string ItemId { get; set; } = "";
    public string Estado { get; set; } = EstadoPartida.Borrador;
    public string Responsable { get; set; } = "";
    public DateTime FechaCambio { get; set; } = DateTime.Now;
    public string Nota { get; set; } = "";
}

public sealed class PartidaChangeTimelineRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ItemId { get; set; } = "";
    public DateTime Fecha { get; set; } = DateTime.Now;
    public string Usuario { get; set; } = "";
    public string Campo { get; set; } = "Costo";
    public string ValorAnterior { get; set; } = "";
    public string ValorNuevo { get; set; } = "";
    public decimal DeltaCostoUf { get; set; }
    public string Origen { get; set; } = "Presupuesto";
}

public sealed class ProactiveAlertRuleRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nombre { get; set; } = "Alerta";
    public string Tipo { get; set; } = "CostoTotalUf"; // CostoTotalUf / PartidasSinApu / VariacionPct / MaterialesSinPrecio
    public decimal Umbral { get; set; } = 0m;
    public bool Activa { get; set; } = true;
    public string Severidad { get; set; } = "Advertencia";
    public string Mensaje { get; set; } = "";
}

public sealed class LaborDaySettingsRow
{
    public decimal HorasPorJornada { get; set; } = 8m;
    public decimal DiasPorSemana { get; set; } = 5m;
    public decimal FactorProductividad { get; set; } = 1m;
    public decimal ValorJornadaUf { get; set; }
    public string CuadrillaDefault { get; set; } = "1 maestro + 1 ayudante";
}

public sealed class ProjectInfoRow
{
    public string Nombre { get; set; } = "Proyecto sin nombre";
    public string Cliente { get; set; } = "Cliente sin nombre";
    public string Ubicacion { get; set; } = "Sin ubicación";
    public string TipoProyecto { get; set; } = "Edificio habitacional";
    public string UsuarioNombre { get; set; } = "";
    public string UsuarioRol { get; set; } = "Usuario";
    public DateTime FechaCreacion { get; set; } = DateTime.Now;
    public DateTime FechaModificacion { get; set; } = DateTime.Now;
    public decimal ValorUfClp { get; set; }
    public string MonedaPresupuesto { get; set; } = "UF";
    public decimal TipoCambioUsdClp { get; set; }
    public DateTime FechaTipoCambio { get; set; } = DateTime.MinValue;
    public bool AutoActualizarIndicadores { get; set; } = true;
    public string EstadoPresupuesto { get; set; } = "Borrador";
    public List<BudgetStatusHistoryRow> HistorialEstados { get; set; } = new();
    public decimal GastosGeneralesPct { get; set; } = 14m;
    public decimal UtilidadPct { get; set; } = 18m;
    // Hist.: configuración central para BudgetEngine.
    // Valores por defecto conservan el comportamiento histórico del proyecto.
    public decimal HerramientasPct { get; set; } = 0m;
    public decimal MermasPct { get; set; } = 0m;
    // Hist.: política profesional de integración Cubicación/APU para BudgetEngine.
    // Valores: CubicacionManda, ApuManda, CubicacionMasApuComplementarios, Manual.
    public string ApuCostingMode { get; set; } = "CubicacionMasApuComplementarios";
    public decimal RiesgoPct { get; set; } = 0m;
    public decimal DescuentoPct { get; set; } = 0m;
    public decimal IvaPct { get; set; } = 19m;
    public bool IncluirIvaEnTotal { get; set; } = false;
    public decimal MetrosCuadrados { get; set; }
    public Dictionary<string, decimal> Variables { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public OfferPdfSettings OfertaPdf { get; set; } = new();
    public List<CubicacionCellCommentRow> CubicacionCellComments { get; set; } = new();
    // Hist.: cache y extensiones profesionales livianas.
    public DateTime LastSQLiteSavedAt { get; set; } = DateTime.MinValue;
    public List<TechnicalValidationRuleRow> TechnicalValidationRules { get; set; } = new();
    public List<RealCostRow> RealCosts { get; set; } = new();
    public List<PartidaWorkflowRow> PartidaWorkflow { get; set; } = new();
    public List<PartidaChangeTimelineRow> PartidaTimeline { get; set; } = new();
    public List<ProactiveAlertRuleRow> ProactiveAlertRules { get; set; } = new();
    // Hist.: estados de pago (certificación de avance físico/financiero).
    public List<EstadoPagoRow> EstadosPago { get; set; } = new();
    public decimal RetencionPctDefault { get; set; } = 5m;
    public LaborDaySettingsRow LaborDaySettings { get; set; } = new();
    public int PriceExpiryWarningDays { get; set; } = 150;
    public int PriceExpiryCriticalDays { get; set; } = 180;
}




public sealed class ChangeOrderHistoryRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string EstadoAnterior { get; set; } = "";
    public string EstadoNuevo { get; set; } = EstadoPartida.Borrador;
    public DateTime Fecha { get; set; } = DateTime.Now;
    public string Usuario { get; set; } = "";
    public string Nota { get; set; } = "";
}

public sealed class ChangeOrderLineRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ItemId { get; set; } = "";
    public string Item { get; set; } = "";
    public string DescripcionPartida { get; set; } = "";
    public string TipoCambio { get; set; } = "Modificación";
    public decimal CantidadBase { get; set; }
    public decimal CantidadNueva { get; set; }
    public decimal CostoBaseUf { get; set; }
    public decimal CostoNuevoUf { get; set; }
    public decimal DeltaCostoUf { get; set; }
    public string Nota { get; set; } = "";
}

public sealed class ChangeOrderRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Numero { get; set; } = "OC-001";
    public string Titulo { get; set; } = "Orden de cambio";
    public string Estado { get; set; } = "Borrador";
    public DateTime FechaCreacion { get; set; } = DateTime.Now;
    public DateTime FechaModificacion { get; set; } = DateTime.Now;
    public string CreadoPor { get; set; } = "";
    public string PresupuestoBaseEstado { get; set; } = "Aprobado";
    public DateTime PresupuestoBaseFecha { get; set; } = DateTime.Now;
    public decimal CostoBaseUf { get; set; }
    public decimal VentaBaseUf { get; set; }
    public decimal GastosGeneralesPct { get; set; }
    public decimal UtilidadPct { get; set; }
    public decimal DeltaCostoUf { get; set; }
    public decimal DeltaGastosGeneralesUf { get; set; }
    public decimal DeltaUtilidadUf { get; set; }
    public decimal DeltaVentaUf { get; set; }
    public string Nota { get; set; } = "";
    public List<ChangeOrderLineRow> Lineas { get; set; } = new();
    public List<ChangeOrderHistoryRow> Historial { get; set; } = new();
}

// Cubicación de servicios comunes por circuitos (C.SC).
// Replica el flujo del Excel "RESUMEN SC": tableros (cuadros de carga) con una fila por
// circuito, columnas calculadas de derivación/distribución y resumen agregado de materiales.
public sealed class CircuitoSCRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int Numero { get; set; } = 1;
    // Alumbrado / Enchufe / Fuerza / "" (sin tipo cuando está Disponible).
    public string Tipo { get; set; } = "Alumbrado";
    // Activo (cubica todo) / Reserva equipada (solo protección) / Disponible (no cubica).
    public string Estado { get; set; } = "Activo";
    public string Descripcion { get; set; } = "";
    public decimal DistanciaTablero { get; set; }
    public decimal LargoCircuito { get; set; }
    public string TipoTuberia { get; set; } = "PVCLH";
    public string SeccionTuberia { get; set; } = "20mm";
    public string ConductorDerivacion { get; set; } = "H07V-U";
    public string SeccionDerivacion { get; set; } = "4mm2";
    public string ConductorDistribucion { get; set; } = "H07V-U";
    public string SeccionDistribucion { get; set; } = "1.5mm2";
    public decimal NumConductores { get; set; } = 3.2m;
    // Sistema eléctrico (Monofásico / Trifásico / Emergencia). Define cuántos conductores
    // y qué merma aplica el circuito; se resuelve desde CubicacionScConfig al elegirlo.
    public string Sistema { get; set; } = "";
    public decimal MermaPct { get; set; } = 0m;
    // Artefactos del circuito (equivalentes a las columnas O–Y del Excel RESUMEN SC).
    // Lista abierta: un circuito puede llevar varios tipos (ej. 3× INT 9/12 + 5× INT 9/15 + 7× INT 9/24).
    public List<ArtefactoSCRow> Artefactos { get; set; } = new();
    public decimal SensoresMovimiento { get; set; }
    public decimal Senaleticas { get; set; }
    public decimal CintaLedMts { get; set; }
    public decimal MontajesAlumbrado { get; set; }
    public decimal Cajas58 { get; set; }
    public decimal Cajas100x100 { get; set; }
    public decimal Cajas100x65 { get; set; } = 1;
    public bool EsActivo => string.Equals(Estado, "Activo", StringComparison.OrdinalIgnoreCase);
    public bool EsReservaEquipada => Estado.StartsWith("Reserva", StringComparison.OrdinalIgnoreCase);
    // Factor de merma del sistema (1 + merma%/100). La merma aplica a los conductores.
    public decimal FactorMerma => 1m + (MermaPct / 100m);
    public decimal LargoDerivacion => EsActivo ? Math.Round(DistanciaTablero * NumConductores * FactorMerma, 2) : 0m;
    public decimal LargoDistribucion => EsActivo ? Math.Round(LargoCircuito * NumConductores * FactorMerma, 2) : 0m;
    public decimal LargoTuberia => EsActivo ? LargoCircuito : 0m;
    public int TotalCajas => (int)Math.Round(Cajas58 + Cajas100x100 + Cajas100x65);
}

public sealed class ArtefactoSCRow
{
    public string Nombre { get; set; } = "";
    public decimal Cantidad { get; set; } = 1;
}

public sealed class CuadroCargaSCRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nombre { get; set; } = "TDA SC";
    public string Descripcion { get; set; } = "";
    public int CircuitosProyectados { get; set; } = 40;
    public List<CircuitoSCRow> Circuitos { get; set; } = new();
}

// Sistema eléctrico: define n° de conductores y merma que aplica un circuito.
public sealed class SistemaSC
{
    public string Nombre { get; set; } = "";
    public decimal NumConductores { get; set; } = 3m;
    public decimal MermaPct { get; set; } = 0m;
}

// Mapeo diámetro de tubería rígida → tubería flexible y metros por caja.
public sealed class FlexibleMapSC
{
    public string Diametro { get; set; } = "";
    public string TipoFlexible { get; set; } = "";
    public decimal MetrosPorCaja { get; set; } = 0.5m;
}

// Parámetros de cubicación C.SC: catálogos y reglas de cálculo, editables por proyecto.
// Reemplaza los arrays fijos en código. Persiste con el proyecto JSON.
public sealed class CubicacionScConfig
{
    public List<string> TiposTuberia { get; set; } = new();
    public List<string> DiametrosTuberia { get; set; } = new();
    public List<string> TiposConductor { get; set; } = new();
    public List<string> SeccionesConductor { get; set; } = new();
    public List<string> TiposCaja { get; set; } = new();
    public List<SistemaSC> Sistemas { get; set; } = new();
    public List<FlexibleMapSC> Flexibles { get; set; } = new();
    public List<string> Artefactos { get; set; } = new();

    public static CubicacionScConfig Default() => new()
    {
        TiposTuberia = new() { "PVC", "EMT", "CAÑERIA", "PVCLH" },
        DiametrosTuberia = new() { "16mm", "20mm", "25mm", "32mm", "40mm", "50mm", "63mm" },
        TiposConductor = new() { "NYA", "H07V-U", "SUPERFLEX", "THHN", "RVK", "XTU", "EVA", "EVANOTOX", "RZ1-K" },
        SeccionesConductor = new() { "1.5mm2", "2.5mm2", "4mm2", "6mm2", "10mm2", "16mm2", "2.08mm2", "3.31mm2", "5.26mm2", "8.37mm2", "13.3mm2", "21.2mm2" },
        TiposCaja = new() { "Caja 5/8", "Caja 100x100", "Caja 100x65" },
        Sistemas = new()
        {
            new SistemaSC { Nombre = "Monofásico", NumConductores = 3m, MermaPct = 5m },
            new SistemaSC { Nombre = "Trifásico", NumConductores = 5m, MermaPct = 8m },
            new SistemaSC { Nombre = "Emergencia", NumConductores = 3m, MermaPct = 10m },
        },
        Flexibles = new()
        {
            new FlexibleMapSC { Diametro = "16mm", TipoFlexible = "TUBERIA FLEXIBLE 16mm", MetrosPorCaja = 0.5m },
            new FlexibleMapSC { Diametro = "20mm", TipoFlexible = "TUBERIA FLEXIBLE 20mm", MetrosPorCaja = 0.5m },
            new FlexibleMapSC { Diametro = "25mm", TipoFlexible = "TUBERIA FLEXIBLE 25mm", MetrosPorCaja = 0.6m },
            new FlexibleMapSC { Diametro = "32mm", TipoFlexible = "TUBERIA FLEXIBLE 32mm", MetrosPorCaja = 0.7m },
        },
        Artefactos = new()
        {
            "INT 9/12", "INT 9/15", "INT 9/24", "INT 9/32",
            "INT 9/12+IDRO", "INT 9/15+IDRO", "INT 9/24+IDRO", "INT 9/32+IDRO",
            "ENCH S10", "ENCH D10", "ENCH T10", "ENCH S16", "ENCH D16", "ENCH T16",
            "ENCH S10+IDRO", "ENCH D10+IDRO", "ENCH T10+IDRO", "ENCH S16+IDRO", "ENCH D16+IDRO", "ENCH T16+IDRO",
            "ENCH MONO", "ENCH TRIFA",
        },
    };
}

public sealed class BudgetVersionData
{
    public ProjectInfoRow Proyecto { get; set; } = new();
    public List<ItemizadoRow> Itemizado { get; set; } = new();
    public List<MaterialRow> Materiales { get; set; } = new();
    public List<CubicacionRow> Cubicacion { get; set; } = new();
    public List<TemplateRow> Plantillas { get; set; } = new();
    public Dictionary<string, string[]> QtyHeadersByItem { get; set; } = new();
    public List<ZonaProyecto> Zonas { get; set; } = new();
    public List<MeasurementLineRow> Mediciones { get; set; } = new();
    public List<CalcCellRow> Calculadora { get; set; } = new();
    public List<ApuRow> Apus { get; set; } = new();
    public List<ChangeOrderRow> OrdenesCambio { get; set; } = new();
}

public sealed class BudgetVersionRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Codigo { get; set; } = "V1";
    public string Nombre { get; set; } = "Versión preliminar";
    public string Estado { get; set; } = "Preliminar";
    public string Nota { get; set; } = "";
    public string CreadoPor { get; set; } = "";
    public DateTime FechaCreacion { get; set; } = DateTime.Now;
    public DateTime FechaModificacion { get; set; } = DateTime.Now;
    public BudgetVersionData Snapshot { get; set; } = new();
}

public sealed class ZonaProyecto
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nombre { get; set; } = "";
    public int Orden { get; set; }
    public bool Activa { get; set; } = true;
}

public sealed class ProjectFileData
{
    public ProjectInfoRow Proyecto { get; set; } = new();
    public List<ItemizadoRow> Itemizado { get; set; } = new();
    public List<MaterialRow> Materiales { get; set; } = new();
    public List<CubicacionRow> Cubicacion { get; set; } = new();
    public List<TemplateRow> Plantillas { get; set; } = new();
    public Dictionary<string, string[]> QtyHeadersByItem { get; set; } = new();
    public List<ZonaProyecto> Zonas { get; set; } = new();
    public List<MeasurementLineRow> Mediciones { get; set; } = new();
    public List<CalcCellRow> Calculadora { get; set; } = new();
    public List<BudgetVersionRow> Versiones { get; set; } = new();
    public List<ApuRow> Apus { get; set; } = new();
    public List<ChangeOrderRow> OrdenesCambio { get; set; } = new();
    // Cubicación de servicios comunes por circuitos (C.SC). Persiste con el proyecto JSON.
    public List<CuadroCargaSCRow> CubicacionSC { get; set; } = new();
    // Parámetros C.SC (catálogos y reglas de cálculo). Default() siembra valores profesionales;
    // los proyectos antiguos sin este campo conservan el default al deserializar.
    public CubicacionScConfig CubicacionScConfig { get; set; } = CubicacionScConfig.Default();
    public string ActiveVersionId { get; set; } = "";
}

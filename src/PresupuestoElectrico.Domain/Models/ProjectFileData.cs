namespace PresupuestoElectrico;

public sealed class BudgetVersionData
{
    public ProjectInfoRow Proyecto { get; set; } = new();
    public List<ItemizadoRow> Itemizado { get; set; } = new();
    public List<MaterialRow> Materiales { get; set; } = new();
    public List<CubicacionRow> Cubicacion { get; set; } = new();
    public List<TemplateRow> Plantillas { get; set; } = new();
    public List<ConjuntoElectricoRow> ConjuntosElectricos { get; set; } = new();
    public List<CubicacionRecursoRow> CubicacionRecursos { get; set; } = new();
    public List<CubicacionZonaCantidadRow> CubicacionZonaCantidades { get; set; } = new();
    public List<CubicacionValorizacionRow> CubicacionValorizaciones { get; set; } = new();
    public List<PartidaApuVinculoRow> PartidaApuVinculos { get; set; } = new();
    public Dictionary<string, string[]> QtyHeadersByItem { get; set; } = new();
    public List<ZonaProyecto> Zonas { get; set; } = new();
    public List<MeasurementLineRow> Mediciones { get; set; } = new();
    public List<CalcCellRow> Calculadora { get; set; } = new();
    public List<ApuRow> Apus { get; set; } = new();
    public List<ChangeOrderRow> OrdenesCambio { get; set; } = new();
    public List<CuadroCargaSCRow> CubicacionSC { get; set; } = new();
    public CubicacionScConfig CubicacionScConfig { get; set; } = CubicacionScConfig.Default();

    public static BudgetVersionData FromProjectFileData(ProjectFileData source)
    {
        source ??= new ProjectFileData();
        ProjectSnapshotIntegrity.Ensure(source);
        return new BudgetVersionData
        {
            Proyecto = source.Proyecto,
            Itemizado = source.Itemizado,
            Materiales = source.Materiales,
            Cubicacion = source.Cubicacion,
            Plantillas = source.Plantillas,
            ConjuntosElectricos = source.ConjuntosElectricos,
            CubicacionRecursos = source.CubicacionRecursos,
            CubicacionZonaCantidades = source.CubicacionZonaCantidades,
            CubicacionValorizaciones = source.CubicacionValorizaciones,
            PartidaApuVinculos = source.PartidaApuVinculos,
            QtyHeadersByItem = source.QtyHeadersByItem,
            Zonas = source.Zonas,
            Mediciones = source.Mediciones,
            Calculadora = source.Calculadora,
            Apus = source.Apus,
            OrdenesCambio = source.OrdenesCambio,
            CubicacionSC = source.CubicacionSC,
            CubicacionScConfig = source.CubicacionScConfig
        };
    }
}

public sealed class BudgetVersionRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Codigo { get; set; } = "V1";
    public string Nombre { get; set; } = "Versión preliminar";
    public string Estado { get; set; } = "Preliminar";
    public string Nota { get; set; } = "";
    public string CreadoPor { get; set; } = "";
    public DateTime FechaCreacion { get; set; } = AppClock.Now;
    public DateTime FechaModificacion { get; set; } = AppClock.Now;
    public decimal MontoVentaUf { get; set; }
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
    public List<ConjuntoElectricoRow> ConjuntosElectricos { get; set; } = new();
    public List<CubicacionRecursoRow> CubicacionRecursos { get; set; } = new();
    public List<CubicacionZonaCantidadRow> CubicacionZonaCantidades { get; set; } = new();
    public List<CubicacionValorizacionRow> CubicacionValorizaciones { get; set; } = new();
    public List<PartidaApuVinculoRow> PartidaApuVinculos { get; set; } = new();
    public Dictionary<string, string[]> QtyHeadersByItem { get; set; } = new();
    public List<ZonaProyecto> Zonas { get; set; } = new();
    public List<MeasurementLineRow> Mediciones { get; set; } = new();
    public List<CalcCellRow> Calculadora { get; set; } = new();
    public List<BudgetVersionRow> Versiones { get; set; } = new();
    public List<ApuRow> Apus { get; set; } = new();
    public List<ChangeOrderRow> OrdenesCambio { get; set; } = new();
    public List<CuadroCargaSCRow> CubicacionSC { get; set; } = new();
    public CubicacionScConfig CubicacionScConfig { get; set; } = CubicacionScConfig.Default();
    public string ActiveVersionId { get; set; } = "";
}

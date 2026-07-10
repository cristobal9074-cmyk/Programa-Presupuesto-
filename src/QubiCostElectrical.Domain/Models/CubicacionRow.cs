namespace QubiCostElectrical;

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
    public string[] QtyExpressions { get; set; } = Array.Empty<string>();
    public string TotalExpression { get; set; } = "";
    public decimal MermaPctOverride { get; set; } = -1m;
    public decimal HerramientasPctOverride { get; set; } = -1m;
    public decimal RedondeoMultiplo { get; set; } = 0m;
    public string RedondeoModo { get; set; } = ModoRedondeo.Ninguno;
    // Nota interna del recurso — solo para revisión del equipo, nunca se exporta a la oferta
    // (a diferencia de ItemizadoRow.Observaciones, que sí viaja al Resumen/oferta).
    public string NotaInterna { get; set; } = "";
    public decimal UfUnit => MatUf + MoUf;
    public decimal UfTotal => Cantidad * UfUnit;
}

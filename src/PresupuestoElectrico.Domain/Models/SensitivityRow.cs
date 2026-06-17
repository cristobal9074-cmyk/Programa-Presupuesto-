namespace PresupuestoElectrico;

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

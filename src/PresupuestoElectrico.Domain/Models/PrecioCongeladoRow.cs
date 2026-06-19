namespace PresupuestoElectrico;

/// <summary>
/// Snapshot del precio usado en un presupuesto cuando se congela la política de precios.
/// </summary>
public sealed class PrecioCongeladoRow
{
    public decimal MatUf { get; set; }
    public decimal MoUf { get; set; }
    public string Proveedor { get; set; } = "";
    public DateTime FechaPrecio { get; set; } = DateTime.Today;
    public string MonedaPrecio { get; set; } = Moneda.UF;
    public decimal UfUsadaClp { get; set; }
    public decimal TipoCambioUsdClp { get; set; }
    public DateTime CongeladoEn { get; set; } = DateTime.Now;
}

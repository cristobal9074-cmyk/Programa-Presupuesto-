using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

/// <summary>
/// Hist.: estado de pago (certificación de avance de obra).
/// Cada estado certifica el avance acumulado por partida a una fecha de corte,
/// calcula el monto del período (acumulado actual - acumulado anterior),
/// aplica retención contractual y deja trazabilidad para facturación.
/// </summary>
[System.Obsolete("Datos legacy. Estados de pago fue retirado del producto estable.")]
public sealed class EstadoPagoRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int Numero { get; set; } = 1;
    public string Glosa { get; set; } = "";
    public DateTime FechaCorte { get; set; } = DateTime.Today;
    public DateTime FechaCreacion { get; set; } = DateTime.Now;
    public string Estado { get; set; } = "Borrador"; // Borrador / Presentado / Aprobado / Facturado / Pagado
    public string CreadoPor { get; set; } = "";
    public decimal RetencionPct { get; set; } = 5m;
    public List<EstadoPagoLineaRow> Lineas { get; set; } = new();

    public decimal MontoAvancePeriodoUf => Lineas.Sum(l => l.MontoPeriodoUf);
    public decimal MontoAcumuladoUf => Lineas.Sum(l => l.MontoAcumuladoUf);
    public decimal RetencionPeriodoUf => Math.Round(MontoAvancePeriodoUf * RetencionPct / 100m, 4);
    public decimal MontoAPagarUf => MontoAvancePeriodoUf - RetencionPeriodoUf;
}

public sealed class EstadoPagoLineaRow
{
    public string ItemId { get; set; } = "";
    public string ItemCodigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public decimal MontoContratoUf { get; set; }
    /// <summary>% acumulado certificado en el estado de pago anterior (0-100).</summary>
    public decimal AvanceAnteriorPct { get; set; }
    /// <summary>% acumulado certificado en este estado de pago (0-100).</summary>
    public decimal AvanceActualPct { get; set; }

    public decimal AvancePeriodoPct => Math.Max(0m, AvanceActualPct - AvanceAnteriorPct);
    public decimal MontoAcumuladoUf => Math.Round(MontoContratoUf * AvanceActualPct / 100m, 4);
    public decimal MontoAnteriorUf => Math.Round(MontoContratoUf * AvanceAnteriorPct / 100m, 4);
    public decimal MontoPeriodoUf => MontoAcumuladoUf - MontoAnteriorUf;
}

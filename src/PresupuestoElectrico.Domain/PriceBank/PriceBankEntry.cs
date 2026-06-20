using System;

namespace PresupuestoElectrico;

/// <summary>
/// Entrada del banco de precios central, reutilizable entre proyectos (equivalente al
/// "cuadro de precios" / banco de Presto y Arquímedes). Es un material deduplicado por
/// código con su mejor precio conocido y trazabilidad de origen.
/// </summary>
public sealed class PriceBankEntry
{
    /// <summary>Código normalizado (clave única en el banco).</summary>
    public string Codigo { get; set; } = "";

    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    public string Categoria { get; set; } = "";

    public decimal MatUf { get; set; }
    public decimal MoUf { get; set; }

    public string MonedaPrecio { get; set; } = "UF";
    public string Proveedor { get; set; } = "";
    public string Marca { get; set; } = "";

    /// <summary>Fecha del precio (no del registro). Define qué precio es "más nuevo".</summary>
    public DateTime FechaPrecio { get; set; } = DateTime.Today;

    public string OrigenPrecio { get; set; } = "Banco de precios";

    /// <summary>Proyecto que aportó por última vez este precio (para auditar la fuente).</summary>
    public string ProyectoOrigen { get; set; } = "";

    /// <summary>Marca de tiempo del último upsert en el banco (metadato de persistencia).</summary>
    public DateTime ActualizadoEn { get; set; } = AppClock.Now;

    public PriceBankEntry Clone() => (PriceBankEntry)MemberwiseClone();
}

/// <summary>
/// Describe un cambio de precio que el banco propone aplicar a un material de proyecto.
/// </summary>
public sealed record PriceBankPriceUpdate(
    string Codigo,
    string Descripcion,
    decimal MatUfAnterior,
    decimal MoUfAnterior,
    decimal MatUfNuevo,
    decimal MoUfNuevo,
    DateTime FechaPrecioAnterior,
    DateTime FechaPrecioNuevo,
    string ProveedorAnterior,
    string ProveedorNuevo,
    string MonedaAnterior,
    string MonedaNueva,
    decimal UfUsadaClpAnterior,
    decimal UfUsadaClpNuevo);

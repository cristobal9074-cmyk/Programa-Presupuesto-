namespace PresupuestoElectrico;

public sealed record CompraMaterialViewModel(
    string Codigo,
    string Descripcion,
    string Unidad,
    string Categoria,
    decimal CantidadNeta,
    decimal ToleranciaPct,
    decimal CantidadCompra,
    decimal MatUfUnitario,
    decimal TotalNetoUf,
    decimal TotalCompraUf,
    int Lineas);

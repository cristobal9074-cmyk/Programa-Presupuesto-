namespace PresupuestoElectrico;

public sealed class ItemizadoRow
{
    public string Id { get; set; } = "";
    public string Item { get; set; } = "";
    public string WBSCode { get; set; } = "";
    public string ParentId { get; set; } = "";
    public int NivelJerarquico { get; set; }
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = Unidades.GL;
    public decimal Cantidad { get; set; } = 1;
    public bool EsTitulo { get; set; }
    public bool ExcluidoCubicacion { get; set; }
    public string Observaciones { get; set; } = "";
}

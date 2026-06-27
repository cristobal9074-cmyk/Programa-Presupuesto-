namespace QubiCostElectrical;

public static class CodeHelper
{
    public static string Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "";
        var trimmed = code.Trim().ToUpperInvariant();
        while (trimmed.Contains("  ")) trimmed = trimmed.Replace("  ", " ");
        return trimmed;
    }

    public static bool Match(string? a, string? b) => Normalize(a) == Normalize(b);
}

public sealed class MaterialRow
{
    public string Codigo { get; set; } = "";
    public string CodigoNormalizado => CodeHelper.Normalize(Codigo);
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Subcategoria { get; set; } = "";
    public string Subcategoria2 { get; set; } = "";
    public string TipoInstalacion { get; set; } = "";
    public string EspecificacionTecnica { get; set; } = "";
    public decimal MatUf { get; set; }
    public decimal MoUf { get; set; }
    public string MonedaPrecio { get; set; } = Moneda.UF;
    public decimal UfUsadaClp { get; set; }
    public string Proveedor { get; set; } = "";
    public string Marca { get; set; } = "";
    public string EquivalenciaKey { get; set; } = "";
    public string OrigenPrecio { get; set; } = "Lista de precios";
    public DateTime FechaPrecio { get; set; } = DateTime.Today;
    [System.Text.Json.Serialization.JsonIgnore]
    public int PrecioAntiguedadDias => FechaPrecio == default ? 0 : Math.Max(0, (DateTime.Today - FechaPrecio.Date).Days);
    public string UsuarioPrecio { get; set; } = "";
    public DateTime UltimaActualizacionPrecio { get; set; } = AppClock.Now;
    public string EstadoPrecio { get; set; } = EstadoRecurso.OK;
    public PrecioCongeladoRow? PrecioCongelado { get; set; }
}

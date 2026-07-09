namespace QubiCostElectrical;

public sealed class CircuitoSCRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int Numero { get; set; } = 1;
    // "Tipo" clasifica el USO del circuito, abreviado para el pill de la grilla: A=Alumbrado,
    // E=Enchufe, CL=Clima, C=Computación, F=Fuerza. Debe calzar con RefreshCatalogCollections
    // (CubicacionScViewModel) y los DataTrigger de SistemaChipBorder/Text (CubicacionScView.xaml).
    public string Tipo { get; set; } = "A";
    public string Estado { get; set; } = "Activo";
    public string Descripcion { get; set; } = "";
    // Ubicación libre: piso individual (ej: "1") o rango (ej: "-1 al 12"). Permite
    // filtrar circuitos por piso en la vista de cubicación SC.
    public string Ubicacion { get; set; } = "";

    public decimal DistanciaTablero { get; set; }
    public decimal LargoCircuito { get; set; }
    // Recorrido: por defecto se canaliza en tubería; si es por bandeja, TipoTuberia/
    // SeccionTuberia no aplican y se usan TipoBandeja/AnchoBandeja en su lugar.
    public string TipoRecorrido { get; set; } = "Tubería";
    public string TipoTuberia { get; set; } = "PVCLH";
    public string SeccionTuberia { get; set; } = "20mm";
    public string TipoBandeja { get; set; } = "";
    public decimal AnchoBandeja { get; set; }
    public string ConductorDerivacion { get; set; } = "H07V-U";
    public string SeccionDerivacion { get; set; } = "4mm2";
    public string ConductorDistribucion { get; set; } = "H07V-U";
    public string SeccionDistribucion { get; set; } = "1.5mm2";
    public decimal NumConductores { get; set; } = 3.2m;
    // "Sistema" es la FASE de alimentación (Monofásico/Trifásico): ver
    // CubicacionScConfig.Sistemas y CubicacionSCEngine.ApplySistema, que ya usa este campo
    // para derivar NumConductores/MermaPct automáticamente al elegir la fase.
    public string Sistema { get; set; } = "M";
    public decimal MermaPct { get; set; } = 0m;
    public List<ArtefactoSCRow> Artefactos { get; set; } = new();
    public decimal SensoresMovimiento { get; set; }
    public decimal Senaleticas { get; set; }
    public decimal CintaLedMts { get; set; }
    public decimal MontajesAlumbrado { get; set; }
    public decimal Cajas58 { get; set; }
    public decimal Cajas100x100 { get; set; }
    public decimal Cajas100x65 { get; set; } = 1;
    public bool EsPorBandeja => string.Equals(TipoRecorrido, "Bandeja", StringComparison.OrdinalIgnoreCase);
    public bool EsActivo => string.Equals(Estado, "Activo", StringComparison.OrdinalIgnoreCase);
    public bool EsReservaEquipada => Estado.StartsWith("Reserva", StringComparison.OrdinalIgnoreCase);
    public decimal FactorMerma => 1m + (MermaPct / 100m);
    public decimal LargoDerivacion => EsActivo ? Math.Round(DistanciaTablero * NumConductores * FactorMerma, 2) : 0m;
    public decimal LargoDistribucion => EsActivo ? Math.Round(LargoCircuito * NumConductores * FactorMerma, 2) : 0m;
    public decimal LargoTuberia => EsActivo && !EsPorBandeja ? LargoCircuito : 0m;
    public decimal LargoBandeja => EsActivo && EsPorBandeja ? LargoCircuito : 0m;
    public int TotalCajas => (int)Math.Round(Cajas58 + Cajas100x100 + Cajas100x65);
}

public sealed class ArtefactoSCRow
{
    public string Nombre { get; set; } = "";
    // Categoría solo para agrupar la vista (Luminaria, Enchufe, Interruptor, Caja,
    // Señalética, Sensor, Cinta LED, Montaje, Otro) — no lleva precio: C.SC cuantifica,
    // el costeo se hace aparte (APU) como hasta ahora.
    public string Categoria { get; set; } = "Otro";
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

public sealed class SistemaSC
{
    public string Nombre { get; set; } = "";
    public decimal NumConductores { get; set; } = 3m;
    public decimal MermaPct { get; set; } = 0m;
}

public sealed class FlexibleMapSC
{
    public string Diametro { get; set; } = "";
    public string TipoFlexible { get; set; } = "";
    public decimal MetrosPorCaja { get; set; } = 0.5m;
}

// Catálogo interno de artefactos: el usuario elige de esta lista al agregar un artefacto a
// un circuito, y puede crear uno nuevo al vuelo si no está (mismo patrón que el catálogo de
// materiales en Cubicación). Solo nombre + categoría, sin precio: C.SC cuantifica, no costea.
public sealed class ArtefactoCatalogoItem
{
    public string Nombre { get; set; } = "";
    public string Categoria { get; set; } = "Otro";
}

public sealed class CubicacionScConfig
{
    public List<string> Tipos { get; set; } = new();
    public List<string> TiposRecorrido { get; set; } = new();
    public List<string> TiposBandeja { get; set; } = new();
    public List<string> TiposTuberia { get; set; } = new();
    public List<string> DiametrosTuberia { get; set; } = new();
    public List<string> TiposConductor { get; set; } = new();
    public List<string> SeccionesConductor { get; set; } = new();
    public List<string> TiposCaja { get; set; } = new();
    public List<SistemaSC> Sistemas { get; set; } = new();
    public List<FlexibleMapSC> Flexibles { get; set; } = new();
    public List<ArtefactoCatalogoItem> Artefactos { get; set; } = new();

    public static CubicacionScConfig Default() => new()
    {
        Tipos = new() { "Alumbrado", "Enchufe", "Clima", "Computación", "Emergencia" },
        TiposRecorrido = new() { "Tubería", "Bandeja" },
        TiposBandeja = new() { "Bandeja perforada", "Bandeja tipo escalerilla", "Bandeja lisa" },
        TiposTuberia = new() { "PVC", "EMT", "CAÑERIA", "PVCLH" },
        DiametrosTuberia = new() { "16mm", "20mm", "25mm", "32mm", "40mm", "50mm", "63mm" },
        TiposConductor = new() { "NYA", "H07V-U", "SUPERFLEX", "THHN", "RVK", "XTU", "EVA", "EVANOTOX", "RZ1-K" },
        SeccionesConductor = new() { "1.5mm2", "2.5mm2", "4mm2", "6mm2", "10mm2", "16mm2", "2.08mm2", "3.31mm2", "5.26mm2", "8.37mm2", "13.3mm2", "21.2mm2" },
        TiposCaja = new() { "Caja 5/8", "Caja 100x100", "Caja 100x65" },
        // Nombre abreviado (M/T/EM) para calzar con CubicacionScViewModel.Fases (el combo real
        // que ve el usuario) y los DataTrigger de FaseChipBorder/Text en CubicacionScView.xaml —
        // antes decían "Monofásico"/"Trifásico" y CubicacionSCEngine.ApplySistema nunca
        // encontraba coincidencia al elegir desde el combo abreviado, dejando NumConductores/
        // MermaPct sin aplicar en silencio.
        Sistemas = new()
        {
            new SistemaSC { Nombre = "M", NumConductores = 3m, MermaPct = 5m },
            new SistemaSC { Nombre = "T", NumConductores = 5m, MermaPct = 8m },
            new SistemaSC { Nombre = "EM", NumConductores = 3m, MermaPct = 5m },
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
            new ArtefactoCatalogoItem { Nombre = "INT 9/12", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "INT 9/15", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "INT 9/24", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "INT 9/32", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "INT 9/12+IDRO", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "INT 9/15+IDRO", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "INT 9/24+IDRO", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "INT 9/32+IDRO", Categoria = "Interruptor" },
            new ArtefactoCatalogoItem { Nombre = "ENCH S10", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH D10", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH T10", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH S16", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH D16", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH T16", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH S10+IDRO", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH D10+IDRO", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH T10+IDRO", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH S16+IDRO", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH D16+IDRO", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH T16+IDRO", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH MONO", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "ENCH TRIFA", Categoria = "Enchufe" },
            new ArtefactoCatalogoItem { Nombre = "Downlight LED 12W", Categoria = "Luminaria" },
            new ArtefactoCatalogoItem { Nombre = "Cinta LED perimetral", Categoria = "Luminaria" },
            new ArtefactoCatalogoItem { Nombre = "Señalética de salida", Categoria = "Señalética" },
            new ArtefactoCatalogoItem { Nombre = "Sensor de movimiento", Categoria = "Sensor" },
            new ArtefactoCatalogoItem { Nombre = "Montaje luminaria", Categoria = "Montaje" },
        },
    };
}

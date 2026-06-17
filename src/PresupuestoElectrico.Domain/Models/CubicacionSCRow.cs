namespace PresupuestoElectrico;

public sealed class CircuitoSCRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int Numero { get; set; } = 1;
    public string Tipo { get; set; } = "Alumbrado";
    public string Estado { get; set; } = "Activo";
    public string Descripcion { get; set; } = "";
    public decimal DistanciaTablero { get; set; }
    public decimal LargoCircuito { get; set; }
    public string TipoTuberia { get; set; } = "PVCLH";
    public string SeccionTuberia { get; set; } = "20mm";
    public string ConductorDerivacion { get; set; } = "H07V-U";
    public string SeccionDerivacion { get; set; } = "4mm2";
    public string ConductorDistribucion { get; set; } = "H07V-U";
    public string SeccionDistribucion { get; set; } = "1.5mm2";
    public decimal NumConductores { get; set; } = 3.2m;
    public string Sistema { get; set; } = "";
    public decimal MermaPct { get; set; } = 0m;
    public List<ArtefactoSCRow> Artefactos { get; set; } = new();
    public decimal SensoresMovimiento { get; set; }
    public decimal Senaleticas { get; set; }
    public decimal CintaLedMts { get; set; }
    public decimal MontajesAlumbrado { get; set; }
    public decimal Cajas58 { get; set; }
    public decimal Cajas100x100 { get; set; }
    public decimal Cajas100x65 { get; set; } = 1;
    public bool EsActivo => string.Equals(Estado, "Activo", StringComparison.OrdinalIgnoreCase);
    public bool EsReservaEquipada => Estado.StartsWith("Reserva", StringComparison.OrdinalIgnoreCase);
    public decimal FactorMerma => 1m + (MermaPct / 100m);
    public decimal LargoDerivacion => EsActivo ? Math.Round(DistanciaTablero * NumConductores * FactorMerma, 2) : 0m;
    public decimal LargoDistribucion => EsActivo ? Math.Round(LargoCircuito * NumConductores * FactorMerma, 2) : 0m;
    public decimal LargoTuberia => EsActivo ? LargoCircuito : 0m;
    public int TotalCajas => (int)Math.Round(Cajas58 + Cajas100x100 + Cajas100x65);
}

public sealed class ArtefactoSCRow
{
    public string Nombre { get; set; } = "";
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

public sealed class CubicacionScConfig
{
    public List<string> TiposTuberia { get; set; } = new();
    public List<string> DiametrosTuberia { get; set; } = new();
    public List<string> TiposConductor { get; set; } = new();
    public List<string> SeccionesConductor { get; set; } = new();
    public List<string> TiposCaja { get; set; } = new();
    public List<SistemaSC> Sistemas { get; set; } = new();
    public List<FlexibleMapSC> Flexibles { get; set; } = new();
    public List<string> Artefactos { get; set; } = new();

    public static CubicacionScConfig Default() => new()
    {
        TiposTuberia = new() { "PVC", "EMT", "CAÑERIA", "PVCLH" },
        DiametrosTuberia = new() { "16mm", "20mm", "25mm", "32mm", "40mm", "50mm", "63mm" },
        TiposConductor = new() { "NYA", "H07V-U", "SUPERFLEX", "THHN", "RVK", "XTU", "EVA", "EVANOTOX", "RZ1-K" },
        SeccionesConductor = new() { "1.5mm2", "2.5mm2", "4mm2", "6mm2", "10mm2", "16mm2", "2.08mm2", "3.31mm2", "5.26mm2", "8.37mm2", "13.3mm2", "21.2mm2" },
        TiposCaja = new() { "Caja 5/8", "Caja 100x100", "Caja 100x65" },
        Sistemas = new()
        {
            new SistemaSC { Nombre = "Monofásico", NumConductores = 3m, MermaPct = 5m },
            new SistemaSC { Nombre = "Trifásico", NumConductores = 5m, MermaPct = 8m },
            new SistemaSC { Nombre = "Emergencia", NumConductores = 3m, MermaPct = 10m },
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
            "INT 9/12", "INT 9/15", "INT 9/24", "INT 9/32",
            "INT 9/12+IDRO", "INT 9/15+IDRO", "INT 9/24+IDRO", "INT 9/32+IDRO",
            "ENCH S10", "ENCH D10", "ENCH T10", "ENCH S16", "ENCH D16", "ENCH T16",
            "ENCH S10+IDRO", "ENCH D10+IDRO", "ENCH T10+IDRO", "ENCH S16+IDRO", "ENCH D16+IDRO", "ENCH T16+IDRO",
            "ENCH MONO", "ENCH TRIFA",
        },
    };
}

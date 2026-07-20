using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.CubicacionSc;

public sealed class ArtefactoScRowVm : ViewModelBase
{
    internal ArtefactoSCRow Source { get; }

    public ArtefactoScRowVm(ArtefactoSCRow row) => Source = row;

    public string Nombre
    {
        get => Source.Nombre;
        set { Source.Nombre = value; OnPropertyChanged(); }
    }

    public string Categoria
    {
        get => Source.Categoria;
        set { Source.Categoria = value; OnPropertyChanged(); }
    }

    public decimal Cantidad
    {
        get => Source.Cantidad;
        set { Source.Cantidad = value; OnPropertyChanged(); }
    }
}

// Fila de una zona del proyecto dentro del flyout de pisos: sin checkbox, la zona queda
// "activa" apenas se le escribe un largo mayor a 0 (ver CircuitoScRowVm.ZonaPisos).
public sealed class ZonaPisoQuickItem : ViewModelBase
{
    public string ZonaId { get; init; } = "";
    public string Nombre { get; init; } = "";
    // Avisa a la fila del circuito para refrescar el total en vivo del flyout (footer).
    public Action? OnChanged { get; set; }

    // Los TextBox del flyout se bindean a estos dos strings (no a MetrosBandeja/MetrosTuberia
    // directo): un binding TwoWay decimal con UpdateSourceTrigger=PropertyChanged reformatea el
    // texto en cada tecla (ToString del decimal) y WPF reempuja ese texto al control, saltando
    // el cursor al final — se sentía "lento"/con tirones al escribir rápido. Con string no hay
    // conversión de tipo de por medio: la tecla entra, el texto queda tal cual, cero reformateo.
    private string bandText = "";
    private string pvcText = "";
    public string BandText { get => bandText; set { bandText = value; OnPropertyChanged(); OnPropertyChanged(nameof(MetrosBandeja)); OnPropertyChanged(nameof(EsActiva)); OnChanged?.Invoke(); } }
    public string PvcText { get => pvcText; set { pvcText = value; OnPropertyChanged(); OnPropertyChanged(nameof(MetrosTuberia)); OnPropertyChanged(nameof(EsActiva)); OnChanged?.Invoke(); } }

    public decimal MetrosBandeja
    {
        get => decimal.TryParse(bandText, out var v) ? v : 0m;
        set => BandText = value == 0m ? "" : value.ToString("0.##");
    }
    public decimal MetrosTuberia
    {
        get => decimal.TryParse(pvcText, out var v) ? v : 0m;
        set => PvcText = value == 0m ? "" : value.ToString("0.##");
    }
    public bool EsActiva => MetrosBandeja > 0m || MetrosTuberia > 0m;
}

public sealed class CircuitoScRowVm : ViewModelBase
{
    internal CircuitoSCRow Source { get; }
    private readonly CubicacionScConfig config;
    private readonly Action? onEstadoChanged;
    private readonly Action? onPisosChanged;
    private readonly IReadOnlyList<ZonaProyecto> zonas;

    public CircuitoScRowVm(CircuitoSCRow row, CubicacionScConfig config, IReadOnlyList<ZonaProyecto> zonas, Action? onEstadoChanged = null, Action? onPisosChanged = null)
    {
        Source = row;
        this.config = config;
        this.zonas = zonas;
        this.onEstadoChanged = onEstadoChanged;
        this.onPisosChanged = onPisosChanged;
        // Sincroniza N° de conductores y merma con la alim/fase actual desde el catálogo, para que
        // los totales SIEMPRE se multipliquen por lo que corresponde a esa alim (×3/×4/×5 según el
        // catálogo) y por su merma, en vez de quedarse en el valor por defecto del modelo (3,2).
        // Solo tiene efecto si la alim existe en el catálogo; si no, deja los valores tal cual.
        if (config.Sistemas.Any(s => string.Equals(s.Nombre, row.Sistema, StringComparison.OrdinalIgnoreCase)))
            CubicacionSCEngine.ApplySistema(row, row.Sistema, config);
        Artefactos = new ObservableCollection<ArtefactoScRowVm>(row.Artefactos.Select(a => new ArtefactoScRowVm(a)));
    }

    private CircuitoSCRow row => Source;

    public string Id => row.Id;

    public int Numero
    {
        get => row.Numero;
        set { row.Numero = value; OnPropertyChanged(); }
    }

    // "Tipo" = sistema de uso (A=Alumbrado, E=Enchufe, CL=Clima, C=Computación, F=Fuerza).
    // Edición por texto libre en la grilla (ver CubicacionScView.xaml): escribir "e" + Tab
    // normaliza a "E" sin necesitar abrir un combo, para cargar varios circuitos rápido a
    // pura tecla. Si lo tecleado no calza con ningún código válido, se descarta y la celda
    // vuelve a mostrar el valor anterior (OnPropertyChanged fuerza el refresco visual).
    private static readonly string[] TiposValidos = { "A", "E", "CL", "C", "F" };

    public string Tipo
    {
        get => row.Tipo;
        set
        {
            var normalizado = NormalizeCode(value, TiposValidos);
            if (normalizado != null && !string.Equals(row.Tipo, normalizado, StringComparison.Ordinal))
                row.Tipo = normalizado;
            OnPropertyChanged();
        }
    }

    private static string? NormalizeCode(string? input, IReadOnlyList<string> validCodes)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var trimmed = input.Trim();
        return validCodes.FirstOrDefault(c => string.Equals(c, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public string Descripcion
    {
        get => row.Descripcion;
        set { row.Descripcion = value; OnPropertyChanged(); }
    }

    // Ubicación / pisos del circuito: texto libre para un solo piso (ej: "1", "-2", "Azotea"),
    // editable directo en la celda de la grilla. Si el circuito pasa por varias zonas del
    // proyecto (ZonaPisos, elegidas en el flyout de la esquina), este texto pasa a ser un
    // resumen de solo lectura con los nombres de esas zonas — ver TienePisos/IsReadOnly abajo.
    public string Ubicacion
    {
        get => row.TienePisos
            ? string.Join(", ", row.PisosTramos.Select(t => string.IsNullOrWhiteSpace(t.ZonaNombre) ? "Sin zona" : t.ZonaNombre).Distinct())
            : row.Ubicacion;
        set
        {
            if (row.TienePisos) return; // de solo lectura mientras tenga varias zonas activas
            row.Ubicacion = value ?? "";
            TryParseUbicacionRange(row.Ubicacion);
            OnPropertyChanged();
        }
    }

    private void TryParseUbicacionRange(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || zonas == null) return;

        var sortedZonas = zonas.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        if (sortedZonas.Count == 0) return;

        var parts = value.Split(new[] { " al ", " a ", " hasta ", "-" }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2)
        {
            string startTerm = parts[0].Trim();
            string endTerm = parts[1].Trim();

            int startIdx = FindZoneIndex(startTerm, sortedZonas);
            int endIdx = FindZoneIndex(endTerm, sortedZonas);

            if (startIdx >= 0 && endIdx >= 0)
            {
                int min = Math.Min(startIdx, endIdx);
                int max = Math.Max(startIdx, endIdx);

                row.PisosTramos.Clear();
                for (int i = min; i <= max; i++)
                {
                    var z = sortedZonas[i];
                    row.PisosTramos.Add(new CircuitoPisoTramo
                    {
                        ZonaId = z.Id,
                        ZonaNombre = z.Nombre,
                        MetrosBandeja = 0,
                        MetrosTuberia = 0
                    });
                }

                onPisosChanged?.Invoke();
            }
        }
    }

    private int FindZoneIndex(string term, IReadOnlyList<ZonaProyecto> sortedZonas)
    {
        term = term.Trim().ToLowerInvariant();

        for (int i = 0; i < sortedZonas.Count; i++)
        {
            if (string.Equals(sortedZonas[i].Nombre, term, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        bool termIsBasement = IsBasement(term);
        bool termIsFloor = IsFloor(term);
        string termNum = ExtractDigits(term);

        for (int i = 0; i < sortedZonas.Count; i++)
        {
            string name = sortedZonas[i].Nombre.ToLowerInvariant();
            
            string normTerm = NormalizeAlphanumeric(term);
            string normName = NormalizeAlphanumeric(name);
            if (normName.Contains(normTerm) || normTerm.Contains(normName))
                return i;

            if (!string.IsNullOrEmpty(termNum))
            {
                bool nameIsBasement = IsBasement(name);
                bool nameIsFloor = IsFloor(name);
                string nameNum = ExtractDigits(name);

                if (termNum == nameNum)
                {
                    if (termIsBasement && nameIsBasement) return i;
                    if (termIsFloor && nameIsFloor) return i;
                }
            }
        }

        return -1;
    }

    private bool IsBasement(string s)
    {
        if (s.Contains("sub")) return true;
        if (s.StartsWith("s"))
        {
            string digits = ExtractDigits(s);
            if (!string.IsNullOrEmpty(digits)) return true;
        }
        return false;
    }

    private bool IsFloor(string s)
    {
        if (s.Contains("piso") || s.Contains("nivel")) return true;
        if (s.StartsWith("p"))
        {
            string digits = ExtractDigits(s);
            if (!string.IsNullOrEmpty(digits)) return true;
        }
        return false;
    }

    private string ExtractDigits(string s)
    {
        return new string(s.Where(char.IsDigit).ToArray());
    }

    private string NormalizeAlphanumeric(string s)
    {
        return new string(s.Where(char.IsLetterOrDigit).ToArray());
    }

    public bool TienePisos => row.TienePisos;

    // Zonas del flyout de la esquina (columna Ubicación / Pisos): se rellenan justo antes de
    // abrir el flyout (PopulateZonaPisos) con las zonas activas del proyecto en su orden, y se
    // confirman al cerrarlo (CommitZonaPisos). Sin checkbox: una zona queda activa apenas se le
    // escribe un largo > 0.
    public ObservableCollection<ZonaPisoQuickItem> ZonaPisos { get; } = new();

    private bool pisosPopupOpen;
    public bool PisosPopupOpen { get => pisosPopupOpen; set { pisosPopupOpen = value; OnPropertyChanged(); } }

    public void PopulateZonaPisos(IReadOnlyList<ZonaProyecto> zonasProyecto)
    {
        var existentes = row.PisosTramos.ToDictionary(t => t.ZonaId, StringComparer.Ordinal);
        ZonaPisos.Clear();
        foreach (var z in zonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden))
        {
            existentes.TryGetValue(z.Id, out var tramo);
            var item = new ZonaPisoQuickItem { ZonaId = z.Id, Nombre = z.Nombre };
            item.OnChanged = () => OnPropertyChanged(nameof(ZonaPisosTotal));
            item.MetrosBandeja = tramo?.MetrosBandeja ?? 0m;
            item.MetrosTuberia = tramo?.MetrosTuberia ?? 0m;
            ZonaPisos.Add(item);
        }
        OnPropertyChanged(nameof(ZonaPisosTotal));
    }

    // Total en vivo (m) mostrado en el footer del flyout, sumando todos los tramos de zona.
    public decimal ZonaPisosTotal => ZonaPisos.Sum(z => z.MetrosBandeja + z.MetrosTuberia);

    public void CommitZonaPisos()
    {
        var activas = ZonaPisos.Where(z => z.EsActiva).ToList();
        row.PisosTramos = activas
            .Select(z => new CircuitoPisoTramo { ZonaId = z.ZonaId, ZonaNombre = z.Nombre, MetrosBandeja = z.MetrosBandeja, MetrosTuberia = z.MetrosTuberia })
            .ToList();
        // Sin zonas activas: si antes tenía zonas, vuelve a modo texto libre (vacío, para que el
        // usuario escriba a mano de nuevo). Si nunca tuvo, no toca el texto que haya escrito.
        NotifyPisosChanged();
        onPisosChanged?.Invoke();
    }

    // Tras confirmar el flyout de zonas: refresca ubicación (resumen/editable) y todos los totales.
    public void NotifyPisosChanged()
    {
        OnPropertyChanged(nameof(Ubicacion));
        OnPropertyChanged(nameof(TienePisos));
        OnPropertyChanged(nameof(LargoBandeja));
        OnPropertyChanged(nameof(LargoTuberia));
        OnPropertyChanged(nameof(LargoDistribucion));
        OnPropertyChanged(nameof(LargoDerivacion));
        OnPropertyChanged(nameof(TmfCantidad));
        OnPropertyChanged(nameof(TmfMedida));
    }


    public string Estado
    {
        get => row.Estado;
        set { row.Estado = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDerivacion)); OnPropertyChanged(nameof(LargoDistribucion)); onEstadoChanged?.Invoke(); }
    }

    public decimal DistanciaTablero
    {
        get => row.DistanciaTablero;
        set { row.DistanciaTablero = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDerivacion)); }
    }

    public decimal LargoCircuito
    {
        get => row.LargoCircuito;
        set { row.LargoCircuito = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDistribucion)); OnPropertyChanged(nameof(LargoTuberia)); OnPropertyChanged(nameof(LargoBandeja)); }
    }

    // "Sistema" (campo del dominio) = FASE de alimentación (M=Monofásico, T=Trifásico,
    // EM=Emergencia). Edición por texto libre igual que Tipo: escribir "t" + Tab normaliza a
    // "T" y aplica NumConductores/Merma vía CubicacionSCEngine.ApplySistema. Si lo tecleado no
    // calza con ningún código válido, se descarta y la celda vuelve a mostrar el valor anterior.
    private static readonly string[] FasesValidas = { "M", "T", "EM" };

    public string Fase
    {
        get => row.Sistema;
        set
        {
            var normalizado = NormalizeCode(value, FasesValidas);
            if (normalizado != null && !string.Equals(row.Sistema, normalizado, StringComparison.Ordinal))
            {
                CubicacionSCEngine.ApplySistema(row, normalizado, config);
                OnPropertyChanged(nameof(NumConductores));
                OnPropertyChanged(nameof(MermaPct));
                OnPropertyChanged(nameof(LargoDerivacion));
                OnPropertyChanged(nameof(LargoDistribucion));
            }
            OnPropertyChanged();
        }
    }

    public string TipoRecorrido
    {
        get => row.TipoRecorrido;
        set
        {
            row.TipoRecorrido = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EsPorTuberia));
            OnPropertyChanged(nameof(EsPorBandeja));
            OnPropertyChanged(nameof(LargoTuberia));
            OnPropertyChanged(nameof(LargoBandeja));
        }
    }

    public bool EsPorTuberia => !row.EsPorBandeja;
    public bool EsPorBandeja => row.EsPorBandeja;

    public string TipoTuberia
    {
        get => row.TipoTuberia;
        set { row.TipoTuberia = value; OnPropertyChanged(); }
    }

    // Ducto Ø: edición por texto libre. Escribir solo el número ("32") lo normaliza a "32mm"
    // — sin el sufijo, CubicacionSCEngine.Aggregate/HasFlexiblesWithoutConfig (buscan por
    // Diametro en config.Flexibles) no encontrarían coincidencia y el TMF quedaría sin
    // calcular en silencio.
    public string SeccionTuberia
    {
        get => row.SeccionTuberia;
        set
        {
            var normalizado = NormalizeDiametro(value);
            if (row.SeccionTuberia != normalizado)
            {
                row.SeccionTuberia = normalizado;
                OnPropertyChanged(nameof(TmfMedida));
                OnPropertyChanged(nameof(TmfCantidad));
            }
            OnPropertyChanged();
        }
    }

    private string NormalizeDiametro(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return row.SeccionTuberia;
        var trimmed = input.Trim();
        var candidate = trimmed.EndsWith("mm", StringComparison.OrdinalIgnoreCase) ? trimmed : trimmed + "mm";
        return config.DiametrosTuberia.FirstOrDefault(d => string.Equals(d, candidate, StringComparison.OrdinalIgnoreCase))
               ?? candidate;
    }

    public string TipoBandeja
    {
        get => row.TipoBandeja;
        set { row.TipoBandeja = value; OnPropertyChanged(); }
    }

    public decimal AnchoBandeja
    {
        get => row.AnchoBandeja;
        set { row.AnchoBandeja = value; OnPropertyChanged(); }
    }

    public string ConductorDerivacion
    {
        get => row.ConductorDerivacion;
        set { row.ConductorDerivacion = value; OnPropertyChanged(); }
    }

    public string SeccionDerivacion
    {
        get => row.SeccionDerivacion;
        set { row.SeccionDerivacion = value; OnPropertyChanged(); }
    }

    public string ConductorDistribucion
    {
        get => row.ConductorDistribucion;
        set { row.ConductorDistribucion = value; OnPropertyChanged(); }
    }

    public string SeccionDistribucion
    {
        get => row.SeccionDistribucion;
        set { row.SeccionDistribucion = value; OnPropertyChanged(); }
    }

    public decimal NumConductores
    {
        get => row.NumConductores;
        set { row.NumConductores = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDerivacion)); OnPropertyChanged(nameof(LargoDistribucion)); }
    }

    public decimal MermaPct
    {
        get => row.MermaPct;
        set { row.MermaPct = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDerivacion)); OnPropertyChanged(nameof(LargoDistribucion)); }
    }

    public decimal Cajas58
    {
        get => row.Cajas58;
        set { row.Cajas58 = value; OnPropertyChanged(); OnPropertyChanged(nameof(TotalCajas)); }
    }

    public decimal Cajas100x100
    {
        get => row.Cajas100x100;
        set { row.Cajas100x100 = value; OnPropertyChanged(); OnPropertyChanged(nameof(TotalCajas)); }
    }

    public decimal Cajas100x65
    {
        get => row.Cajas100x65;
        set { row.Cajas100x65 = value; OnPropertyChanged(); OnPropertyChanged(nameof(TotalCajas)); }
    }

    public decimal MontajesAlumbrado
    {
        get => row.MontajesAlumbrado;
        set { row.MontajesAlumbrado = value; OnPropertyChanged(); }
    }

    // El terminal flexible aplica al tramo de tubería: hay TMF si ese tramo tiene metraje.
    public int TmfCantidad => row.LargoTuberia > 0 ? 1 : 0;
    public string TmfMedida => row.LargoTuberia > 0 ? SeccionTuberia : "—";

    public int TotalCajas => row.TotalCajas;

    public decimal LargoDerivacion => row.LargoDerivacion;
    public decimal LargoDistribucion => row.LargoDistribucion;
    // L. PVC → metraje del tramo de tubería (Total M PVC = este largo × conductores). Independiente
    // del tramo de bandeja. Mantiene LargoCircuito = suma de ambos tramos (largo total, legacy).
    public decimal LargoTuberia
    {
        get => row.LargoTuberia;
        set
        {
            if (row.MetrosTuberia != value)
            {
                row.MetrosTuberia = value;
                row.LargoCircuito = row.MetrosBandeja + row.MetrosTuberia;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LargoDerivacion));
                OnPropertyChanged(nameof(TmfCantidad));
                OnPropertyChanged(nameof(TmfMedida));
            }
        }
    }
    // L. Band → metraje del tramo de bandeja (Total M Band = este largo × conductores).
    public decimal LargoBandeja
    {
        get => row.LargoBandeja;
        set
        {
            if (row.MetrosBandeja != value)
            {
                row.MetrosBandeja = value;
                row.LargoCircuito = row.MetrosBandeja + row.MetrosTuberia;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LargoDistribucion));
            }
        }
    }

    public ObservableCollection<ArtefactoScRowVm> Artefactos { get; }

    // Resumen para el botón de la columna ARTEFACTOS de la grilla: total de unidades y en
    // cuántas zonas del proyecto están repartidas, para el control por piso.
    public bool TieneArtefactos => row.Artefactos.Count > 0;
    public int ArtefactosCantidadTotal => (int)Math.Round(row.Artefactos.Sum(a => a.Cantidad));
    public int ArtefactosZonasConteo =>
        row.Artefactos.Where(a => a.Cantidad > 0)
            .Select(a => a.ZonaId ?? "")
            .Distinct()
            .Count();

    // Texto del botón de la columna ARTEFACTOS × ZONA.
    public string ArtefactosResumen => TieneArtefactos
        ? $"💡 {ArtefactosCantidadTotal} u · {ArtefactosZonasConteo} zona{(ArtefactosZonasConteo == 1 ? "" : "s")}"
        : "＋ Agregar artefactos";

    public void AddArtefacto(string nombre, string categoria, decimal cantidad)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return;
        var artefacto = new ArtefactoSCRow { Nombre = nombre.Trim(), Categoria = categoria, Cantidad = cantidad <= 0 ? 1 : cantidad };
        row.Artefactos.Add(artefacto);
        Artefactos.Add(new ArtefactoScRowVm(artefacto));
        NotifyArtefactosResumen();
    }

    public void RemoveArtefacto(ArtefactoScRowVm vm)
    {
        row.Artefactos.Remove(vm.Source);
        Artefactos.Remove(vm);
        NotifyArtefactosResumen();
    }

    // Reconstruye la colección observable desde el modelo tras editar los artefactos por zona
    // en el diálogo (que muta row.Artefactos directamente).
    public void ReloadArtefactos()
    {
        Artefactos.Clear();
        foreach (var a in row.Artefactos)
            Artefactos.Add(new ArtefactoScRowVm(a));
        NotifyArtefactosResumen();
    }

    private void NotifyArtefactosResumen()
    {
        OnPropertyChanged(nameof(TieneArtefactos));
        OnPropertyChanged(nameof(ArtefactosCantidadTotal));
        OnPropertyChanged(nameof(ArtefactosZonasConteo));
        OnPropertyChanged(nameof(ArtefactosResumen));
    }

    /// <summary>
    /// Pega una plantilla de circuito sobre esta fila (mantiene Id y N°). Usado por Ctrl+V
    /// tras copiar un circuito — no agrega fila nueva.
    /// </summary>
    public void ApplyClipboardFrom(CircuitoSCRow template)
    {
        row.Tipo = template.Tipo;
        row.Estado = template.Estado;
        row.Descripcion = template.Descripcion;
        row.Ubicacion = template.Ubicacion;
        row.DistanciaTablero = template.DistanciaTablero;
        row.LargoCircuito = template.LargoCircuito;
        row.MetrosBandeja = template.MetrosBandeja;
        row.MetrosTuberia = template.MetrosTuberia;
        row.PisosTramos = template.PisosTramos.Select(t => new CircuitoPisoTramo
        {
            ZonaId = t.ZonaId,
            ZonaNombre = t.ZonaNombre,
            MetrosBandeja = t.MetrosBandeja,
            MetrosTuberia = t.MetrosTuberia,
        }).ToList();
        row.TipoRecorrido = template.TipoRecorrido;
        row.TipoTuberia = template.TipoTuberia;
        row.SeccionTuberia = template.SeccionTuberia;
        row.TipoBandeja = template.TipoBandeja;
        row.AnchoBandeja = template.AnchoBandeja;
        row.ConductorDerivacion = template.ConductorDerivacion;
        row.SeccionDerivacion = template.SeccionDerivacion;
        row.ConductorDistribucion = template.ConductorDistribucion;
        row.SeccionDistribucion = template.SeccionDistribucion;
        row.NumConductores = template.NumConductores;
        row.Sistema = template.Sistema;
        row.MermaPct = template.MermaPct;
        row.Artefactos = template.Artefactos.Select(a => new ArtefactoSCRow
        {
            Nombre = a.Nombre,
            Categoria = a.Categoria,
            Cantidad = a.Cantidad,
            ZonaId = a.ZonaId,
        }).ToList();
        row.SensoresMovimiento = template.SensoresMovimiento;
        row.Senaleticas = template.Senaleticas;
        row.CintaLedMts = template.CintaLedMts;
        row.MontajesAlumbrado = template.MontajesAlumbrado;
        row.Cajas58 = template.Cajas58;
        row.Cajas100x100 = template.Cajas100x100;
        row.Cajas100x65 = template.Cajas100x65;

        ReloadArtefactos();
        OnPropertyChanged(nameof(Tipo));
        OnPropertyChanged(nameof(Fase));
        OnPropertyChanged(nameof(Descripcion));
        OnPropertyChanged(nameof(Ubicacion));
        OnPropertyChanged(nameof(TienePisos));
        OnPropertyChanged(nameof(LargoBandeja));
        OnPropertyChanged(nameof(LargoTuberia));
        OnPropertyChanged(nameof(LargoDistribucion));
        OnPropertyChanged(nameof(LargoDerivacion));
        OnPropertyChanged(nameof(ConductorDistribucion));
        OnPropertyChanged(nameof(SeccionDistribucion));
        OnPropertyChanged(nameof(ConductorDerivacion));
        OnPropertyChanged(nameof(SeccionDerivacion));
        OnPropertyChanged(nameof(TipoTuberia));
        OnPropertyChanged(nameof(SeccionTuberia));
        OnPropertyChanged(nameof(MontajesAlumbrado));
        OnPropertyChanged(nameof(Cajas58));
        OnPropertyChanged(nameof(Cajas100x100));
        OnPropertyChanged(nameof(Cajas100x65));
        OnPropertyChanged(nameof(TmfCantidad));
        OnPropertyChanged(nameof(TmfMedida));
    }
}

public sealed class CuadroScRowVm : ViewModelBase
{
    private readonly CuadroCargaSCRow row;
    private readonly Action? onRenamed;
    private bool isEditing;

    public CuadroScRowVm(CuadroCargaSCRow row, Action? onRenamed = null)
    {
        this.row = row;
        this.onRenamed = onRenamed;
    }

    public string Id => row.Id;

    public string Nombre
    {
        get => row.Nombre;
        set
        {
            var limpio = string.IsNullOrWhiteSpace(value) ? row.Nombre : value.Trim();
            if (limpio == row.Nombre) return;
            row.Nombre = limpio;
            OnPropertyChanged();
            onRenamed?.Invoke();
        }
    }

    // Edición inline del nombre en el sidebar: doble clic activa el TextBox; al confirmar
    // (Enter/perder foco) o cancelar (Escape) vuelve a false. Ver CubicacionScView.xaml.cs.
    public bool IsEditing
    {
        get => isEditing;
        set { isEditing = value; OnPropertyChanged(); }
    }

    public string Descripcion
    {
        get => row.Descripcion;
        set { row.Descripcion = value; OnPropertyChanged(); }
    }

    public int CircuitosProyectados
    {
        get => row.CircuitosProyectados;
        set { row.CircuitosProyectados = value; OnPropertyChanged(); }
    }

    public int CircuitosActivos => row.Circuitos.Count(c => c.EsActivo);

    public void NotifyCircuitosActivosChanged() => OnPropertyChanged(nameof(CircuitosActivos));
}

public sealed class CubicacionScViewModel : SessionAwareViewModelBase, IRefreshablePage, IPageWithPendingChanges
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private readonly BudgetProjectSession session;
    private CuadroScRowVm? selectedCuadro;
    private CircuitoScRowVm? selectedCircuito;
    private CircuitoSCRow? clipboardCircuito;
    private bool showEmptyState = true;
    private string statusMessage = "";
    private string nuevoArtefactoNombre = "";
    private decimal nuevoArtefactoCantidad = 1;

    public CubicacionScViewModel(IShellNavigationHost shell, WpfAppHost host) : base(host)
    {
        this.shell = shell;
        this.host = host;
        session = host.Session;

        AddCuadroCommand = new RelayCommand(AddCuadro, () => !showEmptyState && CanEdit);
        RemoveCuadroCommand = new RelayCommand(RemoveCuadro, () => selectedCuadro != null && CanEdit);
        AddCircuitoCommand = new RelayCommand(AddCircuito, () => selectedCuadro != null && CanEdit);
        RemoveCircuitoCommand = new RelayCommand(RemoveCircuito, () => selectedCircuito != null && CanEdit);
        CopyCircuitoCommand = new RelayCommand(CopyCircuito, () => selectedCircuito != null && CanEdit);
        PasteCircuitoCommand = new RelayCommand(PasteCircuito, () => clipboardCircuito != null && selectedCircuito != null && CanEdit);
        DuplicateCircuitoCommand = new RelayCommand(DuplicateCircuito, () => selectedCircuito != null && selectedCuadro != null && CanEdit);
        AddArtefactoCommand = new RelayCommand(AddArtefacto, () => selectedCircuito != null && CanEdit && !string.IsNullOrWhiteSpace(NuevoArtefactoNombre));
        RemoveArtefactoCommand = new RelayCommand<ArtefactoScRowVm>(RemoveArtefacto, a => a != null && CanEdit);
        ApplyCommand = new RelayCommand(ApplyChanges, () => HasPendingChanges && CanEdit);
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
        OpenCatalogoCommand = new RelayCommand(AbrirCatalogo, () => !showEmptyState && CanEdit);
        OpenArtefactosCommand = new RelayCommand<CircuitoScRowVm>(AbrirArtefactos, c => c != null && CanEdit);
        OpenResumenCommand = new RelayCommand(AbrirResumen, () => !showEmptyState);
        ExportPdfCommand = new RelayCommand(ExportPdf, () => !showEmptyState);

        Refresh();
    }

    protected override void OnSessionChanged(object? sender, ProjectSessionChangedEventArgs e) =>
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(Refresh);

    private CubicacionScConfig Config => session.CubicacionScConfig;

    // Antes cada propiedad reconstruía un ObservableCollection nuevo en cada acceso — y al
    // estar bindeadas dentro de la plantilla de fila/celda del DataGrid (ver
    // CubicacionScView.xaml), WPF las releía por cada fila virtualizada. Ahora son colecciones
    // estables que se repueblan solo cuando cambia Config (RefreshCatalogCollections, llamado
    // desde Refresh()) o cuando se agrega un artefacto nuevo al catálogo.
    private readonly ObservableCollection<string> tipos = new();
    private readonly ObservableCollection<string> fases = new();
    private readonly ObservableCollection<string> tiposRecorrido = new();
    private readonly ObservableCollection<string> tiposBandeja = new();
    private readonly ObservableCollection<string> tiposTuberia = new();
    private readonly ObservableCollection<string> diametrosTuberia = new();
    private readonly ObservableCollection<string> tiposConductor = new();
    private readonly ObservableCollection<string> seccionesConductor = new();
    private readonly ObservableCollection<string> artefactosCatalogo = new();

    public ObservableCollection<string> Tipos => tipos;
    public ObservableCollection<string> Fases => fases;
    public ObservableCollection<string> TiposRecorrido => tiposRecorrido;
    public ObservableCollection<string> TiposBandeja => tiposBandeja;
    public ObservableCollection<string> TiposTuberia => tiposTuberia;
    public ObservableCollection<string> DiametrosTuberia => diametrosTuberia;
    public ObservableCollection<string> TiposConductor => tiposConductor;
    public ObservableCollection<string> SeccionesConductor => seccionesConductor;
    public ObservableCollection<string> ArtefactosCatalogo => artefactosCatalogo;

    private void RefreshCatalogCollections()
    {
        // Abreviaturas solicitadas: Alumbrado (A), Enchufe (E), Clima (CL), Computación (C), Fuerza (F)
        ReplaceContents(tipos, new List<string> { "A", "E", "CL", "C", "F" });
        // Fases abreviadas: Monofásico (M), Trifásico (T), Emergencia (EM)
        ReplaceContents(fases, new List<string> { "M", "T", "EM" });
        ReplaceContents(tiposRecorrido, Config.TiposRecorrido);
        ReplaceContents(tiposBandeja, Config.TiposBandeja);
        ReplaceContents(tiposTuberia, Config.TiposTuberia);
        ReplaceContents(diametrosTuberia, Config.DiametrosTuberia);
        ReplaceContents(tiposConductor, Config.TiposConductor);
        ReplaceContents(seccionesConductor, Config.SeccionesConductor);
        ReplaceContents(artefactosCatalogo, Config.Artefactos.Select(a => a.Nombre));
    }

    private static void ReplaceContents(ObservableCollection<string> target, IEnumerable<string> source)
    {
        target.Clear();
        foreach (var item in source)
            target.Add(item);
    }

    // Autocompleta la categoría al elegir/crear un artefacto: si el nombre ya existe en el
    // catálogo del proyecto se hereda su categoría; si es nuevo, va a "Otro" y el catálogo se
    // amplía con él para la próxima vez (mismo patrón que el catálogo de materiales en
    // Cubicación: primero se busca, si no existe se crea al vuelo).
    private string ResolveCategoriaYRegistrar(string nombre)
    {
        var existente = Config.Artefactos.FirstOrDefault(a =>
            string.Equals(a.Nombre, nombre, StringComparison.OrdinalIgnoreCase));
        if (existente != null)
            return existente.Categoria;

        Config.Artefactos.Add(new ArtefactoCatalogoItem { Nombre = nombre, Categoria = "Otro" });
        artefactosCatalogo.Add(nombre);
        return "Otro";
    }

    public string NuevoArtefactoNombre
    {
        get => nuevoArtefactoNombre;
        set
        {
            if (!SetProperty(ref nuevoArtefactoNombre, value)) return;
            ((RelayCommand)AddArtefactoCommand).RaiseCanExecuteChanged();
        }
    }

    public decimal NuevoArtefactoCantidad
    {
        get => nuevoArtefactoCantidad;
        set => SetProperty(ref nuevoArtefactoCantidad, value);
    }


    public ObservableCollection<CuadroScRowVm> Cuadros { get; } = new();
    public ObservableCollection<CircuitoScRowVm> Circuitos { get; } = new();

    public CuadroScRowVm? SelectedCuadro
    {
        get => selectedCuadro;
        set
        {
            if (!SetProperty(ref selectedCuadro, value))
                return;
            LoadCircuitos();
            OnPropertyChanged(nameof(HasPendingChanges));
        }
    }

    public CircuitoScRowVm? SelectedCircuito
    {
        get => selectedCircuito;
        set
        {
            if (!SetProperty(ref selectedCircuito, value)) return;
            ((RelayCommand)RemoveCircuitoCommand).RaiseCanExecuteChanged();
            ((RelayCommand)CopyCircuitoCommand).RaiseCanExecuteChanged();
            ((RelayCommand)DuplicateCircuitoCommand).RaiseCanExecuteChanged();
            ((RelayCommand)AddArtefactoCommand).RaiseCanExecuteChanged();
            ((RelayCommand<ArtefactoScRowVm>)RemoveArtefactoCommand).RaiseCanExecuteChanged();
            ((RelayCommand)PasteCircuitoCommand).RaiseCanExecuteChanged();
        }
    }

    public bool ShowEmptyState { get => showEmptyState; private set => SetProperty(ref showEmptyState, value); }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    // ── Filtro de Pisos ──────────────────────────────────────────────────────
    private const string TodosPisos = "Todos los pisos";
    private string pisoFiltro = TodosPisos;

    public ObservableCollection<string> PisosDisponibles { get; } = new();

    public string PisoFiltro
    {
        get => pisoFiltro;
        set
        {
            if (!SetProperty(ref pisoFiltro, value)) return;
            OnPropertyChanged(nameof(CircuitosFiltrados));
        }
    }

    /// <summary>
    /// Circuitos del tablero seleccionado, filtrados por piso cuando el usuario elige uno. Un
    /// piso puede ser una zona del proyecto (circuito cubicado por varios pisos) o el texto
    /// escrito a mano en Ubicación (circuito de un solo piso).
    /// </summary>
    public IEnumerable<CircuitoScRowVm> CircuitosFiltrados
    {
        get
        {
            if (pisoFiltro == TodosPisos || string.IsNullOrEmpty(pisoFiltro))
                return Circuitos;

            return Circuitos.Where(c => CircuitoPisos(c).Contains(pisoFiltro, StringComparer.OrdinalIgnoreCase));
        }
    }

    // Pisos que cubre un circuito: los nombres de zona de sus tramos si está cubicado por varios
    // pisos; si no, el texto escrito a mano en Ubicación (un solo piso, o ninguno si está vacío).
    private static IReadOnlyList<string> CircuitoPisos(CircuitoScRowVm vm)
    {
        var row = vm.Source;
        if (row.TienePisos)
            return row.PisosTramos.Select(t => string.IsNullOrWhiteSpace(t.ZonaNombre) ? "Sin zona" : t.ZonaNombre.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return string.IsNullOrWhiteSpace(row.Ubicacion) ? Array.Empty<string>() : new[] { row.Ubicacion.Trim() };
    }

    private void RefreshPisosDisponibles()
    {
        var pisoActual = pisoFiltro;
        PisosDisponibles.Clear();
        PisosDisponibles.Add(TodosPisos);

        var pisos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in Circuitos)
        foreach (var p in CircuitoPisos(c))
            pisos.Add(p);

        // Zonas del proyecto primero, en su orden; luego cualquier piso escrito a mano que no
        // coincida con una zona, alfabético.
        var ordenZona = session.ZonasProyecto.Select((z, i) => (z.Nombre, i))
            .GroupBy(x => x.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);
        foreach (var p in pisos.OrderBy(p => ordenZona.TryGetValue(p, out int o) ? o : int.MaxValue)
                     .ThenBy(p => p, StringComparer.OrdinalIgnoreCase))
            PisosDisponibles.Add(p);

        pisoFiltro = PisosDisponibles.Contains(pisoActual) ? pisoActual : TodosPisos;
        OnPropertyChanged(nameof(PisoFiltro));
        OnPropertyChanged(nameof(CircuitosFiltrados));
    }

    // Zonas del proyecto (definidas en Cubicación), para el flyout de la esquina de la celda
    // "Ubicación / Pisos" — ver CubicacionScView.xaml.cs (PisosBtn_Click).
    public IReadOnlyList<ZonaProyecto> ZonasProyecto => session.ZonasProyecto;

    public bool CanEdit => !session.IsReadOnly;
    public bool IsGridReadOnly => session.IsReadOnly;
    public bool HasPendingChanges { get; private set; }


    public ICommand AddCuadroCommand { get; }
    public ICommand RemoveCuadroCommand { get; }
    public ICommand AddCircuitoCommand { get; }
    public ICommand RemoveCircuitoCommand { get; }
    public ICommand CopyCircuitoCommand { get; }
    public ICommand PasteCircuitoCommand { get; }
    public ICommand DuplicateCircuitoCommand { get; }
    public ICommand AddArtefactoCommand { get; }
    public ICommand RemoveArtefactoCommand { get; }
    public ICommand ApplyCommand { get; }
    public ICommand OpenProjectCommand { get; }
    public ICommand OpenCatalogoCommand { get; }
    public ICommand OpenArtefactosCommand { get; }
    public ICommand OpenResumenCommand { get; }
    public ICommand ExportPdfCommand { get; }

    public void Refresh()
    {
        RefreshCatalogCollections();
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        if (ShowEmptyState)
        {
            Cuadros.Clear();
            Circuitos.Clear();
            SelectedCuadro = null;
            StatusMessage = "";
            HasPendingChanges = false;
            return;
        }

        Cuadros.Clear();
        foreach (var cuadro in session.CubicacionSC)
            Cuadros.Add(new CuadroScRowVm(cuadro, MarkDirty));

        if (Cuadros.Count == 0)
            EnsureDefaultCuadro();

        SelectedCuadro = Cuadros.FirstOrDefault();
        StatusMessage = $"{Cuadros.Count} tablero(s) SC · {session.CubicacionSC.Sum(c => c.Circuitos.Count)} circuitos";
        HasPendingChanges = false;
        NotifyKpiProperties();
    }

    public bool TryDiscardChanges()
    {
        Refresh();
        return true;
    }

    public bool TryApplyChanges()
    {
        ApplyChanges();
        return !HasPendingChanges;
    }

    private void EnsureDefaultCuadro()
    {
        var cuadro = new CuadroCargaSCRow { Nombre = "TDA SC", Descripcion = "Tablero servicios comunes" };
        session.CubicacionSC.Add(cuadro);
        Cuadros.Add(new CuadroScRowVm(cuadro, MarkDirty));
        MarkDirty();
    }

    private void LoadCircuitos()
    {
        Circuitos.Clear();
        SelectedCircuito = null;
        if (selectedCuadro == null)
        {
            RefreshPisosDisponibles();
            return;
        }

        var cuadro = session.CubicacionSC.FirstOrDefault(c => c.Id == selectedCuadro.Id);
        if (cuadro == null)
        {
            RefreshPisosDisponibles();
            return;
        }

        foreach (var circuito in cuadro.Circuitos.OrderBy(c => c.Numero))
            Circuitos.Add(new CircuitoScRowVm(circuito, Config, session.ZonasProyecto, selectedCuadro.NotifyCircuitosActivosChanged, OnCircuitoPisosChanged));

        RefreshPisosDisponibles();
    }

    private void AddCuadro()
    {
        var cuadro = new CuadroCargaSCRow { Nombre = $"TDA SC {Cuadros.Count + 1}" };
        session.CubicacionSC.Add(cuadro);
        var vm = new CuadroScRowVm(cuadro, MarkDirty);
        Cuadros.Add(vm);
        SelectedCuadro = vm;
        MarkDirty();
    }

    private void RemoveCuadro()
    {
        if (selectedCuadro == null)
            return;

        var cuadro = session.CubicacionSC.FirstOrDefault(c => c.Id == selectedCuadro.Id);
        if (cuadro != null)
            session.CubicacionSC.Remove(cuadro);

        Cuadros.Remove(selectedCuadro);
        SelectedCuadro = Cuadros.FirstOrDefault();
        MarkDirty();
    }

    private void AddCircuito()
    {
        if (selectedCuadro == null)
            return;

        var cuadro = session.CubicacionSC.FirstOrDefault(c => c.Id == selectedCuadro.Id);
        if (cuadro == null)
            return;

        // Hereda canalización del circuito activo (conductor/sección/ducto/fase) para cargar
        // muchos circuitos iguales sin retippear — solo cambia REC/ubicación después.
        var circuito = new CircuitoSCRow
        {
            Numero = NextCircuitoNumero(cuadro),
            Descripcion = "Circuito nuevo"
        };
        if (selectedCircuito != null)
            ApplyCanalizacionTemplate(selectedCircuito.Source, circuito);

        InsertCircuitoVm(cuadro, circuito);
    }

    private static void ApplyCanalizacionTemplate(CircuitoSCRow from, CircuitoSCRow to)
    {
        to.Tipo = from.Tipo;
        to.Sistema = from.Sistema;
        to.NumConductores = from.NumConductores;
        to.MermaPct = from.MermaPct;
        to.TipoRecorrido = from.TipoRecorrido;
        to.TipoTuberia = from.TipoTuberia;
        to.SeccionTuberia = from.SeccionTuberia;
        to.TipoBandeja = from.TipoBandeja;
        to.AnchoBandeja = from.AnchoBandeja;
        to.ConductorDistribucion = from.ConductorDistribucion;
        to.SeccionDistribucion = from.SeccionDistribucion;
        to.ConductorDerivacion = from.ConductorDerivacion;
        to.SeccionDerivacion = from.SeccionDerivacion;
    }

    /// <summary>Marca dirty tras pegar/rellenar celdas desde la grilla (Ctrl+V / Ctrl+D fill).</summary>
    public void NotifyGridCellsEdited()
    {
        MarkDirty();
        StatusMessage = "Celdas actualizadas · Ctrl+D duplica · Ctrl+C en N° copia circuito · Ctrl+V pega sobre el actual";
    }

    public void ClearCircuitoClipboard()
    {
        if (clipboardCircuito == null) return;
        clipboardCircuito = null;
        ((RelayCommand)PasteCircuitoCommand).RaiseCanExecuteChanged();
    }

    private void CopyCircuito()
    {
        if (selectedCircuito == null) return;
        clipboardCircuito = selectedCircuito.Source.Clone(selectedCircuito.Numero);
        ((RelayCommand)PasteCircuitoCommand).RaiseCanExecuteChanged();
        StatusMessage = $"Circuito {selectedCircuito.Numero} copiado · ve a otro circuito y Ctrl+V lo reemplaza (no agrega fila) · Ctrl+D duplica";
    }

    private void PasteCircuito()
    {
        if (clipboardCircuito == null || selectedCircuito == null) return;
        int destino = selectedCircuito.Numero;
        selectedCircuito.ApplyClipboardFrom(clipboardCircuito);
        selectedCuadro?.NotifyCircuitosActivosChanged();
        MarkDirty();
        StatusMessage = $"Circuito {destino} actualizado con la copia (mismo N°, sin fila nueva)";
    }

    private void DuplicateCircuito()
    {
        if (selectedCircuito == null || selectedCuadro == null) return;
        var cuadro = session.CubicacionSC.FirstOrDefault(c => c.Id == selectedCuadro.Id);
        if (cuadro == null) return;

        int numero = NextCircuitoNumero(cuadro);
        var clone = selectedCircuito.Source.Clone(numero);
        InsertCircuitoVm(cuadro, clone);
        StatusMessage = $"Circuito {numero} duplicado · cambia REC/ubicación y sigue con Ctrl+D";
    }

    private static int NextCircuitoNumero(CuadroCargaSCRow cuadro) =>
        cuadro.Circuitos.Count == 0 ? 1 : cuadro.Circuitos.Max(c => c.Numero) + 1;

    private void InsertCircuitoVm(CuadroCargaSCRow cuadro, CircuitoSCRow circuito)
    {
        if (selectedCuadro == null) return;
        cuadro.Circuitos.Add(circuito);
        var vm = new CircuitoScRowVm(circuito, Config, session.ZonasProyecto, selectedCuadro.NotifyCircuitosActivosChanged, OnCircuitoPisosChanged);
        Circuitos.Add(vm);
        SelectedCircuito = vm;
        selectedCuadro.NotifyCircuitosActivosChanged();
        MarkDirty();
    }

    private void AddArtefacto()
    {
        if (selectedCircuito == null || string.IsNullOrWhiteSpace(NuevoArtefactoNombre))
            return;

        string nombre = NuevoArtefactoNombre.Trim();
        string categoria = ResolveCategoriaYRegistrar(nombre);
        selectedCircuito.AddArtefacto(nombre, categoria, NuevoArtefactoCantidad);

        NuevoArtefactoNombre = "";
        NuevoArtefactoCantidad = 1;
        MarkDirty();
    }

    private void RemoveArtefacto(ArtefactoScRowVm? artefacto)
    {
        if (selectedCircuito == null || artefacto == null)
            return;

        selectedCircuito.RemoveArtefacto(artefacto);
        MarkDirty();
    }

    private void RemoveCircuito()
    {
        if (selectedCuadro == null || selectedCircuito == null)
            return;

        var cuadro = session.CubicacionSC.FirstOrDefault(c => c.Id == selectedCuadro.Id);
        var circuito = cuadro?.Circuitos.FirstOrDefault(c => c.Id == selectedCircuito.Id);
        if (circuito != null)
            cuadro!.Circuitos.Remove(circuito);

        Circuitos.Remove(selectedCircuito);
        SelectedCircuito = Circuitos.FirstOrDefault();
        selectedCuadro.NotifyCircuitosActivosChanged();
        MarkDirty();
    }

    // Botón "Catálogo" en la barra de la planilla: abre un diálogo modal para editar
    // conductores/tuberías/bandejas/cajas/fases/artefactos del proyecto (CubicacionScConfig),
    // en vez de una pestaña nueva — pedido explícito del usuario.
    private void AbrirCatalogo()
    {
        var owner = System.Windows.Application.Current?.Windows.OfType<System.Windows.Window>()
            .FirstOrDefault(w => w.IsActive);
        var dialog = new CubicacionScCatalogoDialog(Config, session.ProjectInfo.Nombre) { Owner = owner };
        if (dialog.ShowDialog() != true || dialog.Result == null)
            return;

        session.CubicacionScConfig = dialog.Result;
        session.MarkDirty("cubicacion_sc");
        RefreshCatalogCollections();
        // Recarga los circuitos para que su constructor re-sincronice N° conductores / merma con el
        // catálogo nuevo (los VM anteriores capturaban el config viejo).
        LoadCircuitos();
        MarkDirty();
        StatusMessage = "Catálogo actualizado. Use Guardar en la barra superior para persistir el archivo.";
    }

    // Botón "Artefactos" en cada fila de circuito: abre el diálogo de agregado rápido por zona.
    // Las zonas salen de las zonas del proyecto (ZonaProyecto, definidas en Cubicación); el
    // catálogo de artefactos y los "frecuentes" salen de CubicacionScConfig. El diálogo muta
    // los artefactos del circuito directamente; al aceptar se recarga la fila y se marca sucio.
    private void AbrirArtefactos(CircuitoScRowVm? vm)
    {
        if (vm == null || !CanEdit)
            return;

        var owner = System.Windows.Application.Current?.Windows.OfType<System.Windows.Window>()
            .FirstOrDefault(w => w.IsActive);
        var dialog = new CubicacionScArtefactosDialog(vm.Source, session.ZonasProyecto, Config) { Owner = owner };
        if (dialog.ShowDialog() != true)
            return;

        // Registra en el catálogo del proyecto los artefactos nuevos creados al vuelo.
        foreach (var nombre in dialog.NombresNuevos)
            ResolveCategoriaYRegistrar(nombre);

        vm.ReloadArtefactos();
        MarkDirty();
        StatusMessage = "Artefactos por zona actualizados. Use Guardar en la barra superior para persistir el archivo.";
    }

    // Invocado por cada CircuitoScRowVm (callback onPisosChanged) al confirmar el flyout de zonas
    // de la esquina de la celda "Ubicación / Pisos": refresca los pisos disponibles del filtro y
    // marca el proyecto como modificado.
    private void OnCircuitoPisosChanged()
    {
        RefreshPisosDisponibles();
        MarkDirty();
    }

    // Botón "Resumen" de la barra: abre el resumen del proyecto con sub-pestañas (total, por
    // tablero, por piso y artefactos por piso). Solo lectura.
    private void AbrirResumen()
    {
        if (showEmptyState) return;
        var owner = System.Windows.Application.Current?.Windows.OfType<System.Windows.Window>()
            .FirstOrDefault(w => w.IsActive);
        new CubicacionScResumenDialog(session.CubicacionSC, session.ZonasProyecto, Config) { Owner = owner }.ShowDialog();
    }

    private void ApplyChanges()
    {
        if (!CanEdit)
            return;

        session.MarkDirty("cubicacion_sc");
        HasPendingChanges = false;
        StatusMessage = "Cambios aplicados. Use Guardar en la barra superior para persistir el archivo.";
        shell.RefreshChrome();
    }

    private void MarkDirty()
    {
        HasPendingChanges = true;
        OnPropertyChanged(nameof(HasPendingChanges));
        NotifyKpiProperties();
    }

    public string KpiCanalizacionText
    {
        get
        {
            if (showEmptyState) return "0 m";
            var activeCircs = session.CubicacionSC.SelectMany(cuadro => cuadro.Circuitos).Where(c => c.EsActivo).ToList();
            decimal total = activeCircs.Sum(c => c.MetrosBandejaEfectivo + c.MetrosTuberiaEfectivo);
            return $"{total:N1} m";
        }
    }

    public int KpiTablerosCount
    {
        get
        {
            if (showEmptyState) return 0;
            return session.CubicacionSC.Count;
        }
    }

    public int KpiCircuitosCount
    {
        get
        {
            if (showEmptyState) return 0;
            return session.CubicacionSC.Sum(t => t.Circuitos.Count(c => c.EsActivo || c.EsReservaEquipada));
        }
    }

    public string KpiCajasTerminalesText
    {
        get
        {
            if (showEmptyState) return "0 un / 0.0 m";
            var activeCircs = session.CubicacionSC.SelectMany(cuadro => cuadro.Circuitos).Where(c => c.EsActivo).ToList();
            int totalCajas = activeCircs.Sum(c => c.TotalCajas);
            decimal totalTerminales = 0;
            foreach (var c in activeCircs)
            {
                var flex = Config.Flexibles.FirstOrDefault(f => string.Equals(f.Diametro, c.SeccionTuberia, StringComparison.OrdinalIgnoreCase));
                if (flex != null && c.TotalCajas > 0 && flex.MetrosPorCaja > 0m)
                {
                    totalTerminales += c.TotalCajas * flex.MetrosPorCaja;
                }
            }
            return $"{totalCajas} un / {totalTerminales:N1} m";
        }
    }

    private void NotifyKpiProperties()
    {
        OnPropertyChanged(nameof(KpiCanalizacionText));
        OnPropertyChanged(nameof(KpiTablerosCount));
        OnPropertyChanged(nameof(KpiCircuitosCount));
        OnPropertyChanged(nameof(KpiCajasTerminalesText));
    }

    private void ExportPdf()
    {
        try
        {
            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Archivo PDF (*.pdf)|*.pdf",
                FileName = $"Cubicacion_SC_{host.Session.ProjectInfo.Nombre ?? "Proyecto"}.pdf"
            };

            if (sfd.ShowDialog() == true)
            {
                CubicacionScPdfExporter.Export(host.Session.ProjectInfo, session.CubicacionSC, session.ZonasProyecto, Config, sfd.FileName);
                WpfDialogService.Info("Exportación Exitosa", $"Se ha exportado el registro de cubicación de Servicios Comunes a {sfd.FileName}");
            }
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Error al exportar", $"Ocurrió un error al generar el PDF: {ex.Message}");
        }
    }
}

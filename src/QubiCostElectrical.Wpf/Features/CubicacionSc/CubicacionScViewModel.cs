using System;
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

public sealed class CircuitoScRowVm : ViewModelBase
{
    internal CircuitoSCRow Source { get; }
    private readonly CubicacionScConfig config;
    private readonly Action? onEstadoChanged;

    public CircuitoScRowVm(CircuitoSCRow row, CubicacionScConfig config, Action? onEstadoChanged = null)
    {
        Source = row;
        this.config = config;
        this.onEstadoChanged = onEstadoChanged;
        Artefactos = new ObservableCollection<ArtefactoScRowVm>(row.Artefactos.Select(a => new ArtefactoScRowVm(a)));
    }

    private CircuitoSCRow row => Source;

    public string Id => row.Id;

    public int Numero
    {
        get => row.Numero;
        set { row.Numero = value; OnPropertyChanged(); }
    }

    // "Tipo" = sistema de uso (Alumbrado, Enchufe, Clima, Computación, Emergencia).
    public string Tipo
    {
        get => row.Tipo;
        set { row.Tipo = value; OnPropertyChanged(); }
    }

    public string Descripcion
    {
        get => row.Descripcion;
        set { row.Descripcion = value; OnPropertyChanged(); }
    }

    // Ubicación libre del circuito: piso individual (ej: "1") o rango (ej: "-1 al 12").
    public string Ubicacion
    {
        get => row.Ubicacion;
        set { row.Ubicacion = value; OnPropertyChanged(); }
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

    // "Sistema" (campo del dominio) = FASE de alimentación (Monofásico/Trifásico). Al elegir
    // una fase se aplica la configuración del proyecto (N° conductores y merma por defecto)
    // vía CubicacionSCEngine.ApplySistema, igual que ya hacía este campo antes de exponerse
    // en la UI con este nombre.
    public string Fase
    {
        get => row.Sistema;
        set
        {
            if (string.Equals(row.Sistema, value, StringComparison.Ordinal)) return;
            CubicacionSCEngine.ApplySistema(row, value, config);
            OnPropertyChanged();
            OnPropertyChanged(nameof(NumConductores));
            OnPropertyChanged(nameof(MermaPct));
            OnPropertyChanged(nameof(LargoDerivacion));
            OnPropertyChanged(nameof(LargoDistribucion));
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

    public string SeccionTuberia
    {
        get => row.SeccionTuberia;
        set
        {
            if (row.SeccionTuberia != value)
            {
                row.SeccionTuberia = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TmfMedida));
                OnPropertyChanged(nameof(TmfCantidad));
            }
        }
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

    public int TmfCantidad => (EsPorTuberia && LargoCircuito > 0) ? 1 : 0;
    public string TmfMedida => (EsPorTuberia && LargoCircuito > 0) ? SeccionTuberia : "—";

    public int TotalCajas => row.TotalCajas;

    public decimal LargoDerivacion => row.LargoDerivacion;
    public decimal LargoDistribucion => row.LargoDistribucion;
    public decimal LargoTuberia
    {
        get => row.LargoTuberia;
        set
        {
            if (row.LargoCircuito != value)
            {
                row.LargoCircuito = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LargoCircuito));
                OnPropertyChanged(nameof(LargoDistribucion));
                OnPropertyChanged(nameof(LargoTuberia));
                OnPropertyChanged(nameof(TmfCantidad));
                OnPropertyChanged(nameof(TmfMedida));
            }
        }
    }
    public decimal LargoBandeja
    {
        get => row.LargoBandeja;
        set
        {
            if (row.LargoCircuito != value)
            {
                row.LargoCircuito = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LargoCircuito));
                OnPropertyChanged(nameof(LargoDistribucion));
                OnPropertyChanged(nameof(LargoBandeja));
                OnPropertyChanged(nameof(TmfCantidad));
                OnPropertyChanged(nameof(TmfMedida));
            }
        }
    }

    public ObservableCollection<ArtefactoScRowVm> Artefactos { get; }

    public void AddArtefacto(string nombre, string categoria, decimal cantidad)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return;
        var artefacto = new ArtefactoSCRow { Nombre = nombre.Trim(), Categoria = categoria, Cantidad = cantidad <= 0 ? 1 : cantidad };
        row.Artefactos.Add(artefacto);
        Artefactos.Add(new ArtefactoScRowVm(artefacto));
    }

    public void RemoveArtefacto(ArtefactoScRowVm vm)
    {
        row.Artefactos.Remove(vm.Source);
        Artefactos.Remove(vm);
    }
}

public sealed class CuadroScRowVm : ViewModelBase
{
    private readonly CuadroCargaSCRow row;

    public CuadroScRowVm(CuadroCargaSCRow row) => this.row = row;

    public string Id => row.Id;

    public string Nombre
    {
        get => row.Nombre;
        set { row.Nombre = value; OnPropertyChanged(); }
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
        AddArtefactoCommand = new RelayCommand(AddArtefacto, () => selectedCircuito != null && CanEdit && !string.IsNullOrWhiteSpace(NuevoArtefactoNombre));
        RemoveArtefactoCommand = new RelayCommand<ArtefactoScRowVm>(RemoveArtefacto, a => a != null && CanEdit);
        ApplyCommand = new RelayCommand(ApplyChanges, () => HasPendingChanges && CanEdit);
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());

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
        set => SetProperty(ref selectedCircuito, value);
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
    /// Circuitos del tablero seleccionado, filtrados por piso cuando el usuario elige uno.
    /// Interpreta rangos del tipo "-1 al 12" y pisos individuales como "1".
    /// </summary>
    public IEnumerable<CircuitoScRowVm> CircuitosFiltrados
    {
        get
        {
            if (pisoFiltro == TodosPisos || string.IsNullOrEmpty(pisoFiltro))
                return Circuitos;

            // Extrae el número del filtro seleccionado (ej: "Piso -1" → -1, "Piso 12" → 12)
            var pisoStr = pisoFiltro.Replace("Piso ", "").Trim();
            if (!int.TryParse(pisoStr, out int pisoNum))
                return Circuitos;

            return Circuitos.Where(c => CircuitoCubrePiso(c.Ubicacion, pisoNum));
        }
    }

    private static bool CircuitoCubrePiso(string ubicacion, int piso)
    {
        if (string.IsNullOrWhiteSpace(ubicacion)) return true;

        // Rango: "-1 al 12", "1 al 5", etc.
        var match = System.Text.RegularExpressions.Regex.Match(
            ubicacion, @"(-?\d+)\s+al\s+(-?\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success &&
            int.TryParse(match.Groups[1].Value, out int desde) &&
            int.TryParse(match.Groups[2].Value, out int hasta))
            return piso >= Math.Min(desde, hasta) && piso <= Math.Max(desde, hasta);

        // Piso individual
        if (int.TryParse(ubicacion.Trim(), out int pisoCuadro))
            return pisoCuadro == piso;

        return true; // texto libre no numérico → siempre visible
    }

    private void RefreshPisosDisponibles()
    {
        var pisoActual = pisoFiltro;
        PisosDisponibles.Clear();
        PisosDisponibles.Add(TodosPisos);

        var pisos = new SortedSet<int>();
        foreach (var c in Circuitos)
        {
            var ub = c.Ubicacion;
            if (string.IsNullOrWhiteSpace(ub)) continue;

            var match = System.Text.RegularExpressions.Regex.Match(
                ub, @"(-?\d+)\s+al\s+(-?\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success &&
                int.TryParse(match.Groups[1].Value, out int desde) &&
                int.TryParse(match.Groups[2].Value, out int hasta))
            {
                for (int p = Math.Min(desde, hasta); p <= Math.Max(desde, hasta); p++)
                    pisos.Add(p);
            }
            else if (int.TryParse(ub.Trim(), out int pisoCuadro))
            {
                pisos.Add(pisoCuadro);
            }
        }
        foreach (var p in pisos)
            PisosDisponibles.Add($"Piso {p}");

        pisoFiltro = PisosDisponibles.Contains(pisoActual) ? pisoActual : TodosPisos;
        OnPropertyChanged(nameof(PisoFiltro));
        OnPropertyChanged(nameof(CircuitosFiltrados));
    }

    public bool CanEdit => !session.IsReadOnly;
    public bool IsGridReadOnly => session.IsReadOnly;
    public bool HasPendingChanges { get; private set; }


    public ICommand AddCuadroCommand { get; }
    public ICommand RemoveCuadroCommand { get; }
    public ICommand AddCircuitoCommand { get; }
    public ICommand RemoveCircuitoCommand { get; }
    public ICommand AddArtefactoCommand { get; }
    public ICommand RemoveArtefactoCommand { get; }
    public ICommand ApplyCommand { get; }
    public ICommand OpenProjectCommand { get; }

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
            Cuadros.Add(new CuadroScRowVm(cuadro));

        if (Cuadros.Count == 0)
            EnsureDefaultCuadro();

        SelectedCuadro = Cuadros.FirstOrDefault();
        StatusMessage = $"{Cuadros.Count} tablero(s) SC · {session.CubicacionSC.Sum(c => c.Circuitos.Count)} circuitos";
        HasPendingChanges = false;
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
        Cuadros.Add(new CuadroScRowVm(cuadro));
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
            Circuitos.Add(new CircuitoScRowVm(circuito, Config, selectedCuadro.NotifyCircuitosActivosChanged));

        RefreshPisosDisponibles();
    }

    private void AddCuadro()
    {
        var cuadro = new CuadroCargaSCRow { Nombre = $"TDA SC {Cuadros.Count + 1}" };
        session.CubicacionSC.Add(cuadro);
        var vm = new CuadroScRowVm(cuadro);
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

        var circuito = new CircuitoSCRow
        {
            Numero = cuadro.Circuitos.Count == 0 ? 1 : cuadro.Circuitos.Max(c => c.Numero) + 1,
            Descripcion = "Circuito nuevo"
        };
        cuadro.Circuitos.Add(circuito);
        var vm = new CircuitoScRowVm(circuito, Config, selectedCuadro.NotifyCircuitosActivosChanged);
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
    }
}

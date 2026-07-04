using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.CubicacionSc;

public sealed class CircuitoScRowVm : ViewModelBase
{
    private readonly CircuitoSCRow row;

    public CircuitoScRowVm(CircuitoSCRow row) => this.row = row;

    public string Id => row.Id;

    public int Numero
    {
        get => row.Numero;
        set { row.Numero = value; OnPropertyChanged(); }
    }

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

    public string Estado
    {
        get => row.Estado;
        set { row.Estado = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDerivacion)); OnPropertyChanged(nameof(LargoDistribucion)); }
    }

    public decimal DistanciaTablero
    {
        get => row.DistanciaTablero;
        set { row.DistanciaTablero = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDerivacion)); }
    }

    public decimal LargoCircuito
    {
        get => row.LargoCircuito;
        set { row.LargoCircuito = value; OnPropertyChanged(); OnPropertyChanged(nameof(LargoDistribucion)); OnPropertyChanged(nameof(LargoTuberia)); }
    }

    public string TipoTuberia
    {
        get => row.TipoTuberia;
        set { row.TipoTuberia = value; OnPropertyChanged(); }
    }

    public string SeccionTuberia
    {
        get => row.SeccionTuberia;
        set { row.SeccionTuberia = value; OnPropertyChanged(); }
    }

    public decimal LargoDerivacion => row.LargoDerivacion;
    public decimal LargoDistribucion => row.LargoDistribucion;
    public decimal LargoTuberia => row.LargoTuberia;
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
}

public sealed class CubicacionScViewModel : ViewModelBase, IRefreshablePage, IPageWithPendingChanges, IDisposable
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private readonly BudgetProjectSession session;
    private readonly EventHandler<ProjectSessionChangedEventArgs> sessionChangedHandler;
    private CuadroScRowVm? selectedCuadro;
    private CircuitoScRowVm? selectedCircuito;
    private bool showEmptyState = true;
    private string statusMessage = "";

    public CubicacionScViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        session = host.Session;

        AddCuadroCommand = new RelayCommand(AddCuadro, () => !showEmptyState && CanEdit);
        RemoveCuadroCommand = new RelayCommand(RemoveCuadro, () => selectedCuadro != null && CanEdit);
        AddCircuitoCommand = new RelayCommand(AddCircuito, () => selectedCuadro != null && CanEdit);
        RemoveCircuitoCommand = new RelayCommand(RemoveCircuito, () => selectedCircuito != null && CanEdit);
        ApplyCommand = new RelayCommand(ApplyChanges, () => HasPendingChanges && CanEdit);
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());

        sessionChangedHandler = (_, _) => System.Windows.Application.Current?.Dispatcher.InvokeAsync(Refresh);
        session.Changed += sessionChangedHandler;
        Refresh();
    }

    // session (host.Session) es un singleton de toda la app: sin desuscribirse, cada ciclo de
    // cerrar/abrir proyecto que recrea esta pantalla deja la instancia vieja retenida para
    // siempre por session.Changed.
    public void Dispose() => session.Changed -= sessionChangedHandler;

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

    public bool CanEdit => !session.IsReadOnly;
    public bool IsGridReadOnly => session.IsReadOnly;
    public bool HasPendingChanges { get; private set; }

    public ICommand AddCuadroCommand { get; }
    public ICommand RemoveCuadroCommand { get; }
    public ICommand AddCircuitoCommand { get; }
    public ICommand RemoveCircuitoCommand { get; }
    public ICommand ApplyCommand { get; }
    public ICommand OpenProjectCommand { get; }

    public void Refresh()
    {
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
            return;

        var cuadro = session.CubicacionSC.FirstOrDefault(c => c.Id == selectedCuadro.Id);
        if (cuadro == null)
            return;

        foreach (var circuito in cuadro.Circuitos.OrderBy(c => c.Numero))
            Circuitos.Add(new CircuitoScRowVm(circuito));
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
        var vm = new CircuitoScRowVm(circuito);
        Circuitos.Add(vm);
        SelectedCircuito = vm;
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

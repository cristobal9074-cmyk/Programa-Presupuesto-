using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed partial class CubicacionViewModel : ViewModelBase, IRefreshablePage, IPageWithPendingChanges, IDisposable
{
    internal const int MinVisibleRows = 8;

    private readonly BudgetProjectSession session;
    private readonly ICubicacionService cubSvc;
    private readonly ICubicacionTakeoffQueryService querySvc;
    private readonly IProjectRepository repo;
    private readonly IShellNavigationHost shell;
    private readonly IMaterialSearchService materialSearch;
    private readonly WpfAppHost host;
    private readonly CubicacionPresenter cubicacionPresenter;
    private readonly ConjuntoElectricoService conjuntoService;

    private PartidaListItemVm? selectedPartida;
    private string partidaFilter = "";
    private bool isLeftPanelCollapsed;
    private bool isRightPanelCollapsed;
    private bool isLoading;
    private bool hasPendingChanges;
    private string saveStatusText = "Sin cambios";
    private bool hasPendingUndoForEdit;
    // Totales
    private decimal totalMateriales;
    private decimal totalManoObra;
    private decimal totalCostoDirecto;
    private decimal precioUnitario;
    private decimal totalPartida;

    // Panel contextual
    public CubicacionRightPanelVm RightPanel { get; }

    public CubicacionViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        cubicacionPresenter = host.Cubicacion;
        session = host.Session;
        cubSvc = host.Services.Cubicacion;
        querySvc = host.Services.CubicacionTakeoffQuery;
        repo = host.Services.ProjectRepository;
        materialSearch = host.Services.MaterialSearch;
        conjuntoService = new ConjuntoElectricoService();

        RightPanel = new CubicacionRightPanelVm(session, this);
        Partidas = new ObservableCollection<PartidaListItemVm>();
        Rows = new ObservableCollection<CubicacionRowVm>();
        FilteredPartidas = new ObservableCollection<PartidaListItemVm>();

        AddRowCommand = new RelayCommand(() => AddRow(), () => CanEdit && SelectedPartida?.EsPartida == true);
        DeleteRowCommand = new RelayCommand(() => DeleteSelectedRows(), () => CanEdit && (Rows.Any(r => r.IsSelected) || SelectedRow != null));
        DuplicateRowCommand = new RelayCommand(() => DuplicateSelectedRow(), () => CanEdit && (Rows.Any(r => r.IsSelected) || SelectedRow != null));
        SaveCommand = new RelayCommand(async () => await SaveAsync(), () => !session.IsReadOnly);
        CollapseLeftPanelCommand = new RelayCommand(() => IsLeftPanelCollapsed = !IsLeftPanelCollapsed);
        CollapseRightPanelCommand = new RelayCommand(() => IsRightPanelCollapsed = !IsRightPanelCollapsed);
        ApplyMaterialCommand = new RelayCommand<MaterialRow>(m => ApplyMaterial(m), m => m != null && CanEdit && SelectedPartida?.EsPartida == true);
        MoveRowUpCommand = new RelayCommand(() => MoveSelectedRow(-1), () => CanEdit && CanMoveRow(-1));
        MoveRowDownCommand = new RelayCommand(() => MoveSelectedRow(1), () => CanEdit && CanMoveRow(1));
        AplicarConjuntoCommand = new RelayCommand(AplicarConjunto, () => CanEdit && SelectedPartida?.EsPartida == true && session.ConjuntosElectricos.Count > 0);

        InitializeSectorMatrix();
        LoadPartidas();
        InitializeSessionHandlers();

        // Diferir la selección inicial al siguiente frame de render para que el clic en la
        // pestaña sea inmediatamente responsivo en lugar de bloquear el hilo UI.
        var nav = session.PendingTakeoffNavigation;
        _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (nav != null)
            {
                var target = Partidas.FirstOrDefault(p => string.Equals(p.Id, nav.ItemId, StringComparison.OrdinalIgnoreCase));
                if (target != null)
                    SelectPartida(target);
                else
                    SelectFirstPartida();
                session.PendingTakeoffNavigation = null;
            }
            else
            {
                SelectFirstPartida();
            }
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    partial void InitializeSessionHandlers();

    public ObservableCollection<PartidaListItemVm> Partidas { get; }
    public ObservableCollection<PartidaListItemVm> FilteredPartidas { get; }
    public ObservableCollection<CubicacionRowVm> Rows { get; }

    public PartidaListItemVm? SelectedPartida
    {
        get => selectedPartida;
        set
        {
            if (ReferenceEquals(selectedPartida, value)) return;
            if (selectedPartida != null) selectedPartida.IsActiva = false;
            selectedPartida = value;
            if (selectedPartida != null) selectedPartida.IsActiva = true;
            OnPropertyChanged(nameof(SelectedPartida));
            OnPropertyChanged(nameof(PartidaCodigo));
            OnPropertyChanged(nameof(PartidaDescripcion));
            OnPropertyChanged(nameof(PartidaUnidad));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(HasPartida));
            OnPropertyChanged(nameof(IsReadOnly));
            NotifyCubicacionSummaryChanged();
            LoadCubicacionRows();
        }
    }

    private CubicacionRowVm? selectedRow;
    public CubicacionRowVm? SelectedRow
    {
        get => selectedRow;
        set
        {
            if (SetProperty(ref selectedRow, value))
            {
                RightPanel.LoadRow(value);
                UpdateFormulaBar();
            }
        }
    }

    public string PartidaFilter
    {
        get => partidaFilter;
        set
        {
            if (SetProperty(ref partidaFilter, value))
                ApplyFilter();
        }
    }

    public bool IsLeftPanelCollapsed
    {
        get => isLeftPanelCollapsed;
        set => SetProperty(ref isLeftPanelCollapsed, value);
    }

    public bool IsRightPanelCollapsed
    {
        get => isRightPanelCollapsed;
        set => SetProperty(ref isRightPanelCollapsed, value);
    }

    public bool IsLoading
    {
        get => isLoading;
        private set
        {
            if (SetProperty(ref isLoading, value))
                OnPropertyChanged(nameof(IsEmpty));
        }
    }

    public bool IsEmpty => !isLoading && SelectedPartida?.EsPartida == true && !Rows.Any(r => r.HasContent);
    public bool HasPartida => SelectedPartida?.EsPartida == true;
    public bool IsReadOnly => session.IsReadOnly || SelectedPartida?.ExcluidoCubicacion == true;

    private bool CanEdit => !session.IsReadOnly && SelectedPartida?.ExcluidoCubicacion != true;

    public bool HasPendingChanges
    {
        get => hasPendingChanges;
        private set => SetProperty(ref hasPendingChanges, value);
    }

    public string SaveStatusText
    {
        get => saveStatusText;
        private set => SetProperty(ref saveStatusText, value);
    }

    public string PartidaEstadoText => !HasPartida
        ? "Sin partida seleccionada"
        : SelectedPartida?.ExcluidoCubicacion == true
            ? "Excluida de cubicación"
            : (SelectedPartida?.TieneCubicacion == true ? "Partida cubicada" : "Partida vacía");

    public string PartidaResumenText => !HasPartida
        ? "Seleccione una partida para ver el detalle"
        : $"{Rows.Count(r => r.HasContent):N0} recursos · {TotalPartida:N4} UF";

    public string PartidaCodigo => selectedPartida?.Codigo ?? "";
    public string PartidaDescripcion => selectedPartida?.Descripcion ?? "";
    public string PartidaUnidad => selectedPartida?.Unidad ?? "";

    // Totales
    public decimal TotalMateriales { get => totalMateriales; private set => SetProperty(ref totalMateriales, value); }
    public decimal TotalManoObra { get => totalManoObra; private set => SetProperty(ref totalManoObra, value); }
    public decimal TotalCostoDirecto { get => totalCostoDirecto; private set => SetProperty(ref totalCostoDirecto, value); }
    public decimal PrecioUnitario { get => precioUnitario; private set => SetProperty(ref precioUnitario, value); }
    public decimal TotalPartida { get => totalPartida; private set => SetProperty(ref totalPartida, value); }

    // Comandos
    public ICommand AddRowCommand { get; }
    public ICommand DeleteRowCommand { get; }
    public ICommand DuplicateRowCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CollapseLeftPanelCommand { get; }
    public ICommand CollapseRightPanelCommand { get; }
    public ICommand ApplyMaterialCommand { get; }
    public ICommand MoveRowUpCommand { get; }
    public ICommand MoveRowDownCommand { get; }
    public ICommand AplicarConjuntoCommand { get; }

    // IRefreshablePage
    public void Refresh()
    {
        LoadPartidas();
        var prev = selectedPartida;
        _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            if (prev != null)
            {
                var still = Partidas.FirstOrDefault(p => p.Id == prev.Id);
                if (still != null) { selectedPartida = null; SelectedPartida = still; }
                else SelectFirstPartida();
            }
            else SelectFirstPartida();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // IPageWithPendingChanges
    bool IPageWithPendingChanges.HasPendingChanges => hasPendingChanges;
    bool IPageWithPendingChanges.TryDiscardChanges() { MarkClean(); return true; }

}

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

    // ─── Carga ──────────────────────────────────────────────────────────────

    private void LoadPartidas()
    {
        Partidas.Clear();
        FilteredPartidas.Clear();

        // Precalcular conteos O(n) en vez de O(n*m) para evitar congelamiento en proyectos grandes.
        var countByItemId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in session.Cubicacion)
        {
            if (string.IsNullOrWhiteSpace(r.ItemId)) continue;
            if (!string.IsNullOrWhiteSpace(r.Codigo) || r.Cantidad != 0m)
            {
                countByItemId.TryGetValue(r.ItemId, out int current);
                countByItemId[r.ItemId] = current + 1;
            }
        }

        foreach (var item in session.Itemizado)
        {
            if (item.EsTitulo)
            {
                Partidas.Add(new PartidaListItemVm(item, 0));
                continue;
            }

            int count = countByItemId.GetValueOrDefault(item.Id ?? "", 0);
            Partidas.Add(new PartidaListItemVm(item, count));
        }
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        FilteredPartidas.Clear();
        string f = (partidaFilter ?? "").Trim().ToLowerInvariant();
        foreach (var p in Partidas)
        {
            bool match = string.IsNullOrEmpty(f)
                || p.Descripcion.Contains(f, StringComparison.OrdinalIgnoreCase)
                || p.Codigo.Contains(f, StringComparison.OrdinalIgnoreCase);
            if (match) FilteredPartidas.Add(p);
        }
    }

    private void SelectFirstPartida()
    {
        var first = Partidas.FirstOrDefault(p => p.EsPartida && !p.ExcluidoCubicacion)
            ?? Partidas.FirstOrDefault(p => p.EsPartida);
        if (first != null) SelectPartida(first);
    }

    public void SelectPartida(PartidaListItemVm partida)
    {
        SelectedPartida = partida;
        if (session.PendingTakeoffNavigation != null
            && string.Equals(session.PendingTakeoffNavigation.ItemId, partida.Id, StringComparison.OrdinalIgnoreCase))
        {
            session.PendingTakeoffNavigation = null;
        }
    }

    private void LoadCubicacionRows()
    {
        Rows.Clear();
        SelectedRow = null;
        FormulaBarText = "";
        NotifyCubicacionSummaryChanged();

        if (selectedPartida == null || !selectedPartida.EsPartida)
        {
            OnPropertyChanged(nameof(IsEmpty));
            ScheduleRefreshTotals();
            return;
        }

        hasPendingUndoForEdit = false;
        IsLoading = true;

        // Recalcular fórmulas solo de esta partida antes de mostrar (RecalculateAll recorría
        // todo el proyecto y podía congelar la UI en proyectos grandes).
        querySvc.RecalculateForItem(session, selectedPartida.Id);

        var sourceRows = cubSvc.GetRowsForItem(session.Cubicacion, selectedPartida.Id);
        foreach (var r in sourceRows)
        {
            var vm = new CubicacionRowVm(r);
            InitializeSectorRow(vm);
            Rows.Add(vm);
        }

        // Casillas visuales estilo Excel — no persistir en sesión hasta que el usuario edite.
        while (Rows.Count < MinVisibleRows)
        {
            var row = new CubicacionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                ItemId = selectedPartida.Id,
                Tipo = "MAT",
                Area = "General"
            };

            var vm = new CubicacionRowVm(row, isSessionBacked: false);
            InitializeSectorRow(vm);
            Rows.Add(vm);
        }

        ValidateRows();
        IsLoading = false;
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        ScheduleRefreshTotals();
        UpdatePartidaCount(selectedPartida);
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        RefreshSectorWindow();
    }

    // ─── Acciones ───────────────────────────────────────────────────────────

    private void AddRow()
    {
        if (!CanEdit || selectedPartida == null || !selectedPartida.EsPartida) return;

        host.UndoService.PushUndoPoint(session, $"Agregar recurso");

        var row = new CubicacionRow
        {
            Id = Guid.NewGuid().ToString("N"),
            ItemId = selectedPartida.Id,
            Tipo = "MAT",
            Area = "General"
        };
        session.Cubicacion.Add(row);

        var vm = new CubicacionRowVm(row);
        Rows.Add(vm);
        SelectedRow = vm;
        hasPendingUndoForEdit = false;
        MarkDirty();
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
    }

    private void DeleteSelectedRows()
    {
        if (!CanEdit)
            return;
        var toDelete = Rows.Where(r => r.IsSelected).ToList();
        if (toDelete.Count == 0 && SelectedRow != null)
            toDelete.Add(SelectedRow);

        toDelete = toDelete.Where(r => r.IsSessionBacked || r.HasContent).Distinct().ToList();
        if (toDelete.Count == 0)
            return;

        string msg = toDelete.Count == 1
            ? $"¿Eliminar el recurso '{toDelete[0].Descripcion}'?"
            : $"¿Eliminar {toDelete.Count} recursos seleccionados?";

        if (!WpfDialogService.Confirm("Eliminar recursos", msg, isWarning: true))
            return;

        host.UndoService.PushUndoPoint(session, $"Eliminar {toDelete.Count} recurso(s)");

        foreach (var vm in toDelete)
        {
            if (vm.IsSessionBacked)
                cubicacionPresenter.DeleteRows([vm.Id]);

            Rows.Remove(vm);
        }

        EnsurePaddingRows();

        if (ReferenceEquals(SelectedRow, null) || toDelete.Contains(SelectedRow))
            SelectedRow = Rows.FirstOrDefault();

        hasPendingUndoForEdit = false;
        MarkDirty();
        ScheduleRefreshTotals();
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
    }

    private void DuplicateSelectedRow()
    {
        if (!CanEdit)
            return;
        var src = Rows.FirstOrDefault(r => r.IsSelected) ?? SelectedRow;
        if (src == null || selectedPartida == null) return;

        host.UndoService.PushUndoPoint(session, $"Duplicar {src.Codigo}");

        var clone = cubSvc.CloneRowForItem(src.Source, selectedPartida.Id);
        int idx = session.Cubicacion.IndexOf(src.Source);
        session.Cubicacion.Insert(idx + 1, clone);

        var cloneVm = new CubicacionRowVm(clone);
        InitializeSectorRow(cloneVm);
        int vmIdx = Rows.IndexOf(src);
        Rows.Insert(vmIdx + 1, cloneVm);
        SelectedRow = cloneVm;
        hasPendingUndoForEdit = false;
        MarkDirty();
        ScheduleRefreshTotals();
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
    }

    private void MoveSelectedRow(int direction)
    {
        if (!CanEdit)
            return;
        var src = SelectedRow;
        if (src == null || selectedPartida == null) return;

        int vmIdx = Rows.IndexOf(src);
        int newVmIdx = vmIdx + direction;
        if (newVmIdx < 0 || newVmIdx >= Rows.Count) return;

        host.UndoService.PushUndoPoint(session, $"Mover {src.Codigo}");

        // Intercambiar posiciones solo entre índices globales que pertenecen a esta partida:
        // AddRow siempre agrega al final de session.Cubicacion, por lo que las filas de una
        // misma partida no son necesariamente contiguas en la lista global. Intercambiar con
        // el vecino global directo (en vez del vecino dentro de la partida) podía no mover nada
        // en términos del orden persistido y revertirse silenciosamente al recargar.
        var partidaIndices = new List<int>();
        for (int i = 0; i < session.Cubicacion.Count; i++)
        {
            if (string.Equals(session.Cubicacion[i].ItemId, selectedPartida.Id, StringComparison.OrdinalIgnoreCase))
                partidaIndices.Add(i);
        }
        int posInPartida = partidaIndices.IndexOf(session.Cubicacion.IndexOf(src.Source));
        int newPosInPartida = posInPartida + direction;
        if (posInPartida < 0 || newPosInPartida < 0 || newPosInPartida >= partidaIndices.Count) return;

        int sessionIdx = partidaIndices[posInPartida];
        int swapWithIdx = partidaIndices[newPosInPartida];
        (session.Cubicacion[sessionIdx], session.Cubicacion[swapWithIdx]) =
            (session.Cubicacion[swapWithIdx], session.Cubicacion[sessionIdx]);

        Rows.RemoveAt(vmIdx);
        Rows.Insert(newVmIdx, src);
        // SelectedRow ya apuntaba a src (misma referencia): el setter no vuelve a disparar
        // RightPanel.LoadRow por igualdad de referencia, así que se refresca explícitamente
        // (relevante para el comentario de celda, cuya posición visual pudo cambiar).
        SelectedRow = src;
        RightPanel.LoadRow(src);
        hasPendingUndoForEdit = false;
        MarkDirty();
    }

    private bool CanMoveRow(int direction)
    {
        if (SelectedRow == null) return false;
        int idx = Rows.IndexOf(SelectedRow);
        return direction == -1 ? idx > 0 : idx < Rows.Count - 1;
    }

    private void ApplyMaterial(MaterialRow? material)
    {
        if (!CanEdit || material == null || SelectedRow == null) return;
        host.UndoService.PushUndoPoint(session, $"Aplicar material {material.Codigo}");
        cubSvc.ApplyMaterial(SelectedRow.Source, material);
        SelectedRow.Codigo = material.Codigo;
        SelectedRow.Descripcion = material.Descripcion;
        SelectedRow.Unidad = material.Unidad;
        SelectedRow.MatUf = material.MatUf;
        SelectedRow.MoUf = material.MoUf;
        SelectedRow.Tipo = string.Equals(material.Categoria, "Equipo", StringComparison.OrdinalIgnoreCase) ? "EQ" : "MAT";
        AutocompleteVisible = false;
        RightPanel.LoadRow(SelectedRow);
        ScheduleRefreshTotals();
        ValidateRows();
        MarkDirty();
        NotifyCubicacionSummaryChanged();
    }

    // ─── Pegado Excel ───────────────────────────────────────────────────────

    public CubicacionClipboardParseResult ParseClipboardText(string text)
        => CubicacionClipboardService.ParseExcelText(text);

    public void ApplyClipboardRows(IEnumerable<CubicacionClipboardRow> rows)
    {
        if (session.IsReadOnly || selectedPartida == null || !selectedPartida.EsPartida) return;

        host.UndoService.PushUndoPoint(session, $"Pegar {rows.Count(r => !r.IsRejected)} recurso(s)");

        foreach (var cr in rows.Where(r => !r.IsRejected))
        {
            var row = new CubicacionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                ItemId = selectedPartida.Id,
                Tipo = "MAT",
                Area = "General",
                Codigo = cr.Codigo ?? "",
                Descripcion = cr.Descripcion ?? "",
                Unidad = cr.Unidad ?? "",
                Cantidad = CubicacionClipboardService.ParseCantidad(cr.CantidadRaw)
            };

            if (!string.IsNullOrWhiteSpace(cr.CantidadRaw) &&
                QuantityFormulaService.IsFormulaLike(cr.CantidadRaw))
            {
                row.TotalExpression = cr.CantidadRaw;
                row.Cantidad = querySvc.EvaluateStoredExpressions(session, row);
            }

            session.Cubicacion.Add(row);
            var vm = new CubicacionRowVm(row);
            InitializeSectorRow(vm);
            Rows.Add(vm);
        }

        MarkDirty();
        ScheduleRefreshTotals();
        OnPropertyChanged(nameof(IsEmpty));
        NotifyCubicacionSummaryChanged();
        UpdatePartidaCount(selectedPartida);
        ValidateRows();
    }

    // ─── Totales ────────────────────────────────────────────────────────────

    public void RefreshTotals()
    {
        if (selectedPartida == null || !selectedPartida.EsPartida)
        {
            TotalMateriales = 0; TotalManoObra = 0;
            TotalCostoDirecto = 0; PrecioUnitario = 0; TotalPartida = 0;
            return;
        }

        var totals = cubicacionPresenter.CalculatePartidaTotals(
            selectedPartida.Id,
            Rows.Where(IsRowRelevantForTotals).Select(r => r.Source).ToList());

        TotalMateriales = totals.Materiales;
        TotalManoObra = totals.ManoObra;
        TotalCostoDirecto = totals.CostoDirecto;
        PrecioUnitario = totals.PrecioUnitario;
        TotalPartida = totals.TotalPartida;
    }

    // Compartido con RefreshTotalsAsync (Totals.cs) para que ambos caminos calculen sobre el mismo
    // conjunto de filas y no den totales distintos según cuál se dispare.
    internal static bool IsRowRelevantForTotals(CubicacionRowVm r) =>
        !string.IsNullOrWhiteSpace(r.Codigo) || !string.IsNullOrWhiteSpace(r.Descripcion)
        || r.Cantidad != 0m || r.MatUf != 0m || r.MoUf != 0m;

    // ─── Guardado ───────────────────────────────────────────────────────────

    public async Task SaveAsync()
    {
        if (!host.ProjectWorkspace.HasOpenProject) return;
        if (session.IsReadOnly)
        {
            WpfDialogService.Warning("Guardar", "El proyecto está en solo lectura. Abra una copia escribible para guardar cambios.");
            return;
        }
        SaveStatusText = "Guardando…";
        try
        {
            await host.ProjectWorkspace.SaveAsync();
            MarkClean();
            shell.RefreshChrome();
        }
        catch (Exception ex)
        {
            SaveStatusText = "No se pudo guardar. Reintenta y, si persiste, revisa el log para identificar el problema.";
            WpfDialogService.Error("Guardar", OperationFailureMessages.ToUserMessage(ex));
        }
    }

    private void MarkDirty()
    {
        if (session.IsReadOnly)
            return;
        HasPendingChanges = true;
        SaveStatusText = "Cambios sin guardar";
        NotifyCubicacionSummaryChanged();
        session.MarkDirty("cubicacion");
    }

    private void MarkClean()
    {
        HasPendingChanges = false;
        SaveStatusText = "Guardado";
        NotifyCubicacionSummaryChanged();
    }

    private void NotifyCubicacionSummaryChanged()
    {
        OnPropertyChanged(nameof(PartidaEstadoText));
        OnPropertyChanged(nameof(PartidaResumenText));
    }

    private void UpdatePartidaCount(PartidaListItemVm? partida)
    {
        if (partida == null || !ReferenceEquals(partida, selectedPartida)) return;
        // Rows ya está filtrado a la partida activa, evita re-escanear toda la sesión.
        partida.RecursoCount = Rows.Count(r => r.HasContent);
    }

    // ─── Validación ─────────────────────────────────────────────────────────

    public void ValidateRows()
    {
        foreach (var row in Rows)
        {
            var validation = cubicacionPresenter.ValidateRow(row.Source);
            row.ApplyCellValidation(validation.CodigoError, null, validation.CantidadError, null, null);
            row.HasError = validation.HasError;
            row.ErrorMessage = validation.ErrorMessage;
        }
    }

    // ─── Métodos invocados desde el code-behind ─────────────────────────────

    public void OnRowEdited(CubicacionRowVm row)
    {
        if (session.IsReadOnly)
            return;
        EnsureRowInSession(row);
        if (!hasPendingUndoForEdit)
        {
            host.UndoService.PushUndoPoint(session, $"Editar {row.Codigo}");
            hasPendingUndoForEdit = true;
        }
        row.RefreshDisplayProperties();
        cubicacionPresenter.AfterRowEdited(row.Source);
        if (ReferenceEquals(SelectedRow, row))
            RightPanel.LoadRow(row);
        ScheduleRefreshTotals();
        ValidateRows();
        UpdatePartidaCount(selectedPartida);
        NotifyCubicacionSummaryChanged();
        MarkDirty();
        OnPropertyChanged(nameof(IsEmpty));
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    // ─── Aplicar conjunto eléctrico ──────────────────────────────────────────
    private void AplicarConjunto()
    {
        if (session.IsReadOnly || selectedPartida == null || !selectedPartida.EsPartida) return;
        if (session.ConjuntosElectricos.Count == 0)
        {
            Infrastructure.WpfDialogService.Info("Sin conjuntos", "No hay conjuntos eléctricos definidos en este proyecto.");
            return;
        }

        var dialog = new ConjuntoPickerDialog(session.ConjuntosElectricos);
        if (dialog.ShowDialog() != true || dialog.SelectedConjunto == null) return;

        var partida = session.Itemizado.FirstOrDefault(i =>
            string.Equals(i.Id, selectedPartida.Id, StringComparison.OrdinalIgnoreCase));
        if (partida == null) return;

        host.UndoService.PushUndoPoint(session, $"Aplicar conjunto eléctrico");

        if (dialog.Reemplazar)
            cubicacionPresenter.DeleteRows(
                session.Cubicacion
                    .Where(c => string.Equals(c.ItemId, selectedPartida.Id, StringComparison.OrdinalIgnoreCase))
                    .Select(c => c.Id)
                    .ToList());

        var result = conjuntoService.ExpandToCubicacion(dialog.SelectedConjunto, partida, session.Materiales);
        foreach (var row in result.Rows)
            session.Cubicacion.Add(row);

        session.MarkDirty("cubicacion");
        LoadCubicacionRows();

        if (result.Warnings.Count > 0)
            Infrastructure.WpfDialogService.Info("Conjunto aplicado con advertencias",
                string.Join("\n", result.Warnings));
    }

    internal void SyncGridRowSelection(IEnumerable<CubicacionRowVm> selected)
    {
        var set = selected.ToHashSet();
        foreach (var row in Rows)
            row.IsSelected = set.Contains(row);

        if (set.Count == 0 && SelectedRow != null)
            SelectedRow.IsSelected = true;

        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    private void EnsureRowInSession(CubicacionRowVm row)
    {
        if (row.IsSessionBacked)
            return;

        if (!session.Cubicacion.Contains(row.Source))
            session.Cubicacion.Add(row.Source);

        row.IsSessionBacked = true;
    }

    private void EnsurePaddingRows()
    {
        if (selectedPartida == null || !selectedPartida.EsPartida)
            return;

        while (Rows.Count < MinVisibleRows)
        {
            var row = new CubicacionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                ItemId = selectedPartida.Id,
                Tipo = "MAT",
                Area = "General"
            };

            var vm = new CubicacionRowVm(row, isSessionBacked: false);
            InitializeSectorRow(vm);
            Rows.Add(vm);
        }
    }
}

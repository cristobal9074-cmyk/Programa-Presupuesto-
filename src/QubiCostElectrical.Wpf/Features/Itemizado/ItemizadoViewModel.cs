using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public sealed partial class ItemizadoViewModel : ViewModelBase, IRefreshablePage, IDisposable
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private readonly ItemizadoPresenter presenter;
    private readonly IItemizadoWorkspaceService workspace;
    private readonly ItemizadoImportCoordinator importCoordinator;
    private readonly List<ItemizadoRowVm> allRows = new();
    private readonly Dictionary<string, ItemizadoRowVm> rowsById = new(StringComparer.OrdinalIgnoreCase);
    private ICollectionView? rowsView;
    private ItemizadoRowVm? selectedRow;
    private ItemizadoFilterMode filterMode = ItemizadoFilterMode.Todos;
    private string searchText = "";
    private string debouncedSearchText = "";
    private DispatcherTimer? searchDebounceTimer;
    private bool showEmptyState = true;
    private bool showEmptyItemizado;
    private string headerSubtitle = "";
    private string saveStateLabel = "";
    private string statusMessage = "";
    private string summaryPartidas = "0";
    private string summaryCompletas = "0";
    private string summaryIncompletas = "0";
    private string summarySinPrecio = "0";
    private string summaryStripText = "";
    private string filteredCountLabel = "";
    private List<ItemizadoRowPresentation>? filterPresentationCache;
    private string? pendingSelectionId;
    private readonly Dictionary<string, decimal> costTotalsByItem = new(StringComparer.OrdinalIgnoreCase);
    private bool hasPendingUndoForEdit;
    private readonly HashSet<ItemizadoRowVm> wiredRows = new();
    private EventHandler<ProjectSessionChangedEventArgs>? sessionChangedHandler;
    private EventHandler<ProjectSessionChangedEventArgs>? sessionSavedHandler;

    public ItemizadoViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        presenter = host.Itemizado;
        workspace = host.ItemizadoWorkspace;
        importCoordinator = new ItemizadoImportCoordinator(presenter);
        rowsView = CollectionViewSource.GetDefaultView(Rows);
        rowsView.Filter = FilterRow;

        searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        searchDebounceTimer.Tick += OnSearchDebounceTick;

        ImportExcelCommand = new RelayCommand(() => _ = ImportExcelAsync(), () => !ShowEmptyState && !host.Session.IsReadOnly);
        PasteExcelCommand = new RelayCommand(() => _ = PasteFromClipboardAsync(), () => !ShowEmptyState && !host.Session.IsReadOnly);
        AddPartidaCommand = new RelayCommand(AddPartida, () => !ShowEmptyState && !host.Session.IsReadOnly);
        AddTitleCommand = new RelayCommand(AddTitle, () => !ShowEmptyState && !host.Session.IsReadOnly);
        CubicarCommand = new RelayCommand(() => _ = CubicarSelectedAsync(), CanCubicar);
        MoveUpCommand = new RelayCommand(MoveUp, () => HasSelection && !host.Session.IsReadOnly);
        MoveDownCommand = new RelayCommand(MoveDown, () => HasSelection && !host.Session.IsReadOnly);
        DuplicateCommand = new RelayCommand(DuplicateSelected, CanDuplicate);
        DeleteCommand = new RelayCommand(DeleteSelected, () => HasSelection && !host.Session.IsReadOnly);
        ClearAllCommand = new RelayCommand(ClearAll, () => !ShowEmptyState && !ShowEmptyItemizado && !host.Session.IsReadOnly);
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
        SetFilterCommand = new RelayCommand<ItemizadoFilterMode>(mode => FilterMode = mode);
        ClearSearchCommand = new RelayCommand(() => SearchText = "", () => !string.IsNullOrWhiteSpace(SearchText));

        sessionChangedHandler = OnSessionChanged;
        host.Session.Changed += sessionChangedHandler;
        sessionSavedHandler = (_, _) =>
        {
            hasPendingUndoForEdit = false;
            UpdateSaveState();
        };
        host.Session.Saved += sessionSavedHandler;

        Reload(syncOnly: false);
        ProcessPendingShellAction();
    }

    public void Dispose()
    {
        if (sessionChangedHandler != null)
            host.Session.Changed -= sessionChangedHandler;
        if (sessionSavedHandler != null)
            host.Session.Saved -= sessionSavedHandler;
        searchDebounceTimer?.Stop();
        foreach (var vm in wiredRows.ToList())
            UnwireRowVm(vm);
    }

    public string FilteredCountLabel
    {
        get => filteredCountLabel;
        private set => SetProperty(ref filteredCountLabel, value);
    }

    public string CubicarButtonLabel
    {
        get
        {
            int count = GetSelectedPartidaIds().Count;
            return count > 1
                ? $"Cubicar primera partida ({count} marcadas)"
                : "Cubicar partida";
        }
    }

    public ObservableCollection<ItemizadoRowVm> Rows { get; } = new();

    public ICollectionView FilteredRows => rowsView ?? CollectionViewSource.GetDefaultView(Rows);

    public ItemizadoRowVm? SelectedRow
    {
        get => selectedRow;
        set
        {
            if (!SetProperty(ref selectedRow, value))
                return;
            RaiseCommandStates();
        }
    }

    public ItemizadoFilterMode FilterMode
    {
        get => filterMode;
        set
        {
            if (!SetProperty(ref filterMode, value))
                return;
            OnPropertyChanged(nameof(IsFilterTodos));
            OnPropertyChanged(nameof(IsFilterIncompletos));
            OnPropertyChanged(nameof(IsFilterCompletos));
            OnPropertyChanged(nameof(IsFilterSinCubicar));
            OnPropertyChanged(nameof(IsFilterSinPrecio));
            rowsView?.Refresh();
            EnsureSelectionVisible();
            UpdateFilterCounts();
            OnPropertyChanged(nameof(CubicarButtonLabel));
        }
    }

    public bool IsFilterTodos => FilterMode == ItemizadoFilterMode.Todos;
    public bool IsFilterIncompletos => FilterMode == ItemizadoFilterMode.Incompletos;
    public bool IsFilterCompletos => FilterMode == ItemizadoFilterMode.Completos;
    public bool IsFilterSinCubicar => FilterMode == ItemizadoFilterMode.SinCubicar;
    public bool IsFilterSinPrecio => FilterMode == ItemizadoFilterMode.SinPrecio;

    public string SearchText
    {
        get => searchText;
        set
        {
            if (!SetProperty(ref searchText, value))
                return;
            searchDebounceTimer?.Stop();
            searchDebounceTimer?.Start();
        }
    }

    private void OnSearchDebounceTick(object? sender, EventArgs e)
    {
        searchDebounceTimer?.Stop();
        if (debouncedSearchText == searchText)
            return;
        debouncedSearchText = searchText;
        rowsView?.Refresh();
        EnsureSelectionVisible();
        UpdateFilterCounts();
    }

    public bool IsReadOnly => host.Session.IsReadOnly;

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set
        {
            if (!SetProperty(ref showEmptyState, value))
                return;
            RaiseCommandStates();
        }
    }

    public bool ShowEmptyItemizado
    {
        get => showEmptyItemizado;
        private set
        {
            if (!SetProperty(ref showEmptyItemizado, value))
                return;
            RaiseCommandStates();
        }
    }

    public string HeaderSubtitle
    {
        get => headerSubtitle;
        private set => SetProperty(ref headerSubtitle, value);
    }

    public string SaveStateLabel
    {
        get => saveStateLabel;
        private set => SetProperty(ref saveStateLabel, value);
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set
        {
            if (!SetProperty(ref statusMessage, value))
                return;
            OnPropertyChanged(nameof(HasStatusMessage));
        }
    }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public string SummaryPartidas { get => summaryPartidas; private set => SetProperty(ref summaryPartidas, value); }
    public string SummaryCompletas { get => summaryCompletas; private set => SetProperty(ref summaryCompletas, value); }
    public string SummaryIncompletas { get => summaryIncompletas; private set => SetProperty(ref summaryIncompletas, value); }
    public string SummarySinPrecio { get => summarySinPrecio; private set => SetProperty(ref summarySinPrecio, value); }
    public string SummaryStripText { get => summaryStripText; private set => SetProperty(ref summaryStripText, value); }

    public ICommand ImportExcelCommand { get; }
    public ICommand PasteExcelCommand { get; }
    public ICommand AddPartidaCommand { get; }
    public ICommand AddTitleCommand { get; }
    public ICommand CubicarCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand DuplicateCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ClearAllCommand { get; }
    public ICommand OpenProjectCommand { get; }
    public ICommand SetFilterCommand { get; }
    public ICommand ClearSearchCommand { get; }

    private bool HasSelection => IsSelectionVisible && !ShowEmptyState;
    private bool IsSelectionVisible => SelectedRow != null && PassesCurrentFilter(SelectedRow);
    private bool CanEdit => !host.Session.IsReadOnly;

    public void Refresh()
    {
        Reload(syncOnly: false);
        ProcessPendingShellAction();
    }

    public void ProcessPendingShellAction()
    {
        var action = host.Session.PendingItemizadoAction;
        if (action == ItemizadoPendingAction.None)
            return;

        host.Session.PendingItemizadoAction = ItemizadoPendingAction.None;
        if (action == ItemizadoPendingAction.AddPartida)
            AddPartida();
    }

    public void OnCellEdited(string? columnHeader = null, ItemizadoRowVm? editedRow = null)
    {
        if (host.Session.IsReadOnly)
            return;

        if (string.Equals(columnHeader, "Excl. cubic.", StringComparison.OrdinalIgnoreCase))
            return;

        var row = editedRow ?? SelectedRow;
        if (row == null)
            return;

        var peers = host.Session.Itemizado;
        if (string.Equals(columnHeader, "Ítem", StringComparison.OrdinalIgnoreCase))
            row.CommitItemEdit(peers);

        row.ValidateEditableCells(peers);

        if (!hasPendingUndoForEdit)
        {
            host.UndoService.PushUndoPoint(host.Session, "Editar itemizado");
            hasPendingUndoForEdit = true;
        }
        host.Session.MarkDirty("itemizado");
        UpdateSaveState();

        bool needsCostRefresh = string.Equals(columnHeader, "Cantidad", StringComparison.OrdinalIgnoreCase);
        if (needsCostRefresh)
            RefreshPresentation(includeCosts: true);
        else if (string.Equals(columnHeader, "Descripción", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(columnHeader, "Ud.", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(columnHeader, "Ítem", StringComparison.OrdinalIgnoreCase))
        {
            RefreshPresentation(includeCosts: false);
            rowsView?.Refresh();
        }
        else
            rowsView?.Refresh();
    }

    public void HandleDeleteKey()
    {
        if (!HasSelection)
            return;
        DeleteSelected();
    }


    private void OnSessionChanged(object? sender, ProjectSessionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsReadOnly));
        if (e.Scope is "role_access" or "lock_access")
            RaiseCommandStates();
        if (e.Kind == ProjectSessionChangeKind.Cubicacion)
            RefreshPresentation(includeCosts: true);
        else if (e.Kind is ProjectSessionChangeKind.Itemizado or ProjectSessionChangeKind.ProjectInfo)
            RefreshPresentation(includeCosts: false);
    }

    private void Reload(bool syncOnly)
    {
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        if (ShowEmptyState)
        {
            allRows.Clear();
            rowsById.Clear();
            Rows.Clear();
            ShowEmptyItemizado = false;
            return;
        }

        if (!syncOnly)
            SyncRowModels();

        var state = workspace.BuildPageState(presenter, host.Session);
        ApplyPresentation(state, includeCosts: true);
        ShowEmptyItemizado = host.Session.Itemizado.Count == 0;
        UpdateHeader(state);
        UpdateSaveState();
        RestoreSelection();
        hasPendingUndoForEdit = false;
        OnPropertyChanged(nameof(IsReadOnly));
    }

    private void SyncRowModels()
    {
        InvalidateFilterPresentationCache();
        var sessionRows = host.Session.Itemizado;
        var liveIds = new HashSet<string>(sessionRows.Select(x => x.Id ?? ""), StringComparer.OrdinalIgnoreCase);

        foreach (var id in rowsById.Keys.Where(id => !liveIds.Contains(id)).ToList())
        {
            rowsById.Remove(id);
            var vm = allRows.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (vm != null)
            {
                UnwireRowVm(vm);
                allRows.Remove(vm);
                Rows.Remove(vm);
            }
        }

        foreach (var row in sessionRows)
        {
            string id = row.Id ?? "";
            if (!rowsById.ContainsKey(id))
            {
                var vm = new ItemizadoRowVm(row);
                rowsById[id] = vm;
                allRows.Add(vm);
                Rows.Add(vm);
            }
        }

        foreach (var vm in allRows)
            WireRowVm(vm);

        rowsView?.Refresh();
    }

    private void WireRowVm(ItemizadoRowVm vm)
    {
        vm.PeersProvider = () => host.Session.Itemizado;
        if (!wiredRows.Add(vm))
            return;

        vm.PropertyChanged += OnRowVmPropertyChanged;
        vm.FieldCommitted += OnRowFieldCommitted;
    }

    private void UnwireRowVm(ItemizadoRowVm vm)
    {
        if (!wiredRows.Remove(vm))
            return;

        vm.PropertyChanged -= OnRowVmPropertyChanged;
        vm.FieldCommitted -= OnRowFieldCommitted;
    }

    private void OnRowVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ItemizadoRowVm.IsSelected))
            OnPropertyChanged(nameof(CubicarButtonLabel));
    }

    private void OnRowFieldCommitted(ItemizadoRowVm row, string field)
    {
        if (host.Session.IsReadOnly)
            return;

        if (!hasPendingUndoForEdit)
        {
            host.UndoService.PushUndoPoint(host.Session, "Editar itemizado");
            hasPendingUndoForEdit = true;
        }

        host.Session.MarkDirty("itemizado");
        UpdateSaveState();

        if (string.Equals(field, "Excl. cubic.", StringComparison.OrdinalIgnoreCase))
        {
            row.ValidateEditableCells(host.Session.Itemizado);
            RefreshPresentation(includeCosts: false);
            rowsView?.Refresh();
        }
    }

    private void ReorderRowsFromSession()
    {
        var ordered = new List<ItemizadoRowVm>();
        foreach (var row in host.Session.Itemizado)
        {
            if (rowsById.TryGetValue(row.Id ?? "", out var vm))
                ordered.Add(vm);
        }

        allRows.Clear();
        Rows.Clear();
        foreach (var vm in ordered)
        {
            allRows.Add(vm);
            Rows.Add(vm);
        }
    }

    private void RefreshAfterStructureChange()
    {
        if (ShowEmptyState)
            return;

        SyncRowModels();
        ReorderRowsFromSession();
        RefreshPresentation(includeCosts: true);
        ShowEmptyItemizado = host.Session.Itemizado.Count == 0;
        RestoreSelection();
        RaiseCommandStates();
    }

    private void RefreshPresentation(bool includeCosts = true)
    {
        if (ShowEmptyState)
            return;
        var state = workspace.BuildPageState(
            presenter,
            host.Session,
            includeCosts ? null : costTotalsByItem);
        ApplyPresentation(state, includeCosts);
        UpdateHeader(state);
    }

    private void ApplyPresentation(ItemizadoPageState state, bool includeCosts)
    {
        foreach (var presentation in state.Rows)
        {
            if (rowsById.TryGetValue(presentation.Id, out var vm))
            {
                vm.ApplyPresentation(presentation);
                vm.ValidateEditableCells();
            }
        }

        if (includeCosts)
        {
            costTotalsByItem.Clear();
            foreach (var presentation in state.Rows.Where(x => !x.EsTitulo))
                costTotalsByItem[presentation.Id] = presentation.TotalUf;
        }

        SummaryPartidas = state.Summary.TotalPartidas.ToString("N0");
        SummaryCompletas = state.Summary.Completas.ToString("N0");
        SummaryIncompletas = state.Summary.Incompletas.ToString("N0");
        SummarySinPrecio = state.Summary.SinPrecio.ToString("N0");
        int pct = state.Summary.TotalPartidas > 0 ? (int)Math.Round(state.Summary.CompletedPct) : 0;
        SummaryStripText =
            $"{state.Summary.TotalPartidas:N0} partidas · {state.Summary.Completas:N0} completas · {pct}% listo · {state.Summary.TotalUfCubicadas:N3} UF cubicadas";
        InvalidateFilterPresentationCache();
        rowsView?.Refresh();
        EnsureSelectionVisible();
        UpdateFilterCounts();
    }

    private void EnsureSelectionVisible()
    {
        if (SelectedRow == null || PassesCurrentFilter(SelectedRow))
            return;
        SelectedRow = null;
    }

    private bool PassesCurrentFilter(ItemizadoRowVm row) => FilterRow(row);

    private void UpdateHeader(ItemizadoPageState state)
    {
        HeaderSubtitle = state.Summary.TotalPartidas > 0
            ? $"{state.Summary.TotalPartidas:N0} partidas · {state.Summary.Completas:N0} completas"
            : "Sin partidas cargadas";
    }

    private void UpdateSaveState()
    {
        SaveStateLabel = !host.ProjectWorkspace.HasOpenProject
            ? "Sin proyecto"
            : host.Session.IsDirty ? "Cambios pendientes" : "Guardado";
        shell.RefreshChrome();
    }

    private bool FilterRow(object obj)
    {
        if (obj is not ItemizadoRowVm row)
            return false;

        var presentation = row.FilterPresentation;
        if (presentation == null)
            return false;

        return workspace.ShouldDisplayInGrid(presentation, GetFilterPresentations(), FilterMode, debouncedSearchText);
    }

    private IReadOnlyList<ItemizadoRowPresentation> GetFilterPresentations()
    {
        filterPresentationCache ??= allRows
            .Select(r => r.FilterPresentation)
            .Where(p => p != null)
            .Cast<ItemizadoRowPresentation>()
            .ToList();
        return filterPresentationCache;
    }

    private void InvalidateFilterPresentationCache() => filterPresentationCache = null;

    private void UpdateFilterCounts()
    {
        if (ShowEmptyState || ShowEmptyItemizado)
        {
            FilteredCountLabel = "";
            return;
        }

        int total = allRows.Count(r => !r.EsTitulo);
        int visible = allRows.Count(r => !r.EsTitulo && FilterRow(r));
        bool filtered = FilterMode != ItemizadoFilterMode.Todos || !string.IsNullOrWhiteSpace(debouncedSearchText);
        FilteredCountLabel = filtered
            ? $"{visible:N0} de {total:N0} partidas"
            : $"{total:N0} partidas";
    }

    private void RestoreSelection()
    {
        string? target = pendingSelectionId ?? host.Session.PendingItemizadoSelectionId;
        if (string.IsNullOrWhiteSpace(target))
            return;

        SelectedRow = allRows.FirstOrDefault(x => string.Equals(x.Id, target, StringComparison.OrdinalIgnoreCase));
        pendingSelectionId = null;
        host.Session.PendingItemizadoSelectionId = null;
    }


    private void AddPartida()
    {
        if (host.Session.IsReadOnly)
        {
            var reason = host.Session.ReadOnlyReason;
            StatusMessage = string.IsNullOrWhiteSpace(reason)
                ? "Proyecto en modo solo lectura."
                : $"Solo lectura: {reason}";
            WpfDialogService.Warning("Agregar partida", StatusMessage);
            return;
        }
        try
        {
            host.UndoService.PushUndoPoint(host.Session, "Agregar partida");
            int index = IsSelectionVisible && SelectedRow != null
                ? host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id)
                : -1;
            var result = presenter.AddBelow(index, "Nueva partida", "GL");
            pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
            RefreshAfterStructureChange();
            StatusMessage = "Partida agregada.";
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Agregar partida", OperationFailureMessages.ToUserMessage(ex));
        }
    }

    private void AddTitle()
    {
        if (host.Session.IsReadOnly)
        {
            var reason = host.Session.ReadOnlyReason;
            StatusMessage = string.IsNullOrWhiteSpace(reason)
                ? "Proyecto en modo solo lectura."
                : $"Solo lectura: {reason}";
            WpfDialogService.Warning("Agregar título", StatusMessage);
            return;
        }
        try
        {
            host.UndoService.PushUndoPoint(host.Session, "Agregar título");
            var result = presenter.AddTitle();
            pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
            RefreshAfterStructureChange();
            StatusMessage = "Título agregado.";
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Agregar título", OperationFailureMessages.ToUserMessage(ex));
        }
    }

    private void MoveUp()
    {
        if (host.Session.IsReadOnly)
            return;
        if (!IsSelectionVisible || SelectedRow == null)
            return;
        host.UndoService.PushUndoPoint(host.Session, "Mover partida");
        int index = host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        var result = presenter.Move(index, -1);
        pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
        RefreshAfterStructureChange();
    }

    private void MoveDown()
    {
        if (host.Session.IsReadOnly)
            return;
        if (!IsSelectionVisible || SelectedRow == null)
            return;
        host.UndoService.PushUndoPoint(host.Session, "Mover partida");
        int index = host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        var result = presenter.Move(index, 1);
        pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
        RefreshAfterStructureChange();
    }

    private void DuplicateSelected()
    {
        if (host.Session.IsReadOnly)
            return;
        if (!IsSelectionVisible || SelectedRow == null || SelectedRow.EsTitulo)
            return;
        host.UndoService.PushUndoPoint(host.Session, "Duplicar partida");
        int index = host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        var result = presenter.DuplicateAt(index);
        pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
        RefreshAfterStructureChange();
        StatusMessage = "Partida duplicada.";
    }

    private void DeleteSelected()
    {
        if (host.Session.IsReadOnly)
            return;
        if (!IsSelectionVisible || SelectedRow == null)
            return;
        int index = host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        if (index < 0)
            return;

        int affected = workspace.CountDeleteAffectedRows(presenter, index);
        string description = workspace.BuildDeleteDescription(host.Session, index);
        if (!WpfDialogService.Confirm("Eliminar",
                presenter.BuildDeleteConfirmationMessage(description, affected), isWarning: true))
            return;

        host.UndoService.PushUndoPoint(host.Session, affected > 1 ? "Eliminar filas" : "Eliminar partida");
        var result = presenter.DeleteAt(index);
        pendingSelectionId = result.SelectedIndex >= 0
            ? host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id
            : null;
        RefreshAfterStructureChange();
        StatusMessage = affected > 1 ? $"{affected:N0} filas eliminadas." : "Fila eliminada.";
    }

    private void ClearAll()
    {
        if (host.Session.IsReadOnly)
            return;
        int count = presenter.CountRows();
        if (!WpfDialogService.Confirm("Vaciar itemizado",
                presenter.BuildClearConfirmationMessage(count), isWarning: true))
            return;

        host.UndoService.PushUndoPoint(host.Session, "Vaciar itemizado");
        presenter.ClearAll();
        RefreshAfterStructureChange();
        StatusMessage = "Itemizado vaciado.";
    }

    private bool CanCubicar() => !host.Session.IsReadOnly && GetSelectedPartidaIds().Count > 0;

    private bool CanDuplicate() => !host.Session.IsReadOnly && IsSelectionVisible && SelectedRow != null && !SelectedRow.EsTitulo && !ShowEmptyState;

    private List<string> GetSelectedPartidaIds()
        => allRows
            .Where(x => x.IsSelected && !x.EsTitulo && PassesCurrentFilter(x))
            .Select(x => x.Id)
            .ToList();

    private async Task CubicarSelectedAsync()
    {
        if (host.Session.IsReadOnly)
            return;
        var ids = GetSelectedPartidaIds();
        if (ids.Count == 0 && IsSelectionVisible && SelectedRow != null && !SelectedRow.EsTitulo)
            ids.Add(SelectedRow.Id);

        if (ids.Count == 0)
        {
            StatusMessage = "Selecciona al menos una partida para cubicar.";
            return;
        }

        if (ids.Count > 1)
            StatusMessage = $"Se abrirá cubicación de la primera de {ids.Count:N0} partidas marcadas.";

        string targetId = ids[0];
        string? validation = presenter.ValidateCubicacionNavigation(targetId);
        if (!string.IsNullOrWhiteSpace(validation))
        {
            WpfDialogService.Info("Cubicar", validation);
            return;
        }

        var navigation = presenter.TryBuildCubicacionNavigation(targetId);
        if (navigation == null)
            return;

        host.Session.PendingTakeoffNavigation = new TakeoffNavigationContext(
            navigation.ItemId, navigation.ItemCode, navigation.Description);
        host.Session.PendingItemizadoSelectionId = navigation.ItemId;
        shell.RequestNavigate(ShellRoute.Takeoff, host.Session.PendingTakeoffNavigation);
    }

    private void RaiseCommandStates()
    {
        (ImportExcelCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (PasteExcelCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (AddPartidaCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (AddTitleCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (CubicarCommand as RelayCommand)?.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(CubicarButtonLabel));
        (MoveUpCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (MoveDownCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (DuplicateCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (DeleteCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ClearAllCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }
}

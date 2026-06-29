using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Itemizado;

public sealed class ItemizadoViewModel : ViewModelBase, IRefreshablePage
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private readonly ItemizadoPresenter presenter;
    private readonly IItemizadoWorkspaceService workspace;
    private readonly List<ItemizadoRowVm> allRows = new();
    private readonly Dictionary<string, ItemizadoRowVm> rowsById = new(StringComparer.OrdinalIgnoreCase);
    private ICollectionView? rowsView;
    private ItemizadoRowVm? selectedRow;
    private ItemizadoFilterMode filterMode = ItemizadoFilterMode.Todos;
    private string searchText = "";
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
    private string? pendingSelectionId;
    private readonly Dictionary<string, decimal> costTotalsByItem = new(StringComparer.OrdinalIgnoreCase);
    private bool hasPendingUndoForEdit;

    public ItemizadoViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        presenter = host.Itemizado;
        workspace = host.ItemizadoWorkspace;
        rowsView = CollectionViewSource.GetDefaultView(Rows);
        rowsView.Filter = FilterRow;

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

        host.Session.Changed += OnSessionChanged;
        host.Session.Saved += (_, _) =>
        {
            hasPendingUndoForEdit = false;
            UpdateSaveState();
        };

        Reload(syncOnly: false);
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
            rowsView?.Refresh();
            EnsureSelectionVisible();
        }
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
        private set => SetProperty(ref statusMessage, value);
    }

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

    public void Refresh() => Reload(syncOnly: false);

    public void OnCellEdited(string? columnHeader = null)
    {
        if (host.Session.IsReadOnly)
            return;

        SelectedRow?.ValidateEditableCells();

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

    public async Task HandlePasteKeyAsync(DataGrid? grid = null, bool showPreview = false)
    {
        if (!Clipboard.ContainsText())
            return;

        string text = Clipboard.GetText();
        if (string.IsNullOrWhiteSpace(text))
            return;

        if (grid != null && TryPasteAnchored(grid, text))
            return;

        if (SelectedRow != null && !text.Contains('\n') && !text.Contains('\t'))
            return;

        await PasteFromClipboardAsync(text, showPreview);
    }

    internal bool TryPasteAnchored(DataGrid grid, string text)
    {
        if (!grid.CurrentCell.IsValid || grid.CurrentCell.Item is not ItemizadoRowVm row)
            return false;

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            return false;

        string header = grid.CurrentCell.Column?.Header?.ToString() ?? "";
        int startColumn = header switch
        {
            "Ítem" => 0,
            "Descripción" => 1,
            "Ud." => 2,
            "Cantidad" => 3,
            _ => -1
        };
        if (startColumn < 0)
            return false;

        int startRow = grid.Items.IndexOf(row);
        if (startRow < 0)
            return false;

        if (lines.Length == 1 && !lines[0].Contains('\t'))
        {
            ApplyPastedValue(row, startColumn, lines[0].Trim());
            OnCellEdited(header);
            host.Session.MarkDirty("itemizado");
            return true;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            var cells = lines[i].Split('\t');
            int targetIndex = startRow + i;
            if (targetIndex >= grid.Items.Count)
                break;
            if (grid.Items[targetIndex] is not ItemizadoRowVm targetRow || targetRow.EsTitulo)
                continue;

            for (int c = 0; c < cells.Length; c++)
            {
                int columnIndex = startColumn + c;
                if (columnIndex > 3)
                    break;
                ApplyPastedValue(targetRow, columnIndex, cells[c].Trim());
            }
            targetRow.ValidateEditableCells();
        }

        host.Session.MarkDirty("itemizado");
        RefreshPresentation(includeCosts: true);
        return true;
    }

    private static void ApplyPastedValue(ItemizadoRowVm row, int columnIndex, string value)
    {
        switch (columnIndex)
        {
            case 0: row.Item = value; break;
            case 1: row.Descripcion = value; break;
            case 2: row.Unidad = value; break;
            case 3:
                if (decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.CurrentCulture, out var qty))
                    row.Cantidad = qty;
                break;
        }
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
        var sessionRows = host.Session.Itemizado;
        var liveIds = new HashSet<string>(sessionRows.Select(x => x.Id ?? ""), StringComparer.OrdinalIgnoreCase);

        foreach (var id in rowsById.Keys.Where(id => !liveIds.Contains(id)).ToList())
        {
            rowsById.Remove(id);
            var vm = allRows.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (vm != null)
            {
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

        rowsView?.Refresh();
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
        rowsView?.Refresh();
        EnsureSelectionVisible();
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

        var presentation = new ItemizadoRowPresentation
        {
            SourceIndex = row.RowNumber - 1,
            Id = row.Id,
            Item = row.Item,
            Descripcion = row.Descripcion,
            Unidad = row.Unidad,
            Cantidad = row.Cantidad,
            EsTitulo = row.EsTitulo,
            ExcluidoCubicacion = row.Model.ExcluidoCubicacion,
            CompletionState = row.CompletionState,
            CompletionPct = row.CompletionPct,
            UnitPriceUf = row.UnitPriceUf,
            TotalUf = row.TotalUf,
            HasPrice = row.TotalUf > 0m,
            StatusLabel = row.StatusLabel,
            StatusKind = row.StatusKind
        };

        return workspace.MatchesFilter(presentation, FilterMode)
            && workspace.MatchesSearch(presentation, SearchText);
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

    private async Task ImportExcelAsync()
    {
        if (host.Session.IsReadOnly)
            return;
        var path = WpfDialogService.PromptOpenExcel();
        if (path == null)
            return;

        try
        {
            var (plan, error) = await Task.Run(() => presenter.TryBuildImportPlan(path));
            if (!string.IsNullOrWhiteSpace(error))
            {
                WpfDialogService.Error("Importar Excel", error);
                return;
            }

            if (plan == null)
                return;

            var importResult = ItemizadoImportDialog.ShowPreview(plan);
            if (!importResult.Confirmed)
                return;

            IReadOnlyList<ItemizadoRow> rowsToImport = importResult.Rows;

            if (plan.RequiresReplaceConfirmation &&
                !WpfDialogService.Confirm(plan.ActionLabel,
                    presenter.BuildReplaceConfirmationMessage(plan.CurrentRowCount, plan.ActionLabel), isWarning: true))
                return;

            host.UndoService.PushUndoPoint(host.Session, "Importar itemizado");
            presenter.CommitReplace(rowsToImport);
            pendingSelectionId = rowsToImport.FirstOrDefault(x => !x.EsTitulo)?.Id;
            Reload(syncOnly: false);
            StatusMessage = $"Importación completada: {presenter.BuildImportStatusMessage(plan.Partidas, plan.Titulos)}. Guarde el proyecto para persistir los cambios.";
            UpdateSaveState();
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Importar Excel", ex.Message);
        }
    }

    private async Task PasteFromClipboardAsync() => await PasteFromClipboardAsync(Clipboard.GetText());

    private async Task PasteFromClipboardAsync(string text, bool showPreview = true)
    {
        if (host.Session.IsReadOnly)
            return;
        try
        {
            var (result, plan) = await Task.Run(() => presenter.TryBuildPastePlan(text));
            if (result.Rows.Count == 0)
            {
                StatusMessage = "No se encontraron filas válidas en el portapapeles.";
                return;
            }

            IReadOnlyList<ItemizadoRow> pasteRows = plan?.Rows ?? new List<ItemizadoRow>();
            if (showPreview && ItemizadoImportPreviewPolicy.ShouldShowPastePreview(result))
            {
                var importResult = ItemizadoPasteDialog.ShowPreview(result, plan);
                if (!importResult.Confirmed)
                    return;
                pasteRows = importResult.Rows;
            }

            if (plan == null)
                return;

            if (plan.RequiresReplaceConfirmation &&
                !WpfDialogService.Confirm(plan.ActionLabel,
                    presenter.BuildReplaceConfirmationMessage(plan.CurrentRowCount, plan.ActionLabel), isWarning: true))
                return;

            host.UndoService.PushUndoPoint(host.Session, "Pegar itemizado");
            presenter.CommitReplace(pasteRows);
            pendingSelectionId = pasteRows.FirstOrDefault(x => !x.EsTitulo)?.Id;
            Reload(syncOnly: false);
            StatusMessage = $"Pegado completado: {presenter.BuildImportStatusMessage(plan.Partidas, plan.Titulos)}. Guarde el proyecto para persistir los cambios.";
            if (!string.IsNullOrWhiteSpace(result.Warning))
                StatusMessage += $" Advertencia: {result.Warning}";
            UpdateSaveState();
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Pegar itemizado", ex.Message);
        }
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
            Reload(syncOnly: false);
            StatusMessage = "Partida agregada.";
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Agregar partida", ex.Message);
        }
    }

    private void AddTitle()
    {
        if (host.Session.IsReadOnly)
            return;
        try
        {
            host.UndoService.PushUndoPoint(host.Session, "Agregar título");
            var result = presenter.AddTitle();
            pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
            Reload(syncOnly: false);
            StatusMessage = "Título agregado.";
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Agregar título", ex.Message);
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
        Reload(syncOnly: false);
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
        Reload(syncOnly: false);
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
        Reload(syncOnly: false);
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
        Reload(syncOnly: false);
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
        Reload(syncOnly: false);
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

        if (host.Session.IsDirty)
            await host.ProjectWorkspace.SaveAsync();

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
        (MoveUpCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (MoveDownCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (DuplicateCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (DeleteCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (ClearAllCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }
}

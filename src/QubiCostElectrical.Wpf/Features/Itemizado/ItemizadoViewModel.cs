using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using PresupuestoElectrico;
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
        host.Session.Saved += (_, _) => UpdateSaveState();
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
        }
    }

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

    private bool HasSelection => SelectedRow != null && !ShowEmptyState;
    private bool CanEdit => !host.Session.IsReadOnly;

    public void Refresh() => Reload(syncOnly: false);

    public void OnCellEdited()
    {
        if (host.Session.IsReadOnly)
            return;
        host.Session.MarkDirty("itemizado");
        UpdateSaveState();
        RefreshPresentation();
    }

    public void HandleDeleteKey()
    {
        if (!HasSelection)
            return;
        DeleteSelected();
    }

    public async Task HandlePasteKeyAsync()
    {
        if (!Clipboard.ContainsText())
            return;

        string text = Clipboard.GetText();
        if (string.IsNullOrWhiteSpace(text))
            return;

        if (SelectedRow != null && !text.Contains('\n') && !text.Contains('\t'))
        {
            return;
        }

        await PasteFromClipboardAsync(text);
    }

    private void OnSessionChanged(object? sender, ProjectSessionChangedEventArgs e)
    {
        if (e.Kind is ProjectSessionChangeKind.Itemizado or ProjectSessionChangeKind.Cubicacion or ProjectSessionChangeKind.ProjectInfo)
            RefreshPresentation();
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
        ApplyPresentation(state);
        ShowEmptyItemizado = host.Session.Itemizado.Count == 0;
        UpdateHeader(state);
        UpdateSaveState();
        RestoreSelection();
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

    private void RefreshPresentation()
    {
        if (ShowEmptyState)
            return;
        var state = workspace.BuildPageState(presenter, host.Session);
        ApplyPresentation(state);
        UpdateHeader(state);
    }

    private void ApplyPresentation(ItemizadoPageState state)
    {
        foreach (var presentation in state.Rows)
        {
            if (rowsById.TryGetValue(presentation.Id, out var vm))
                vm.ApplyPresentation(presentation);
        }

        SummaryPartidas = state.Summary.TotalPartidas.ToString("N0");
        SummaryCompletas = state.Summary.Completas.ToString("N0");
        SummaryIncompletas = state.Summary.Incompletas.ToString("N0");
        SummarySinPrecio = state.Summary.SinPrecio.ToString("N0");
        int pct = state.Summary.TotalPartidas > 0 ? (int)Math.Round(state.Summary.CompletedPct) : 0;
        SummaryStripText =
            $"{state.Summary.TotalPartidas:N0} partidas · {state.Summary.Completas:N0} completas · {pct}% listo · {state.Summary.TotalUfCubicadas:N3} UF cubicadas";
        rowsView?.Refresh();
    }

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
            var (plan, error) = presenter.TryBuildImportPlan(path);
            if (!string.IsNullOrWhiteSpace(error))
            {
                WpfDialogService.Error("Importar Excel", error);
                return;
            }

            if (plan == null)
                return;

            if (ItemizadoImportPreviewPolicy.ShouldShowImportPreview(plan))
            {
                if (!ItemizadoImportDialog.ShowPreview(plan, out var confirmed) || !confirmed)
                    return;
            }

            if (plan.RequiresReplaceConfirmation &&
                !WpfDialogService.Confirm(plan.ActionLabel,
                    presenter.BuildReplaceConfirmationMessage(plan.CurrentRowCount, plan.ActionLabel), isWarning: true))
                return;

            presenter.CommitReplace(plan.Rows);
            pendingSelectionId = plan.Rows.FirstOrDefault(x => !x.EsTitulo)?.Id;
            Reload(syncOnly: false);
            StatusMessage = $"Importación completada: {presenter.BuildImportStatusMessage(plan.Partidas, plan.Titulos)}.";
            await host.ProjectWorkspace.SaveAsync();
            UpdateSaveState();
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Importar Excel", ex.Message);
        }
    }

    private async Task PasteFromClipboardAsync() => await PasteFromClipboardAsync(Clipboard.GetText());

    private async Task PasteFromClipboardAsync(string text)
    {
        if (host.Session.IsReadOnly)
            return;
        try
        {
            var (result, plan) = presenter.TryBuildPastePlan(text);
            if (result.Rows.Count == 0)
            {
                StatusMessage = "No se encontraron filas válidas en el portapapeles.";
                return;
            }

            if (ItemizadoImportPreviewPolicy.ShouldShowPastePreview(result))
            {
                if (!ItemizadoPasteDialog.ShowPreview(result, plan, out var confirmed) || !confirmed)
                    return;
            }

            if (plan == null)
                return;

            if (plan.RequiresReplaceConfirmation &&
                !WpfDialogService.Confirm(plan.ActionLabel,
                    presenter.BuildReplaceConfirmationMessage(plan.CurrentRowCount, plan.ActionLabel), isWarning: true))
                return;

            presenter.CommitReplace(plan.Rows);
            pendingSelectionId = plan.Rows.FirstOrDefault(x => !x.EsTitulo)?.Id;
            Reload(syncOnly: false);
            StatusMessage = $"Pegado completado: {presenter.BuildImportStatusMessage(plan.Partidas, plan.Titulos)}.";
            if (!string.IsNullOrWhiteSpace(result.Warning))
                StatusMessage += $" Advertencia: {result.Warning}";
            await host.ProjectWorkspace.SaveAsync();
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
            return;
        int index = SelectedRow == null ? -1 : host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        var result = presenter.AddBelow(index, "Nueva partida", "GL");
        pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
        Reload(syncOnly: false);
        StatusMessage = "Partida agregada.";
    }

    private void AddTitle()
    {
        if (host.Session.IsReadOnly)
            return;
        var result = presenter.AddTitle();
        pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
        Reload(syncOnly: false);
        StatusMessage = "Título agregado.";
    }

    private void MoveUp()
    {
        if (host.Session.IsReadOnly)
            return;
        if (SelectedRow == null)
            return;
        int index = host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        var result = presenter.Move(index, -1);
        pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
        Reload(syncOnly: false);
    }

    private void MoveDown()
    {
        if (host.Session.IsReadOnly)
            return;
        if (SelectedRow == null)
            return;
        int index = host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        var result = presenter.Move(index, 1);
        pendingSelectionId = host.Session.Itemizado.ElementAtOrDefault(result.SelectedIndex)?.Id;
        Reload(syncOnly: false);
    }

    private void DuplicateSelected()
    {
        if (host.Session.IsReadOnly)
            return;
        if (SelectedRow == null || SelectedRow.EsTitulo)
            return;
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
        if (SelectedRow == null)
            return;
        int index = host.Session.Itemizado.FindIndex(x => x.Id == SelectedRow.Id);
        if (index < 0)
            return;

        int affected = workspace.CountDeleteAffectedRows(presenter, index);
        string description = workspace.BuildDeleteDescription(host.Session, index);
        if (!WpfDialogService.Confirm("Eliminar",
                presenter.BuildDeleteConfirmationMessage(description, affected), isWarning: true))
            return;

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

        presenter.ClearAll();
        Reload(syncOnly: false);
        StatusMessage = "Itemizado vaciado.";
    }

    private bool CanCubicar() => !host.Session.IsReadOnly && GetSelectedPartidaIds().Count > 0;

    private bool CanDuplicate() => !host.Session.IsReadOnly && SelectedRow != null && !SelectedRow.EsTitulo && !ShowEmptyState;

    private List<string> GetSelectedPartidaIds()
        => allRows.Where(x => x.IsSelected && !x.EsTitulo).Select(x => x.Id).ToList();

    private async Task CubicarSelectedAsync()
    {
        if (host.Session.IsReadOnly)
            return;
        var ids = GetSelectedPartidaIds();
        if (ids.Count == 0 && SelectedRow != null && !SelectedRow.EsTitulo)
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

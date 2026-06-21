using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Cubicacion;

public sealed class CubicacionViewModel : ViewModelBase, IRefreshablePage, IPageWithPendingChanges
{
    private readonly BudgetProjectSession session;
    private readonly ICubicacionService cubSvc;
    private readonly ICubicacionViewModelService vmSvc;
    private readonly ICubicacionTakeoffQueryService querySvc;
    private readonly IProjectRepository repo;
    private readonly IShellNavigationHost shell;
    private readonly IMaterialSearchService materialSearch;

    private PartidaListItemVm? selectedPartida;
    private string partidaFilter = "";
    private bool isLeftPanelCollapsed;
    private bool isRightPanelCollapsed;
    private bool isLoading;
    private bool hasPendingChanges;
    private string saveStatusText = "Sin cambios";
    private string formulaBarText = "";
    private string formulaBarResult = "";
    private bool formulaBarHasError;

    // Totales
    private decimal totalMateriales;
    private decimal totalManoObra;
    private decimal totalCostoDirecto;
    private decimal precioUnitario;
    private decimal totalPartida;

    // Autocompletado
    private ObservableCollection<MaterialRow> autocompleteResults = new();
    private bool autocompleteVisible;
    private CancellationTokenSource? autocompleteCts;
    private List<(MaterialRow Material, string CodigoKey, string DescripcionKey, string SearchKey)> materialIndex = new();

    // Panel contextual
    public CubicacionRightPanelVm RightPanel { get; }

    public CubicacionViewModel(IShellNavigationHost shell)
    {
        this.shell = shell;
        var host = WpfAppHost.Current;
        session = host.Session;
        cubSvc = host.Services.Cubicacion;
        vmSvc = host.Services.CubicacionViewModel;
        querySvc = new CubicacionTakeoffQueryService();
        repo = host.Services.ProjectRepository;
        materialSearch = host.Services.MaterialSearch;

        RightPanel = new CubicacionRightPanelVm(session);
        Partidas = new ObservableCollection<PartidaListItemVm>();
        Rows = new ObservableCollection<CubicacionRowVm>();
        FilteredPartidas = new ObservableCollection<PartidaListItemVm>();

        AddRowCommand = new RelayCommand(() => AddRow(), () => SelectedPartida?.EsPartida == true);
        DeleteRowCommand = new RelayCommand(() => DeleteSelectedRows(), () => Rows.Any(r => r.IsSelected));
        DuplicateRowCommand = new RelayCommand(() => DuplicateSelectedRow(), () => Rows.Any(r => r.IsSelected));
        SaveCommand = new RelayCommand(async () => await SaveAsync());
        CollapseLeftPanelCommand = new RelayCommand(() => IsLeftPanelCollapsed = !IsLeftPanelCollapsed);
        CollapseRightPanelCommand = new RelayCommand(() => IsRightPanelCollapsed = !IsRightPanelCollapsed);
        ApplyMaterialCommand = new RelayCommand<MaterialRow>(m => ApplyMaterial(m), m => m != null && SelectedPartida?.EsPartida == true);
        MoveRowUpCommand = new RelayCommand(() => MoveSelectedRow(-1), () => CanMoveRow(-1));
        MoveRowDownCommand = new RelayCommand(() => MoveSelectedRow(1), () => CanMoveRow(1));
        AplicarConjuntoCommand = new RelayCommand(AplicarConjunto, () => SelectedPartida?.EsPartida == true && session.ConjuntosElectricos.Count > 0);

        LoadPartidas();

        var nav = session.PendingTakeoffNavigation;
        if (nav != null)
        {
            var target = Partidas.FirstOrDefault(p => string.Equals(p.Id, nav.ItemId, StringComparison.OrdinalIgnoreCase));
            if (target != null)
                SelectPartida(target);
            else
                SelectFirstPartida();
        }
        else
        {
            SelectFirstPartida();
        }
    }

    public ObservableCollection<PartidaListItemVm> Partidas { get; }
    public ObservableCollection<PartidaListItemVm> FilteredPartidas { get; }
    public ObservableCollection<CubicacionRowVm> Rows { get; }
    public ObservableCollection<MaterialRow> AutocompleteResults
    {
        get => autocompleteResults;
        private set => SetProperty(ref autocompleteResults, value);
    }

    public bool AutocompleteVisible
    {
        get => autocompleteVisible;
        set => SetProperty(ref autocompleteVisible, value);
    }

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

    public bool IsEmpty => !isLoading && Rows.Count == 0 && SelectedPartida?.EsPartida == true;
    public bool HasPartida => SelectedPartida?.EsPartida == true;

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

    // Barra de fórmula
    public string FormulaBarText
    {
        get => formulaBarText;
        set
        {
            if (SetProperty(ref formulaBarText, value))
                EvaluateFormulaBar(value);
        }
    }

    public string FormulaBarResult
    {
        get => formulaBarResult;
        private set => SetProperty(ref formulaBarResult, value);
    }

    public bool FormulaBarHasError
    {
        get => formulaBarHasError;
        private set => SetProperty(ref formulaBarHasError, value);
    }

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
        if (selectedPartida != null)
        {
            var still = Partidas.FirstOrDefault(p => p.Id == selectedPartida.Id);
            if (still != null) { selectedPartida = null; SelectedPartida = still; }
            else SelectFirstPartida();
        }
        else SelectFirstPartida();
    }

    // IPageWithPendingChanges
    bool IPageWithPendingChanges.HasPendingChanges => hasPendingChanges;
    bool IPageWithPendingChanges.TryDiscardChanges() { MarkClean(); return true; }

    // ─── Carga ──────────────────────────────────────────────────────────────

    private void LoadPartidas()
    {
        Partidas.Clear();
        FilteredPartidas.Clear();
        foreach (var item in session.Itemizado)
        {
            int count = item.EsTitulo ? 0 :
                session.Cubicacion.Count(r =>
                    string.Equals(r.ItemId, item.Id, StringComparison.OrdinalIgnoreCase)
                    && (!string.IsNullOrWhiteSpace(r.Codigo) || r.Cantidad != 0m));
            var vm = new PartidaListItemVm(item, count);
            Partidas.Add(vm);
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
        var first = Partidas.FirstOrDefault(p => p.EsPartida);
        if (first != null) SelectPartida(first);
    }

    public void SelectPartida(PartidaListItemVm partida)
    {
        SelectedPartida = partida;
    }

    private void LoadCubicacionRows()
    {
        Rows.Clear();
        SelectedRow = null;
        FormulaBarText = "";

        if (selectedPartida == null || !selectedPartida.EsPartida)
        {
            OnPropertyChanged(nameof(IsEmpty));
            RefreshTotals();
            return;
        }

        IsLoading = true;

        // Recalcular fórmulas antes de mostrar, para que los totales sean correctos
        querySvc.RecalculateAll(session);

        var sourceRows = cubSvc.GetRowsForItem(session.Cubicacion, selectedPartida.Id);
        foreach (var r in sourceRows)
        {
            var vm = new CubicacionRowVm(r);
            Rows.Add(vm);
        }

        ValidateRows();
        IsLoading = false;
        OnPropertyChanged(nameof(IsEmpty));
        RefreshTotals();
        UpdatePartidaCount(selectedPartida);
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    // ─── Acciones ───────────────────────────────────────────────────────────

    private void AddRow()
    {
        if (selectedPartida == null || !selectedPartida.EsPartida) return;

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
        MarkDirty();
        OnPropertyChanged(nameof(IsEmpty));
        UpdatePartidaCount(selectedPartida);
    }

    private void DeleteSelectedRows()
    {
        var toDelete = Rows.Where(r => r.IsSelected).ToList();
        if (toDelete.Count == 0) return;

        string msg = toDelete.Count == 1
            ? $"¿Eliminar el recurso '{toDelete[0].Descripcion}'?"
            : $"¿Eliminar {toDelete.Count} recursos seleccionados?";

        if (!WpfDialogService.Confirm("Eliminar recursos", msg, isWarning: true))
            return;

        foreach (var vm in toDelete)
        {
            session.Cubicacion.Remove(vm.Source);
            Rows.Remove(vm);
        }

        if (ReferenceEquals(SelectedRow, null) || toDelete.Contains(SelectedRow))
            SelectedRow = Rows.FirstOrDefault();

        MarkDirty();
        RefreshTotals();
        OnPropertyChanged(nameof(IsEmpty));
        UpdatePartidaCount(selectedPartida);
    }

    private void DuplicateSelectedRow()
    {
        var src = Rows.FirstOrDefault(r => r.IsSelected) ?? SelectedRow;
        if (src == null || selectedPartida == null) return;

        var clone = cubSvc.CloneRowForItem(src.Source, selectedPartida.Id);
        int idx = session.Cubicacion.IndexOf(src.Source);
        session.Cubicacion.Insert(idx + 1, clone);

        var cloneVm = new CubicacionRowVm(clone);
        int vmIdx = Rows.IndexOf(src);
        Rows.Insert(vmIdx + 1, cloneVm);
        SelectedRow = cloneVm;
        MarkDirty();
        RefreshTotals();
        UpdatePartidaCount(selectedPartida);
    }

    private void MoveSelectedRow(int direction)
    {
        var src = SelectedRow;
        if (src == null || selectedPartida == null) return;

        int vmIdx = Rows.IndexOf(src);
        int newVmIdx = vmIdx + direction;
        if (newVmIdx < 0 || newVmIdx >= Rows.Count) return;

        // Move in session list within partida rows
        var partidaRows = session.Cubicacion
            .Where(r => string.Equals(r.ItemId, selectedPartida.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();
        int sessionIdx = session.Cubicacion.IndexOf(src.Source);
        int newSessionIdx = sessionIdx + direction;
        if (newSessionIdx < 0 || newSessionIdx >= session.Cubicacion.Count) return;

        session.Cubicacion.RemoveAt(sessionIdx);
        session.Cubicacion.Insert(newSessionIdx, src.Source);

        Rows.RemoveAt(vmIdx);
        Rows.Insert(newVmIdx, src);
        SelectedRow = src;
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
        if (material == null || SelectedRow == null) return;
        cubSvc.ApplyMaterial(SelectedRow.Source, material);
        SelectedRow.Codigo = material.Codigo;
        SelectedRow.Descripcion = material.Descripcion;
        SelectedRow.Unidad = material.Unidad;
        SelectedRow.MatUf = material.MatUf;
        SelectedRow.MoUf = material.MoUf;
        SelectedRow.Tipo = string.Equals(material.Categoria, "Equipo", StringComparison.OrdinalIgnoreCase) ? "EQ" : "MAT";
        AutocompleteVisible = false;
        RightPanel.LoadRow(SelectedRow);
        RefreshTotals();
        ValidateRows();
        MarkDirty();
    }

    // ─── Fórmula ────────────────────────────────────────────────────────────

    private void UpdateFormulaBar()
    {
        if (selectedRow == null)
        {
            formulaBarText = "";
            formulaBarResult = "";
            formulaBarHasError = false;
            OnPropertyChanged(nameof(FormulaBarText));
            OnPropertyChanged(nameof(FormulaBarResult));
            OnPropertyChanged(nameof(FormulaBarHasError));
            return;
        }

        string expr = selectedRow.Source.TotalExpression;
        if (string.IsNullOrWhiteSpace(expr) && selectedRow.Source.QtyExpressions?.Length > 0)
            expr = selectedRow.Source.QtyExpressions[0] ?? "";

        if (string.IsNullOrWhiteSpace(expr))
            expr = selectedRow.Cantidad.ToString(CultureInfo.InvariantCulture);

        formulaBarText = expr;
        OnPropertyChanged(nameof(FormulaBarText));
        EvaluateFormulaBar(expr);
    }

    private void EvaluateFormulaBar(string expr)
    {
        if (string.IsNullOrWhiteSpace(expr))
        {
            FormulaBarResult = "";
            FormulaBarHasError = false;
            return;
        }

        var variables = selectedPartida != null
            ? querySvc.BuildFormulaVariables(session, selectedPartida.Id)
            : new Dictionary<string, decimal>();

        var result = QuantityFormulaService.Evaluate(expr, variables);
        if (result.Success)
        {
            FormulaBarResult = $"= {result.Value:N4}";
            FormulaBarHasError = false;
        }
        else
        {
            FormulaBarResult = result.Error;
            FormulaBarHasError = true;
        }
    }

    public void CommitFormulaBarToSelectedRow()
    {
        if (SelectedRow == null || string.IsNullOrWhiteSpace(formulaBarText)) return;

        string expr = formulaBarText.Trim();
        bool isFormula = QuantityFormulaService.IsFormulaLike(expr);

        if (isFormula)
        {
            SelectedRow.Source.TotalExpression = expr;
            decimal evaluated = querySvc.EvaluateStoredExpressions(session, SelectedRow.Source);
            SelectedRow.Cantidad = evaluated;
        }
        else
        {
            string normalized = expr.Replace(",", ".");
            if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal v))
            {
                SelectedRow.Source.TotalExpression = "";
                SelectedRow.Source.QtyExpressions = Array.Empty<string>();
                SelectedRow.Cantidad = v;
            }
        }

        SelectedRow.RefreshDisplayProperties();
        RefreshTotals();
        MarkDirty();
    }

    // ─── Autocompletado ─────────────────────────────────────────────────────

    public async Task SearchMaterialsAsync(string query)
    {
        autocompleteCts?.Cancel();
        autocompleteCts = new CancellationTokenSource();
        var ct = autocompleteCts.Token;

        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            AutocompleteVisible = false;
            return;
        }

        if (materialIndex.Count == 0 && session.Materiales.Count > 0)
            materialIndex = materialSearch.BuildIndex(session.Materiales);

        try
        {
            var results = await Task.Run(() =>
                materialSearch.FindMatches(query, session.Materiales, materialIndex, limit: 12), ct);

            if (!ct.IsCancellationRequested)
            {
                AutocompleteResults = new ObservableCollection<MaterialRow>(results);
                AutocompleteVisible = results.Count > 0;
                // Pre-seleccionar el primer resultado para poder confirmar con Enter/Tab
                if (results.Count > 0)
                    OnPropertyChanged(nameof(AutocompleteFirstItem));
            }
        }
        catch (OperationCanceledException) { }
    }

    public MaterialRow? AutocompleteFirstItem => autocompleteResults.Count > 0 ? autocompleteResults[0] : null;

    public void HideAutocomplete()
    {
        AutocompleteVisible = false;
        autocompleteCts?.Cancel();
    }

    // ─── Pegado Excel ───────────────────────────────────────────────────────

    public CubicacionClipboardParseResult ParseClipboardText(string text)
        => CubicacionClipboardService.ParseExcelText(text);

    public void ApplyClipboardRows(IEnumerable<CubicacionClipboardRow> rows)
    {
        if (selectedPartida == null || !selectedPartida.EsPartida) return;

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
            Rows.Add(new CubicacionRowVm(row));
        }

        MarkDirty();
        RefreshTotals();
        OnPropertyChanged(nameof(IsEmpty));
        UpdatePartidaCount(selectedPartida);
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

        var validRows = Rows.Where(r => !string.IsNullOrWhiteSpace(r.Codigo)).ToList();
        var cubRows = validRows.Select(r => r.Source).ToList();

        var cost = WpfAppHost.Current.Services.BudgetCalculation.CalculateBudget(cubRows,
            BudgetSettings.FromValues(session.GastosGeneralesPct, session.UtilidadPct, session.MetrosCuadrados));

        TotalMateriales = cost.MaterialesUf;
        TotalManoObra = cost.ManoObraUf;
        TotalCostoDirecto = cost.CostoDirectoUf;

        var item = session.Itemizado.FirstOrDefault(x =>
            string.Equals(x.Id, selectedPartida.Id, StringComparison.OrdinalIgnoreCase));
        decimal qty = item?.Cantidad ?? 1m;
        PrecioUnitario = qty != 0 ? cost.CostoDirectoUf / qty : 0m;
        TotalPartida = cost.CostoDirectoUf;
    }

    // ─── Guardado ───────────────────────────────────────────────────────────

    public async Task SaveAsync()
    {
        if (!WpfAppHost.Current.ProjectWorkspace.HasOpenProject) return;
        SaveStatusText = "Guardando…";
        try
        {
            await WpfAppHost.Current.ProjectWorkspace.SaveAsync();
            MarkClean();
            shell.RefreshChrome();
        }
        catch (Exception ex)
        {
            SaveStatusText = "Error al guardar";
            WpfDialogService.Error("Guardar", ex.Message);
        }
    }

    private void MarkDirty()
    {
        HasPendingChanges = true;
        SaveStatusText = "Cambios sin guardar";
        session.MarkDirty();
    }

    private void MarkClean()
    {
        HasPendingChanges = false;
        SaveStatusText = "Guardado";
    }

    private void UpdatePartidaCount(PartidaListItemVm? partida)
    {
        if (partida == null) return;
        partida.RecursoCount = session.Cubicacion.Count(r =>
            string.Equals(r.ItemId, partida.Id, StringComparison.OrdinalIgnoreCase)
            && (!string.IsNullOrWhiteSpace(r.Codigo) || r.Cantidad != 0m));
    }

    // ─── Validación ─────────────────────────────────────────────────────────

    public void ValidateRows()
    {
        var catalogCodigos = session.Materiales
            .Select(m => m.Codigo)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var row in Rows)
        {
            var errors = new List<string>();

            if (!string.IsNullOrWhiteSpace(row.Codigo) && !catalogCodigos.Contains(row.Codigo))
                errors.Add($"Código '{row.Codigo}' no existe en el catálogo.");

            if (row.Cantidad == 0m && !row.HasFormula && !string.IsNullOrWhiteSpace(row.Codigo))
                errors.Add("Cantidad es cero.");

            if (row.MatUf == 0m && row.MoUf == 0m && !string.IsNullOrWhiteSpace(row.Codigo))
                errors.Add("Precio unitario es cero.");

            row.HasError = errors.Count > 0;
            row.ErrorMessage = string.Join("\n", errors);
        }
    }

    // Invocado desde code-behind al cambiar el texto de Código en la grilla
    public async Task NotifyCodigoChangedAsync(CubicacionRowVm row, string query)
    {
        // Actualiza la validación de esa fila inmediatamente
        var inCatalog = session.Materiales.Any(m =>
            string.Equals(m.Codigo, row.Codigo, StringComparison.OrdinalIgnoreCase));
        row.HasError = !string.IsNullOrWhiteSpace(row.Codigo) && !inCatalog;
        row.ErrorMessage = row.HasError ? $"Código '{row.Codigo}' no existe en el catálogo." : "";

        // Dispara autocompletado
        await SearchMaterialsAsync(query);
    }

    // ─── Métodos invocados desde el code-behind ─────────────────────────────

    public void CommitFormulaBar() => CommitFormulaBarToSelectedRow();

    public void AbortFormulaBar()
    {
        // Restaura el texto de la barra al valor actual de la fila
        UpdateFormulaBar();
    }

    public void BeginFormulaBarEdit(CubicacionRowVm row)
    {
        if (SelectedRow == null || !ReferenceEquals(SelectedRow, row)) return;
        // La barra ya está sincronizada vía UpdateFormulaBar en el setter de SelectedRow
    }

    public void OnRowEdited(CubicacionRowVm row)
    {
        row.RefreshDisplayProperties();
        RefreshTotals();
        ValidateRows();
        UpdatePartidaCount(selectedPartida);
        MarkDirty();
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    // ─── Aplicar conjunto eléctrico ──────────────────────────────────────────
    private void AplicarConjunto()
    {
        if (selectedPartida == null || !selectedPartida.EsPartida) return;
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

        var conjuntoSvc = new ConjuntoElectricoService();

        if (dialog.Reemplazar)
            session.Cubicacion.RemoveAll(c =>
                string.Equals(c.ItemId, selectedPartida.Id, StringComparison.OrdinalIgnoreCase));

        var result = conjuntoSvc.ExpandToCubicacion(dialog.SelectedConjunto, partida, session.Materiales);
        foreach (var row in result.Rows)
            session.Cubicacion.Add(row);

        session.MarkDirty("cubicacion");
        LoadCubicacionRows();

        if (result.Warnings.Count > 0)
            Infrastructure.WpfDialogService.Info("Conjunto aplicado con advertencias",
                string.Join("\n", result.Warnings));
    }
}

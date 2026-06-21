using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Prices;

public sealed class PriceBankEntryVm : ViewModelBase
{
    private readonly PriceBankEntry source;
    private string originalCodigo;
    private bool hasChanges;

    public PriceBankEntryVm(PriceBankEntry source)
    {
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        originalCodigo = NormalizeCode(source.Codigo);
        hasChanges = false;
    }

    public PriceBankEntry Source => source;

    public bool HasChanges
    {
        get => hasChanges;
        private set => SetProperty(ref hasChanges, value);
    }

    public string OriginalCodigo
    {
        get => originalCodigo;
        private set => originalCodigo = NormalizeCode(value);
    }

    public string Codigo
    {
        get => source.Codigo;
        set
        {
            string normalized = NormalizeCode(value);
            if (string.Equals(source.Codigo, normalized, StringComparison.OrdinalIgnoreCase))
                return;
            source.Codigo = normalized;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Descripcion
    {
        get => source.Descripcion;
        set
        {
            if (source.Descripcion == value) return;
            source.Descripcion = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Unidad
    {
        get => source.Unidad;
        set
        {
            if (source.Unidad == value) return;
            source.Unidad = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Categoria
    {
        get => source.Categoria;
        set
        {
            if (source.Categoria == value) return;
            source.Categoria = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public decimal MatUf
    {
        get => source.MatUf;
        set
        {
            if (source.MatUf == value) return;
            source.MatUf = value;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public decimal MoUf
    {
        get => source.MoUf;
        set
        {
            if (source.MoUf == value) return;
            source.MoUf = value;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string MonedaPrecio
    {
        get => source.MonedaPrecio;
        set
        {
            if (source.MonedaPrecio == value) return;
            source.MonedaPrecio = string.IsNullOrWhiteSpace(value) ? Moneda.UF : value;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Proveedor
    {
        get => source.Proveedor;
        set
        {
            if (source.Proveedor == value) return;
            source.Proveedor = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string Marca
    {
        get => source.Marca;
        set
        {
            if (source.Marca == value) return;
            source.Marca = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public DateTime FechaPrecio
    {
        get => source.FechaPrecio;
        set
        {
            if (source.FechaPrecio == value) return;
            source.FechaPrecio = value == default ? DateTime.Today : value;
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string OrigenPrecio
    {
        get => source.OrigenPrecio;
        set
        {
            if (source.OrigenPrecio == value) return;
            source.OrigenPrecio = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public string ProyectoOrigen
    {
        get => source.ProyectoOrigen;
        set
        {
            if (source.ProyectoOrigen == value) return;
            source.ProyectoOrigen = value ?? "";
            MarkChanged();
            OnPropertyChanged();
        }
    }

    public DateTime ActualizadoEn => source.ActualizadoEn;

    public string EstadoLabel => HasChanges ? "Pendiente" : "Guardado";

    public void AcceptChanges()
    {
        OriginalCodigo = source.Codigo;
        HasChanges = false;
        OnPropertyChanged(nameof(EstadoLabel));
    }

    public void MarkSavedAs(string? newCodigo = null)
    {
        if (!string.IsNullOrWhiteSpace(newCodigo))
            source.Codigo = NormalizeCode(newCodigo);
        AcceptChanges();
    }

    private void MarkChanged()
    {
        HasChanges = true;
        OnPropertyChanged(nameof(EstadoLabel));
    }

    private static string NormalizeCode(string? value) => (value ?? "").Trim().ToUpperInvariant();
}

public sealed class PriceBankUpdateVm
{
    public PriceBankUpdateVm(PriceBankPriceUpdate source)
    {
        Source = source;
    }

    public PriceBankPriceUpdate Source { get; }
    public string Codigo => Source.Codigo;
    public string Descripcion => Source.Descripcion;
    public decimal MatUfAnterior => Source.MatUfAnterior;
    public decimal MatUfNuevo => Source.MatUfNuevo;
    public decimal MatUfDelta => Source.MatUfNuevo - Source.MatUfAnterior;
    public decimal MoUfAnterior => Source.MoUfAnterior;
    public decimal MoUfNuevo => Source.MoUfNuevo;
    public decimal MoUfDelta => Source.MoUfNuevo - Source.MoUfAnterior;
    public string ProveedorAnterior => Source.ProveedorAnterior;
    public string ProveedorNuevo => Source.ProveedorNuevo;
    public string MonedaAnterior => Source.MonedaAnterior;
    public string MonedaNueva => Source.MonedaNueva;
    public string FechaAnterior => Source.FechaPrecioAnterior == default ? "â€”" : Source.FechaPrecioAnterior.ToString("dd/MM/yyyy");
    public string FechaNuevo => Source.FechaPrecioNuevo == default ? "â€”" : Source.FechaPrecioNuevo.ToString("dd/MM/yyyy");
}

public sealed class PriceBankViewModel : ViewModelBase, IRefreshablePage, IPageWithPendingChanges
{
    private readonly WpfAppHost host;
    private readonly IPriceBankStore store;
    private readonly PriceBankApplicationService priceBank;
    private readonly PriceBankService priceBankDomain = new();

    private readonly ObservableCollection<PriceBankEntryVm> entries = new();
    private readonly ObservableCollection<PriceBankUpdateVm> previewUpdates = new();
    private readonly ObservableCollection<string> importLog = new();
    private readonly ObservableCollection<string> categoryOptions = new();
    private readonly ObservableCollection<string> providerOptions = new();
    private readonly ObservableCollection<string> currencyOptions = new();

    private readonly RelayCommand refreshCommand;
    private readonly RelayCommand importFileCommand;
    private readonly RelayCommand importProjectCommand;
    private readonly RelayCommand saveSelectedCommand;
    private readonly RelayCommand deleteSelectedCommand;
    private readonly RelayCommand newEntryCommand;
    private readonly RelayCommand applyProjectPricesCommand;
    private readonly RelayCommand clearFiltersCommand;

    private readonly ICollectionView entriesView;

    private PriceBankEntryVm? selectedEntry;
    private string searchText = "";
    private string selectedCategory = "Todos";
    private string selectedProvider = "Todos";
    private string selectedCurrency = "Todas";
    private string statusMessage = "";
    private string summaryText = "0 precios";
    private string importSummary = "Importación no ejecutada.";
    private string projectSummary = "Sin proyecto abierto.";
    private bool isBusy;
    private bool showEmptyState = true;

    public PriceBankViewModel()
    {
        host = WpfAppHost.Current;
        store = host.Services.PriceBankStore;
        priceBank = host.Services.PriceBank;

        refreshCommand = new RelayCommand(Refresh);
        importFileCommand = new RelayCommand(ImportFromFile);
        importProjectCommand = new RelayCommand(ImportCurrentProject, CanImportCurrentProject);
        saveSelectedCommand = new RelayCommand(SaveSelectedEntry, () => SelectedEntry != null);
        deleteSelectedCommand = new RelayCommand(DeleteSelectedEntry, () => SelectedEntry != null);
        newEntryCommand = new RelayCommand(CreateNewEntry);
        applyProjectPricesCommand = new RelayCommand(ApplyProjectPrices, CanApplyProjectPrices);
        clearFiltersCommand = new RelayCommand(ClearFilters);

        entriesView = CollectionViewSource.GetDefaultView(entries);
        entriesView.Filter = FilterEntry;
        entriesView.SortDescriptions.Add(new SortDescription(nameof(PriceBankEntryVm.Codigo), ListSortDirection.Ascending));

        host.Session.Changed += OnSessionChanged;

        Refresh();
    }

    public ObservableCollection<PriceBankEntryVm> Entries => entries;
    public ICollectionView FilteredEntries => entriesView;
    public ObservableCollection<PriceBankUpdateVm> PreviewUpdates => previewUpdates;
    public ObservableCollection<string> ImportLog => importLog;
    public ObservableCollection<string> CategoryOptions => categoryOptions;
    public ObservableCollection<string> ProviderOptions => providerOptions;
    public ObservableCollection<string> CurrencyOptions => currencyOptions;

    public PriceBankEntryVm? SelectedEntry
    {
        get => selectedEntry;
        set
        {
            if (!SetProperty(ref selectedEntry, value))
                return;
            saveSelectedCommand.RaiseCanExecuteChanged();
            deleteSelectedCommand.RaiseCanExecuteChanged();
        }
    }

    public string SearchText
    {
        get => searchText;
        set
        {
            if (!SetProperty(ref searchText, value))
                return;
            entriesView.Refresh();
            UpdateSummary();
        }
    }

    public string SelectedCategory
    {
        get => selectedCategory;
        set
        {
            if (!SetProperty(ref selectedCategory, value))
                return;
            entriesView.Refresh();
            UpdateSummary();
        }
    }

    public string SelectedProvider
    {
        get => selectedProvider;
        set
        {
            if (!SetProperty(ref selectedProvider, value))
                return;
            entriesView.Refresh();
            UpdateSummary();
        }
    }

    public string SelectedCurrency
    {
        get => selectedCurrency;
        set
        {
            if (!SetProperty(ref selectedCurrency, value))
                return;
            entriesView.Refresh();
            UpdateSummary();
        }
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public string SummaryText
    {
        get => summaryText;
        private set => SetProperty(ref summaryText, value);
    }

    public string ImportSummary
    {
        get => importSummary;
        private set => SetProperty(ref importSummary, value);
    }

    public string ProjectSummary
    {
        get => projectSummary;
        private set => SetProperty(ref projectSummary, value);
    }

    public bool IsBusy
    {
        get => isBusy;
        private set => SetProperty(ref isBusy, value);
    }

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set => SetProperty(ref showEmptyState, value);
    }

    public bool HasProject => host.ProjectWorkspace.HasOpenProject;

    public ICommand RefreshCommand => refreshCommand;
    public ICommand ImportFileCommand => importFileCommand;
    public ICommand ImportProjectCommand => importProjectCommand;
    public ICommand SaveSelectedCommand => saveSelectedCommand;
    public ICommand DeleteSelectedCommand => deleteSelectedCommand;
    public ICommand NewEntryCommand => newEntryCommand;
    public ICommand ApplyProjectPricesCommand => applyProjectPricesCommand;
    public ICommand ClearFiltersCommand => clearFiltersCommand;

    public void Refresh()
    {
        if (entries.Any(x => x.HasChanges) &&
            !WpfDialogService.Confirm("Cambios sin guardar",
                "Hay cambios sin guardar en el banco de precios. ¿Desea descartarlos y recargar la lista?",
                isWarning: true))
            return;

        IsBusy = true;
        try
        {
            var selectedCode = SelectedEntry?.Codigo;
            SelectedEntry = null;
            entries.Clear();
            foreach (var item in store.GetAll().Select(x => new PriceBankEntryVm(x)))
                entries.Add(item);

            BuildFilterOptions();
            entriesView.Refresh();
            SelectByCode(selectedCode);
            ReloadProjectPreview();
            UpdateSummary();
            UpdateProjectSummary();
            StatusMessage = entries.Count == 0
                ? "El banco de precios está vacío."
                : $"Banco cargado con {entries.Count} registros.";
            ShowEmptyState = entries.Count == 0;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            WpfDialogService.Error("Banco de precios", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public bool TryDiscardChanges()
    {
        Refresh();
        return true;
    }

    bool IPageWithPendingChanges.HasPendingChanges => entries.Any(x => x.HasChanges);

    private void OnSessionChanged(object? sender, ProjectSessionChangedEventArgs e)
    {
        if (e.Kind is ProjectSessionChangeKind.ProjectInfo or ProjectSessionChangeKind.Materiales or ProjectSessionChangeKind.Reset or ProjectSessionChangeKind.Saved)
            ReloadProjectPreview();
    }

    private void BuildFilterOptions()
    {
        RebuildOptions(categoryOptions, entries.Select(x => x.Categoria));
        RebuildOptions(providerOptions, entries.Select(x => x.Proveedor));
        RebuildOptions(currencyOptions, entries.Select(x => x.MonedaPrecio));
    }

    private static void RebuildOptions(ObservableCollection<string> target, IEnumerable<string> source)
    {
        var values = source
            .Select(x => string.IsNullOrWhiteSpace(x) ? "—" : x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        target.Clear();
        target.Add("Todos");
        foreach (var value in values)
            target.Add(value);
    }

    private bool FilterEntry(object obj)
    {
        if (obj is not PriceBankEntryVm entry)
            return false;

        string query = host.Services.MaterialSearch.Normalize(SearchText);
        if (!string.IsNullOrWhiteSpace(query))
        {
            string searchable = host.Services.MaterialSearch.Normalize(string.Join(' ', new[]
            {
                entry.Codigo,
                entry.Descripcion,
                entry.Categoria,
                entry.Proveedor,
                entry.Marca
            }));

            if (!searchable.Contains(query, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (!string.Equals(SelectedCategory, "Todos", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(entry.Categoria ?? "—", SelectedCategory, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!string.Equals(SelectedProvider, "Todos", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(entry.Proveedor ?? "—", SelectedProvider, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!string.Equals(SelectedCurrency, "Todas", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(entry.MonedaPrecio ?? "—", SelectedCurrency, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    private void UpdateSummary()
    {
        int filtered = entriesView.Cast<object>().Count();
        int providers = entries.Select(x => x.Proveedor).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        int categories = entries.Select(x => x.Categoria).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        SummaryText = $"{filtered:N0} visibles · {entries.Count:N0} total · {categories:N0} categorías · {providers:N0} proveedores";
    }

    private void UpdateProjectSummary()
    {
        ProjectSummary = HasProject
            ? $"{host.Session.ProjectInfo.Nombre} · {host.Session.Materiales.Count:N0} materiales"
            : "Sin proyecto abierto.";
    }

    private void ReloadProjectPreview()
    {
        PreviewUpdates.Clear();
        if (!HasProject)
        {
            ProjectSummary = "Sin proyecto abierto.";
            return;
        }

        foreach (var update in priceBank.PreviewProjectUpdates(host.Session.Materiales, host.Session.ProjectInfo.ValorUfClp))
            PreviewUpdates.Add(new PriceBankUpdateVm(update));

        UpdateProjectSummary();
        applyProjectPricesCommand.RaiseCanExecuteChanged();
        importProjectCommand.RaiseCanExecuteChanged();
    }

    private bool CanImportCurrentProject() => HasProject && host.Session.Materiales.Count > 0;

    private bool CanApplyProjectPrices() => HasProject && PreviewUpdates.Count > 0;

    private void CreateNewEntry()
    {
        var entry = new PriceBankEntry
        {
            Codigo = $"NUEVO-{Guid.NewGuid():N}".Substring(0, 14),
            Descripcion = "Nuevo material",
            Unidad = "",
            Categoria = "General",
            MatUf = 0m,
            MoUf = 0m,
            MonedaPrecio = Moneda.UF,
            FechaPrecio = DateTime.Today,
            OrigenPrecio = "Edición manual",
            ProyectoOrigen = HasProject ? host.Session.ProjectInfo.Nombre : ""
        };

        var vm = new PriceBankEntryVm(entry);
        entries.Insert(0, vm);
        entriesView.Refresh();
        SelectedEntry = vm;
        StatusMessage = "Fila nueva creada. Complete los campos y guarde.";
        ShowEmptyState = false;
        UpdateSummary();
    }

    private void SaveSelectedEntry()
    {
        if (SelectedEntry == null)
            return;

        if (string.IsNullOrWhiteSpace(SelectedEntry.Codigo))
        {
            WpfDialogService.Info("Banco de precios", "El código no puede quedar vacío.");
            return;
        }

        var originalCode = SelectedEntry.OriginalCodigo;
        var savedCode = SelectedEntry.Codigo;
        bool renamed = !string.Equals(originalCode, SelectedEntry.Codigo, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(originalCode);

        if (renamed)
            store.Delete(originalCode);

        SelectedEntry.Source.ActualizadoEn = AppClock.Now;
        store.Upsert(SelectedEntry.Source);
        SelectedEntry.MarkSavedAs(SelectedEntry.Codigo);

        BuildFilterOptions();
        entriesView.Refresh();
        UpdateSummary();
        StatusMessage = $"'{savedCode}' guardado en el banco de precios.";
    }

    private void DeleteSelectedEntry()
    {
        if (SelectedEntry == null)
            return;

        string codigo = SelectedEntry.Codigo;
        if (!WpfDialogService.Confirm("Eliminar precio",
                $"¿Eliminar '{codigo}' del banco de precios? Esta acción no se puede deshacer.",
                isWarning: true))
            return;

        if (!string.IsNullOrWhiteSpace(SelectedEntry.OriginalCodigo))
            store.Delete(SelectedEntry.OriginalCodigo);
        else
            store.Delete(codigo);

        entries.Remove(SelectedEntry);
        SelectedEntry = null;
        entriesView.Refresh();
        BuildFilterOptions();
        UpdateSummary();
        ReloadProjectPreview();
        StatusMessage = $"'{codigo}' fue eliminado.";
        ShowEmptyState = entries.Count == 0;
    }

    private void ClearFilters()
    {
        SearchText = "";
        SelectedCategory = "Todos";
        SelectedProvider = "Todos";
        SelectedCurrency = "Todas";
        entriesView.Refresh();
        UpdateSummary();
        StatusMessage = "Filtros limpiados.";
    }

    private void ImportFromFile()
    {
        var file = PromptPriceFile();
        if (file == null)
            return;

        try
        {
            if (entries.Any(x => x.HasChanges) &&
                !WpfDialogService.Confirm("Cambios sin guardar",
                    "Hay cambios sin guardar. ¿Desea descartarlos antes de importar un archivo?",
                    isWarning: true))
                return;

            var parsed = PriceBankSeeder.ParseFile(file);
            if (parsed.Count == 0)
            {
                WpfDialogService.Info("Importar precios", "El archivo no contiene registros válidos.");
                return;
            }

            var materials = parsed.Select(MapEntryToMaterial).ToList();
            var result = priceBank.ImportFromProject(materials, Path.GetFileNameWithoutExtension(file) ?? "");
            Refresh();
            ImportSummary = $"Archivo: {Path.GetFileName(file)} · filas: {result.MaterialesProcesados:N0} · consolidadas: {result.EntradasGuardadas:N0}";
            AppendImportLog(ImportSummary);
            StatusMessage = "Importación completada.";
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Importar precios", ex.Message);
            StatusMessage = ex.Message;
        }
    }

    private void ImportCurrentProject()
    {
        if (!CanImportCurrentProject())
        {
            WpfDialogService.Info("Banco de precios", "Abra un proyecto con materiales antes de importar al banco.");
            return;
        }

        try
        {
            if (entries.Any(x => x.HasChanges) &&
                !WpfDialogService.Confirm("Cambios sin guardar",
                    "Hay cambios sin guardar. ¿Desea descartarlos antes de actualizar desde el proyecto?",
                    isWarning: true))
                return;

            var result = priceBank.ImportFromProject(host.Session.Materiales, host.Session.ProjectInfo.Nombre);
            Refresh();
            ImportSummary = $"Proyecto: {host.Session.ProjectInfo.Nombre} · materiales: {result.MaterialesProcesados:N0} · consolidados: {result.EntradasGuardadas:N0}";
            AppendImportLog(ImportSummary);
            StatusMessage = "Banco actualizado desde el proyecto activo.";
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Actualizar banco", ex.Message);
            StatusMessage = ex.Message;
        }
    }

    private void ApplyProjectPrices()
    {
        if (!CanApplyProjectPrices())
            return;

        if (!WpfDialogService.Confirm("Aplicar precios",
                "Se aplicarán los precios del banco al proyecto activo. La operación quedará marcada como cambio.",
                isWarning: true))
            return;

        try
        {
            var updates = priceBank.ApplyBankPricesToProject(
                host.Session.Materiales,
                host.Session.ProjectInfo,
                PreviewUpdates.Select(x => x.Source).ToList(),
                host.Session.ProjectInfo.ValorUfClp,
                allowWhenFrozen: false);

            if (updates.Status == PriceBankApplyStatus.Applied && updates.AppliedCount > 0)
            {
                host.Session.MarkDirty("materiales");
                StatusMessage = $"Aplicados {updates.AppliedCount:N0} precios al proyecto.";
                ReloadProjectPreview();
                UpdateSummary();
            }
            else if (updates.Status == PriceBankApplyStatus.BlockedByFrozenPrices)
            {
                WpfDialogService.Info("Aplicar precios", "El proyecto está congelado. No se aplicaron cambios.");
            }
            else
            {
                WpfDialogService.Info("Aplicar precios", "No hay precios nuevos para aplicar.");
            }
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Aplicar precios", ex.Message);
            StatusMessage = ex.Message;
        }
    }

    private void AppendImportLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        importLog.Insert(0, $"{DateTime.Now:HH:mm} · {message}");
        while (importLog.Count > 6)
            importLog.RemoveAt(importLog.Count - 1);
    }

    private static MaterialRow MapEntryToMaterial(PriceBankEntry entry) => new()
    {
        Codigo = entry.Codigo ?? "",
        Descripcion = entry.Descripcion ?? "",
        Unidad = entry.Unidad ?? "",
        Categoria = entry.Categoria ?? "",
        MatUf = entry.MatUf,
        MoUf = entry.MoUf,
        MonedaPrecio = string.IsNullOrWhiteSpace(entry.MonedaPrecio) ? Moneda.UF : entry.MonedaPrecio,
        Proveedor = entry.Proveedor ?? "",
        Marca = entry.Marca ?? "",
        FechaPrecio = entry.FechaPrecio == default ? DateTime.Today : entry.FechaPrecio,
        OrigenPrecio = string.IsNullOrWhiteSpace(entry.OrigenPrecio) ? "Importación de banco" : entry.OrigenPrecio,
    };

    private static string? PromptPriceFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Importar banco de precios",
            Filter = "Archivos Excel o CSV|*.xlsx;*.xlsm;*.csv|Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|CSV (*.csv)|*.csv|Todos los archivos|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private void SelectByCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return;

        var match = entries.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase));
        if (match != null)
            SelectedEntry = match;
    }
}

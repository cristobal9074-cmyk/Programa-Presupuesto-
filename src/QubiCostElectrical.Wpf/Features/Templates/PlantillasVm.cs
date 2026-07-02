using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Auth;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Templates;

// ─── Formato de intercambio de biblioteca APU ─────────────────────────────────
internal sealed class ApuTemplateLibraryFile
{
    public string Format { get; set; } = "QubiCostElectrical.ApuTemplateLibrary";
    public int Version { get; set; } = 1;
    public DateTime ExportedAt { get; set; } = AppClock.Now;
    public List<ApuTemplateRow> Templates { get; set; } = new();
}

// ─── VM de un ítem de plantilla APU ──────────────────────────────────────────
public sealed class ApuTemplateItemVm : ViewModelBase
{
    public ApuTemplateItemVm(ApuTemplateRow row)
    {
        Source = row;
        RecursoCount = TryDeserializeCount(row.JsonRecursos);
    }

    public ApuTemplateRow Source { get; }
    public string Nombre => Source.Nombre;
    public string Categoria => Source.Categoria;
    public string Descripcion => Source.Descripcion;
    public string Unidad => Source.Unidad;
    public int RecursoCount { get; }
    public DateTime ActualizadoEn => Source.ActualizadoEn;
    public string ActualizadoLabel => Source.ActualizadoEn.ToString("dd/MM/yyyy");

    private static int TryDeserializeCount(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return 0;
        try
        {
            var rows = JsonSerializer.Deserialize<List<ApuRecursoRow>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return rows?.Count ?? 0;
        }
        catch { return 0; }
    }
}

// ─── VM de un conjunto eléctrico ─────────────────────────────────────────────
public sealed class ConjuntoItemVm : ViewModelBase
{
    public ConjuntoItemVm(ConjuntoElectricoRow row)
    {
        Source = row;
    }

    public ConjuntoElectricoRow Source { get; }
    public string Codigo => Source.Codigo;
    public string Nombre => Source.Nombre;
    public string TipoConjunto => Source.TipoConjunto;
    public string Descripcion => Source.Descripcion;
    public string Unidad => Source.Unidad;
    public int RecursoCount => Source.Recursos?.Count ?? 0;
    public string ActualizadoLabel => Source.ActualizadoEn.ToString("dd/MM/yyyy");
}

// ─── VM principal de Plantillas y Conjuntos ───────────────────────────────────
public sealed class PlantillasVm : ViewModelBase, IRefreshablePage
{
    private readonly IShellNavigationHost shell;
    private readonly BudgetProjectSession session;
    private readonly IApuTemplateStore? templateStore;
    private readonly ConjuntoElectricoService conjuntoSvc = new();

    private ApuTemplateItemVm? selectedTemplate;
    private ConjuntoItemVm? selectedConjunto;
    private string templateFilter = "";
    private string conjuntoFilter = "";
    private bool showEmptyState = false;
    private string statusMessage = "";
    private int activeTab;

    public PlantillasVm(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        session = host.Session;
        templateStore = TryGetTemplateStore();

        Templates = new ObservableCollection<ApuTemplateItemVm>();
        Conjuntos = new ObservableCollection<ConjuntoItemVm>();
        TemplateRecursos = new ObservableCollection<ApuRecursoRow>();
        ConjuntoRecursos = new ObservableCollection<ConjuntoRecursoRow>();

        CreateTemplateCommand = new RelayCommand(CreateTemplate, () => templateStore != null);
        DeleteTemplateCommand = new RelayCommand<ApuTemplateItemVm>(DeleteTemplate, t => t != null);
        DuplicateTemplateCommand = new RelayCommand<ApuTemplateItemVm>(DuplicateTemplate, t => t != null);
        RenameTemplateCommand = new RelayCommand<ApuTemplateItemVm>(RenameTemplate, t => t != null);
        ImportCommand = new RelayCommand(ImportLibrary, () => templateStore != null);
        ExportCommand = new RelayCommand(ExportLibrary, () => templateStore != null && Templates.Count > 0 && host.Permissions.CanExportDocuments);

        Load();
    }

    public ObservableCollection<ApuTemplateItemVm> Templates { get; }
    public ObservableCollection<ConjuntoItemVm> Conjuntos { get; }
    public ObservableCollection<ApuRecursoRow> TemplateRecursos { get; }
    public ObservableCollection<ConjuntoRecursoRow> ConjuntoRecursos { get; }

    public ApuTemplateItemVm? SelectedTemplate
    {
        get => selectedTemplate;
        set
        {
            if (!SetProperty(ref selectedTemplate, value)) return;
            LoadTemplateRecursos(value);
            ((RelayCommand<ApuTemplateItemVm>)DeleteTemplateCommand).RaiseCanExecuteChanged();
            ((RelayCommand<ApuTemplateItemVm>)DuplicateTemplateCommand).RaiseCanExecuteChanged();
            ((RelayCommand<ApuTemplateItemVm>)RenameTemplateCommand).RaiseCanExecuteChanged();
        }
    }

    public ConjuntoItemVm? SelectedConjunto
    {
        get => selectedConjunto;
        set
        {
            if (!SetProperty(ref selectedConjunto, value)) return;
            LoadConjuntoRecursos(value);
        }
    }

    public string TemplateFilter
    {
        get => templateFilter;
        set { SetProperty(ref templateFilter, value); ApplyTemplateFilter(); }
    }

    public string ConjuntoFilter
    {
        get => conjuntoFilter;
        set { SetProperty(ref conjuntoFilter, value); ApplyConjuntoFilter(); }
    }

    public bool ShowEmptyState { get => showEmptyState; private set => SetProperty(ref showEmptyState, value); }
    public string StatusMessage { get => statusMessage; private set => SetProperty(ref statusMessage, value); }
    public int ActiveTab { get => activeTab; set => SetProperty(ref activeTab, value); }
    public bool HasTemplateStore => templateStore != null;
    public int KpiConjuntosCount => Conjuntos.Count;
    public int KpiTemplatesCount => Templates.Count;
    public int KpiTotalRecursos => Conjuntos.Sum(c => c.RecursoCount) + Templates.Sum(t => t.RecursoCount);

    public ICommand CreateTemplateCommand { get; }
    public ICommand DeleteTemplateCommand { get; }
    public ICommand DuplicateTemplateCommand { get; }
    public ICommand RenameTemplateCommand { get; }
    public ICommand ImportCommand { get; }
    public ICommand ExportCommand { get; }

    public void Refresh() => Load();

    public void Load()
    {
        LoadTemplates();
        LoadConjuntos();
        // APU templates son globales; no requieren proyecto abierto.
        // Conjuntos eléctricos sí son del proyecto, pero la vista muestra ambas pestañas.
        ShowEmptyState = templateStore == null && Conjuntos.Count == 0;
        UpdateKpis();
        ((RelayCommand)ExportCommand).RaiseCanExecuteChanged();
    }

    private void LoadTemplates()
    {
        Templates.Clear();
        if (templateStore == null) return;
        var filter = templateFilter.Trim();
        var all = string.IsNullOrWhiteSpace(filter)
            ? templateStore.GetAll()
            : templateStore.Search(filter);
        foreach (var t in all) Templates.Add(new ApuTemplateItemVm(t));
    }

    private void LoadConjuntos()
    {
        Conjuntos.Clear();
        var filter = conjuntoFilter.Trim().ToLowerInvariant();
        foreach (var c in session.ConjuntosElectricos ?? new List<ConjuntoElectricoRow>())
        {
            if (string.IsNullOrWhiteSpace(filter) ||
                c.Nombre.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                c.Codigo.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                Conjuntos.Add(new ConjuntoItemVm(c));
            }
        }
    }

    private void LoadTemplateRecursos(ApuTemplateItemVm? item)
    {
        TemplateRecursos.Clear();
        if (item == null || string.IsNullOrWhiteSpace(item.Source.JsonRecursos)) return;
        try
        {
            var rows = JsonSerializer.Deserialize<List<ApuRecursoRow>>(item.Source.JsonRecursos,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (rows != null) foreach (var r in rows) TemplateRecursos.Add(r);
        }
        catch { /* json inválido — ignorar */ }
    }

    private void LoadConjuntoRecursos(ConjuntoItemVm? item)
    {
        ConjuntoRecursos.Clear();
        if (item?.Source.Recursos == null) return;
        foreach (var r in item.Source.Recursos) ConjuntoRecursos.Add(r);
    }

    private void ApplyTemplateFilter() => LoadTemplates();
    private void ApplyConjuntoFilter() => LoadConjuntos();

    private void UpdateKpis()
    {
        OnPropertyChanged(nameof(KpiConjuntosCount));
        OnPropertyChanged(nameof(KpiTemplatesCount));
        OnPropertyChanged(nameof(KpiTotalRecursos));
    }

    private void CreateTemplate()
    {
        if (templateStore == null) return;

        string? nombre = WpfDialogService.PromptText("Nueva plantilla", "Nombre de la plantilla:", "");
        if (string.IsNullOrWhiteSpace(nombre)) return;

        string? categoria = WpfDialogService.PromptText("Nueva plantilla", "Categoría:", "APU");
        if (categoria == null) return;

        var row = new ApuTemplateRow
        {
            Nombre = nombre.Trim(),
            Categoria = string.IsNullOrWhiteSpace(categoria) ? "APU" : categoria.Trim(),
            Descripcion = "",
            Unidad = "GL",
            JsonRecursos = "[]",
        };
        templateStore.Save(row);
        LoadTemplates();
        SelectedTemplate = Templates.FirstOrDefault(t =>
            string.Equals(t.Source.Id, row.Id, StringComparison.OrdinalIgnoreCase));
        UpdateKpis();
        ((RelayCommand)ExportCommand).RaiseCanExecuteChanged();
    }

    private void DeleteTemplate(ApuTemplateItemVm? item)
    {
        if (item == null || templateStore == null) return;
        if (!WpfDialogService.Confirm("Eliminar plantilla",
            $"¿Eliminar '{item.Nombre}'? Esta acción no se puede deshacer.", isWarning: true))
            return;
        templateStore.Delete(item.Source.Id);
        Templates.Remove(item);
        if (SelectedTemplate == item) SelectedTemplate = null;
        UpdateKpis();
        ((RelayCommand)ExportCommand).RaiseCanExecuteChanged();
        StatusMessage = $"Plantilla '{item.Nombre}' eliminada.";
    }

    private void DuplicateTemplate(ApuTemplateItemVm? item)
    {
        if (item == null || templateStore == null) return;
        var clone = new ApuTemplateRow
        {
            Nombre = item.Nombre + " (copia)",
            Categoria = item.Categoria,
            Descripcion = item.Descripcion,
            Unidad = item.Unidad,
            JsonRecursos = item.Source.JsonRecursos,
        };
        templateStore.Save(clone);
        Templates.Add(new ApuTemplateItemVm(clone));
        UpdateKpis();
        ((RelayCommand)ExportCommand).RaiseCanExecuteChanged();
    }

    private void RenameTemplate(ApuTemplateItemVm? item)
    {
        if (item == null || templateStore == null) return;

        string? nuevoNombre = WpfDialogService.PromptText(
            "Renombrar plantilla", "Nuevo nombre:", item.Nombre);
        if (string.IsNullOrWhiteSpace(nuevoNombre) ||
            string.Equals(nuevoNombre.Trim(), item.Nombre, StringComparison.Ordinal))
            return;

        item.Source.Nombre = nuevoNombre.Trim();
        item.Source.ActualizadoEn = AppClock.Now;
        templateStore.Save(item.Source);
        LoadTemplates();
        SelectedTemplate = Templates.FirstOrDefault(t =>
            string.Equals(t.Source.Id, item.Source.Id, StringComparison.OrdinalIgnoreCase));
        StatusMessage = $"Plantilla renombrada a '{nuevoNombre.Trim()}'.";
    }

    private void ImportLibrary()
    {
        if (templateStore == null) return;

        string? path = WpfDialogService.PromptOpenJson("Importar biblioteca de plantillas APU");
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

        try
        {
            var imported = ParseLibraryFile(path);
            if (imported.Count == 0)
            {
                WpfDialogService.Info("Importar biblioteca", "El archivo no contiene plantillas APU reconocidas.");
                return;
            }

            int added = 0;
            int updated = 0;
            var existing = templateStore.GetAll().ToDictionary(
                t => t.Nombre.Trim().ToUpperInvariant(), t => t);

            foreach (var tpl in imported)
            {
                string key = (tpl.Nombre ?? "").Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(key)) continue;

                if (existing.TryGetValue(key, out var found))
                {
                    tpl.Id = found.Id;
                    tpl.CreadoEn = found.CreadoEn;
                    updated++;
                }
                else
                {
                    added++;
                }
                templateStore.Save(tpl);
            }

            LoadTemplates();
            UpdateKpis();
            ((RelayCommand)ExportCommand).RaiseCanExecuteChanged();
            StatusMessage = $"Biblioteca importada: +{added} nuevas, {updated} actualizadas.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Templates", "Falló importar biblioteca de plantillas", ex);
            WpfDialogService.Error("Importar biblioteca", OperationFailureMessages.ToUserMessage(ex));
        }
    }

    private void ExportLibrary()
    {
        if (templateStore == null) return;

        string defaultName = "PlantillasAPU_" + AppClock.Now.ToString("yyyyMMdd");
        string? path = WpfDialogService.PromptSaveJson(defaultName);
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            var all = templateStore.GetAll().ToList();
            var file = new ApuTemplateLibraryFile
            {
                ExportedAt = AppClock.Now,
                Templates = all
            };
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };
            string json = JsonSerializer.Serialize(file, options);
            File.WriteAllText(path, json, Encoding.UTF8);
            StatusMessage = $"{all.Count} plantilla(s) exportadas a {Path.GetFileName(path)}.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Templates", "Falló exportar biblioteca de plantillas", ex);
            WpfDialogService.Error("Exportar biblioteca", OperationFailureMessages.ToUserMessage(ex));
        }
    }

    private static List<ApuTemplateRow> ParseLibraryFile(string path)
    {
        string json = File.ReadAllText(path, Encoding.UTF8);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        // Intentar formato nativo ApuTemplateLibraryFile
        try
        {
            var lib = JsonSerializer.Deserialize<ApuTemplateLibraryFile>(json, options);
            if (lib?.Templates != null && lib.Templates.Count > 0)
                return lib.Templates;
        }
        catch { /* continuar */ }

        // Intentar lista directa de ApuTemplateRow
        try
        {
            var direct = JsonSerializer.Deserialize<List<ApuTemplateRow>>(json, options);
            if (direct != null && direct.Count > 0)
                return direct;
        }
        catch { /* continuar */ }

        throw new InvalidDataException("El archivo JSON no contiene plantillas APU reconocidas.");
    }

    private static IApuTemplateStore? TryGetTemplateStore()
    {
        try { return new ApuTemplateStore(); }
        catch { return null; }
    }
}

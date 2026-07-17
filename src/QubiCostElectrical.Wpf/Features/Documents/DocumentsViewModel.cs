using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Documents;

public sealed class AntecedenteRowVm : ViewModelBase
{
    private readonly AntecedenteTecnicoRow row;
    private readonly Action? markDirty;

    public AntecedenteRowVm(AntecedenteTecnicoRow row, Action? markDirty = null)
    {
        this.row = row;
        this.markDirty = markDirty;
    }

    public AntecedenteTecnicoRow Model => row;

    public string Tipo { get => row.Tipo; set { row.Tipo = value; OnPropertyChanged(); } }
    public string Codigo { get => row.Codigo; set { row.Codigo = value; OnPropertyChanged(); } }
    public string Revision { get => row.Revision; set { row.Revision = value; OnPropertyChanged(); } }
    public string Descripcion { get => row.Descripcion; set { row.Descripcion = value; OnPropertyChanged(); } }
    public string Disciplina { get => row.Disciplina; set { row.Disciplina = value; OnPropertyChanged(); } }

    public DateTime? FechaDocumento
    {
        get => row.FechaDocumento == DateTime.MinValue ? null : row.FechaDocumento;
        set { row.FechaDocumento = value ?? DateTime.Today; OnPropertyChanged(); OnPropertyChanged(nameof(FechaDocumentoText)); }
    }

    public string FechaDocumentoText
    {
        get => FechaDocumento?.ToString("dd/MM/yyyy") ?? "";
        set
        {
            if (DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dt))
                FechaDocumento = dt;
            else if (string.IsNullOrWhiteSpace(value))
                FechaDocumento = null;
            OnPropertyChanged();
        }
    }

    public bool EsVigente { get => row.EsVigente; set { row.EsVigente = value; OnPropertyChanged(); OnPropertyChanged(nameof(EstadoLabel)); markDirty?.Invoke(); } }
    public bool EsPendienteMandante { get => row.EsPendienteMandante; set { row.EsPendienteMandante = value; OnPropertyChanged(); OnPropertyChanged(nameof(EstadoLabel)); markDirty?.Invoke(); } }
    public bool EsExclusion { get => row.EsExclusion; set { row.EsExclusion = value; OnPropertyChanged(); markDirty?.Invoke(); } }
    public bool EsSupuesto { get => row.EsSupuesto; set { row.EsSupuesto = value; OnPropertyChanged(); markDirty?.Invoke(); } }
    public bool IncluidoEnAlcance { get => row.IncluidoEnAlcance; set { row.IncluidoEnAlcance = value; OnPropertyChanged(); markDirty?.Invoke(); } }

    public string ResponsableRevision { get => row.ResponsableRevision; set { row.ResponsableRevision = value; OnPropertyChanged(); } }
    public string Notas { get => row.Notas; set { row.Notas = value; OnPropertyChanged(); } }
    public string RutaArchivo
    {
        get => row.RutaArchivo;
        set { row.RutaArchivo = value; OnPropertyChanged(); OnPropertyChanged(nameof(RutaArchivoNombre)); }
    }

    public string RutaArchivoNombre => string.IsNullOrWhiteSpace(row.RutaArchivo) ? "" : System.IO.Path.GetFileName(row.RutaArchivo);

    public string EstadoLabel => EsPendienteMandante ? "Pendiente mandante" : (EsVigente ? "Vigente" : "Histórico");

    public void RefreshEstado() => OnPropertyChanged(nameof(EstadoLabel));
}

public sealed class DocumentsViewModel : ViewModelBase, IPageWithPendingChanges, IRefreshablePage
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private readonly List<AntecedenteRowVm> allRows = new();
    private AntecedenteRowVm? selectedRow;
    private string searchText = "";
    private string tipoFilter = "Todos";
    private bool sinFechaCorte = true;
    private DateTime? fechaCorte;
    private string summaryText = "";
    private string statusMessage = "";
    private bool showEmptyState = true;
    private bool isDirty;

    public DocumentsViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        FilteredRows = new ObservableCollection<AntecedenteRowVm>();
        TipoOptions = new ObservableCollection<string>(new[] { "Todos" }.Concat(AntecedenteTecnicoTipo.All));

        AddAntecedenteCommand = new RelayCommand(AddAntecedenteConTipo, () => !ShowEmptyState && !host.Session.IsReadOnly);
        DuplicateCommand = new RelayCommand(DuplicateSelected, () => SelectedRow != null && !host.Session.IsReadOnly);
        RemoveCommand = new RelayCommand(RemoveSelected, () => SelectedRow != null && !host.Session.IsReadOnly);
        MarkVigenteCommand = new RelayCommand(MarkVigente, () => SelectedRow != null && !host.Session.IsReadOnly);
        AttachFileCommand = new RelayCommand(AttachFile, () => SelectedRow != null && !host.Session.IsReadOnly);
        OpenAttachedFileCommand = new RelayCommand(OpenAttachedFile, () => SelectedRow != null && !string.IsNullOrWhiteSpace(SelectedRow.RutaArchivo));
        SaveCommand = new RelayCommand(Save, () => HasPendingChanges && !host.Session.IsReadOnly);
        CancelCommand = new RelayCommand(Cancel, () => HasPendingChanges && !host.Session.IsReadOnly);
        SyncPlanosCommand = new RelayCommand(SyncPlanos, () => !ShowEmptyState && !host.Session.IsReadOnly);
        AppendExclusionsCommand = new RelayCommand(() => AppendExclusions(replace: false), () => !ShowEmptyState && !host.Session.IsReadOnly);
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
        ExportPdfCommand = new RelayCommand(ExportPdf, () => !ShowEmptyState);
    }

    public ObservableCollection<AntecedenteRowVm> FilteredRows { get; }
    public ObservableCollection<string> TipoOptions { get; }
    public ObservableCollection<string> TipoChoices { get; } = new(AntecedenteTecnicoTipo.All);

    public AntecedenteRowVm? SelectedRow
    {
        get => selectedRow;
        set
        {
            SetProperty(ref selectedRow, value);
            RaiseSelectionCommands();
        }
    }

    public string SearchText
    {
        get => searchText;
        set { if (SetProperty(ref searchText, value)) ApplyFilter(); }
    }

    public string TipoFilter
    {
        get => tipoFilter;
        set { if (SetProperty(ref tipoFilter, value)) ApplyFilter(); }
    }

    public bool SinFechaCorte
    {
        get => sinFechaCorte;
        set
        {
            if (!SetProperty(ref sinFechaCorte, value))
                return;
            if (value)
                FechaCorte = null;
            MarkDirtyLocal();
        }
    }

    public DateTime? FechaCorte
    {
        get => fechaCorte;
        set
        {
            if (!SetProperty(ref fechaCorte, value))
                return;
            if (value != null)
                sinFechaCorte = false;
            OnPropertyChanged(nameof(SinFechaCorte));
            MarkDirtyLocal();
        }
    }

    public string SummaryText
    {
        get => summaryText;
        private set => SetProperty(ref summaryText, value);
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set
        {
            if (!SetProperty(ref showEmptyState, value))
                return;
            RaiseToolbarCommandStates();
        }
    }

    public bool HasPendingChanges => isDirty;

    public int KpiPlanosCount => allRows.Count(r => string.Equals(r.Tipo, AntecedenteTecnicoTipo.Plano, StringComparison.OrdinalIgnoreCase));
    public int KpiEspecCount => allRows.Count(r => string.Equals(r.Tipo, AntecedenteTecnicoTipo.Especificacion, StringComparison.OrdinalIgnoreCase));
    public int KpiAddendasCount => allRows.Count(r => string.Equals(r.Tipo, AntecedenteTecnicoTipo.Addenda, StringComparison.OrdinalIgnoreCase));
    public int KpiConsultasCount => host.Documents.CountConsultasAbiertas();
    public bool HasPendingAddendas => KpiAddendasCount > 0;

    public string SyncPlanosHelp => "Copia planos vigentes al listado de planos de la oferta PDF.";
    public string AppendExclusionsHelp => "Agrega exclusiones marcadas al texto de exclusiones de la oferta.";

    public ICommand AddAntecedenteCommand { get; }
    public ICommand DuplicateCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand MarkVigenteCommand { get; }
    public ICommand AttachFileCommand { get; }
    public ICommand OpenAttachedFileCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand SyncPlanosCommand { get; }
    public ICommand AppendExclusionsCommand { get; }
    public ICommand OpenProjectCommand { get; }
    public ICommand ExportPdfCommand { get; }

    public void Refresh() => Load();

    public void Load()
    {
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        if (ShowEmptyState)
        {
            allRows.Clear();
            FilteredRows.Clear();
            SummaryText = "";
            isDirty = false;
            return;
        }

        host.Documents.DiscardChanges();
        allRows.Clear();
        foreach (var row in host.Documents.GetRows())
            allRows.Add(new AntecedenteRowVm(row, OnRowEdited));

        fechaCorte = host.Documents.GetFechaCorte();
        sinFechaCorte = fechaCorte == null;
        OnPropertyChanged(nameof(FechaCorte));
        OnPropertyChanged(nameof(SinFechaCorte));

        var summary = host.Documents.Summarize();
        SummaryText = $"{summary.Total} documentos · {summary.Planos} planos · {summary.PendientesMandante} pendientes";
        isDirty = false;
        StatusMessage = "";
        ApplyFilter();
        NotifyDirty();
        NotifyKpisChanged();
    }

    public bool TryDiscardChanges()
    {
        if (!HasPendingChanges)
            return true;
        Cancel();
        return true;
    }

    private void AddAntecedenteConTipo()
    {
        if (host.Session.IsReadOnly)
            return;
        var tipo = WpfDialogService.PromptChoice(
            "Agregar antecedente",
            "Tipo de antecedente a agregar:",
            AntecedenteTecnicoTipo.All);
        if (tipo == null)
            return;
        AddNew(tipo);
    }

    private void AddNew(string tipo)
    {
        if (host.Session.IsReadOnly)
            return;
        var folderPath = WpfDialogService.PromptSelectFolder($"Seleccionar carpeta con archivos de tipo \"{tipo}\"");
        if (folderPath == null)
            return;

        var filePaths = WpfDialogService.PromptSelectFilesInFolder(folderPath, "Agregar antecedente");
        if (filePaths.Length == 0)
            return;

        AddFiles(tipo, filePaths);
    }

    // Separado de AddNew() para poder testear el comportamiento de agregado masivo (dedup +
    // un solo refiltrado al final) sin depender de los diálogos reales de carpeta/archivo.
    internal void AddFiles(string tipo, string[] filePaths)
    {
        var existingCodes = allRows
            .Where(x => string.Equals(x.Tipo, tipo, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Codigo?.Trim() ?? "")
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // ApplyFilter() recorre y reordena TODA la lista (host.Documents.Filter). Llamarlo una
        // vez POR ARCHIVO al importar una carpeta grande de planos (habitual: decenas o cientos
        // de PDFs) es O(n²) y se siente lento/pegado; se agrega cada fila en crudo y se refiltra
        // una sola vez al final.
        AntecedenteRowVm? last = null;
        int skipped = 0;
        foreach (var filePath in filePaths)
        {
            var codigo = System.IO.Path.GetFileNameWithoutExtension(filePath);
            if (!string.IsNullOrWhiteSpace(codigo) && existingCodes.Contains(codigo))
            {
                skipped++;
                continue;
            }
            last = AddOneRowRaw(tipo, filePath);
            if (!string.IsNullOrWhiteSpace(codigo))
                existingCodes.Add(codigo);
        }

        if (last != null)
        {
            EnsureVisibleInFilter(tipo);
            ApplyFilter();
            SelectedRow = last;
            MarkDirtyLocal();
            NotifyKpisChanged();
        }
        if (skipped > 0)
            StatusMessage = $"{skipped} archivo(s) omitido(s) por tener el mismo código que un registro \"{tipo}\" existente.";
    }

    private AntecedenteRowVm AddOneRowRaw(string tipo, string? filePath)
    {
        var row = host.Documents.AddNew(tipo);
        var vm = new AntecedenteRowVm(row, OnRowEdited);
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            vm.RutaArchivo = filePath;
            if (string.IsNullOrWhiteSpace(vm.Codigo))
                vm.Codigo = System.IO.Path.GetFileNameWithoutExtension(filePath);
        }
        allRows.Add(vm);
        return vm;
    }

    private void EnsureVisibleInFilter(string tipo)
    {
        if (!string.Equals(TipoFilter, "Todos", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(TipoFilter, tipo, StringComparison.OrdinalIgnoreCase))
            TipoFilter = "Todos";
    }

    private void DuplicateSelected()
    {
        if (host.Session.IsReadOnly || SelectedRow == null) return;
        var copy = host.Documents.Duplicate(SelectedRow.Model);
        var vm = new AntecedenteRowVm(copy, OnRowEdited);
        allRows.Add(vm);
        EnsureVisibleInFilter(copy.Tipo);
        ApplyFilter();
        SelectedRow = vm;
        MarkDirtyLocal();
        NotifyKpisChanged();
    }

    private void RemoveSelected()
    {
        if (host.Session.IsReadOnly || SelectedRow == null) return;
        if (!WpfDialogService.Confirm("Quitar antecedente", "¿Quitar el registro seleccionado?", isWarning: true))
            return;
        host.Documents.Remove(SelectedRow.Model);
        allRows.Remove(SelectedRow);
        SelectedRow = null;
        ApplyFilter();
        MarkDirtyLocal();
        NotifyKpisChanged();
    }

    private void NotifyKpisChanged()
    {
        OnPropertyChanged(nameof(KpiPlanosCount));
        OnPropertyChanged(nameof(KpiEspecCount));
        OnPropertyChanged(nameof(KpiAddendasCount));
        OnPropertyChanged(nameof(KpiConsultasCount));
        OnPropertyChanged(nameof(HasPendingAddendas));
    }

    private void MarkVigente()
    {
        if (host.Session.IsReadOnly || SelectedRow == null) return;
        host.Documents.MarkVigente(SelectedRow.Model);
        foreach (var row in allRows)
            row.RefreshEstado();
        MarkDirtyLocal();
    }

    private void AttachFile()
    {
        if (host.Session.IsReadOnly || SelectedRow == null) return;
        var path = WpfDialogService.PromptOpenDocument();
        if (path == null) return;
        SelectedRow.RutaArchivo = path;
        ((RelayCommand)OpenAttachedFileCommand).RaiseCanExecuteChanged();
        MarkDirtyLocal();
    }

    private void OpenAttachedFile()
    {
        var path = SelectedRow?.RutaArchivo;
        if (string.IsNullOrWhiteSpace(path))
            return;
        if (!System.IO.File.Exists(path))
        {
            WpfDialogService.Warning("Abrir archivo", $"El archivo no se encuentra en la ruta guardada:\n{path}");
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Error("Documents", "Falló abrir archivo adjunto de antecedente", ex);
            WpfDialogService.Error("Abrir archivo", OperationFailureMessages.ToUserMessage(ex));
        }
    }

    private void Save()
    {
        if (host.Session.IsReadOnly)
            return;
        host.Documents.SetFechaCorte(SinFechaCorte ? null : FechaCorte);
        host.Documents.SaveChanges();
        isDirty = false;
        StatusMessage = "Antecedentes guardados en el proyecto. Use Guardar en la barra superior para persistir el archivo.";
        shell.RefreshChrome();
        NotifyDirty();
        Load();
    }

    private void Cancel()
    {
        host.Documents.DiscardChanges();
        Load();
    }

    private void SyncPlanos()
    {
        if (host.Session.IsReadOnly)
            return;
        bool fromDraft = HasPendingChanges;
        int count = host.Documents.SyncPlanosToOffer();
        if (count > 0)
            host.Session.MarkDirty("project_info");
        StatusMessage = count > 0
            ? fromDraft
                ? $"Se sincronizaron {count} planos vigentes del borrador actual a la oferta."
                : $"Se sincronizaron {count} planos vigentes a la oferta."
            : "No había planos vigentes para sincronizar.";
        shell.RefreshChrome();
    }

    private void AppendExclusions(bool replace)
    {
        if (host.Session.IsReadOnly)
            return;
        int count = host.Documents.AppendExclusionsToOffer(replace);
        if (count > 0)
            host.Session.MarkDirty("project_info");
        StatusMessage = count > 0
            ? $"Se incorporaron {count} exclusiones al texto de oferta."
            : "No había exclusiones marcadas para incorporar.";
        shell.RefreshChrome();
    }

    private void ApplyFilter()
    {
        var filtered = host.Documents.Filter(SearchText, TipoFilter);
        var ids = filtered.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        FilteredRows.Clear();
        foreach (var vm in allRows.Where(x => ids.Contains(x.Model.Id)))
            FilteredRows.Add(vm);
    }

    private void MarkDirtyLocal()
    {
        if (host.Session.IsReadOnly)
            return;
        isDirty = true;
        NotifyDirty();
    }

    private void NotifyDirty()
    {
        OnPropertyChanged(nameof(HasPendingChanges));
        ((RelayCommand)SaveCommand).RaiseCanExecuteChanged();
        ((RelayCommand)CancelCommand).RaiseCanExecuteChanged();
        RaiseToolbarCommandStates();
        shell.RefreshChrome();
    }

    private void RaiseToolbarCommandStates()
    {
        ((RelayCommand)AddAntecedenteCommand).RaiseCanExecuteChanged();
        ((RelayCommand)SyncPlanosCommand).RaiseCanExecuteChanged();
        ((RelayCommand)AppendExclusionsCommand).RaiseCanExecuteChanged();
    }

    private void RaiseSelectionCommands()
    {
        ((RelayCommand)DuplicateCommand).RaiseCanExecuteChanged();
        ((RelayCommand)RemoveCommand).RaiseCanExecuteChanged();
        ((RelayCommand)MarkVigenteCommand).RaiseCanExecuteChanged();
        ((RelayCommand)AttachFileCommand).RaiseCanExecuteChanged();
        ((RelayCommand)OpenAttachedFileCommand).RaiseCanExecuteChanged();
    }

    public void OnGridEdited() => OnRowEdited();

    private void OnRowEdited()
    {
        MarkDirtyLocal();
        NotifyKpisChanged();
    }

    private void ExportPdf()
    {
        try
        {
            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Archivo PDF (*.pdf)|*.pdf",
                FileName = $"Antecedentes_{host.Session.ProjectInfo.Nombre ?? "Proyecto"}.pdf"
            };

            if (sfd.ShowDialog() == true)
            {
                DocumentsPdfExporter.Export(host.Session.ProjectInfo, FilteredRows.ToList(), sfd.FileName);
                WpfDialogService.Info("Exportación Exitosa", $"Se ha exportado el registro de antecedentes a {sfd.FileName}");
            }
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Error al exportar", $"Ocurrió un error al generar el PDF: {ex.Message}");
        }
    }
}

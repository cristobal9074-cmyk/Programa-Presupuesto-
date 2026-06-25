using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.Delivery;

public sealed class DeliveryViewModel : ViewModelBase, IRefreshablePage
{
    private readonly WpfAppHost host;
    private readonly RelayCommand refreshCommand;
    private readonly RelayCommand saveOfferSettingsCommand;
    private readonly RelayCommand previewCommand;
    private readonly RelayCommand deliverCommand;
    private readonly RelayCommand pickLogoCommand;
    private readonly RelayCommand pickSignatureCommand;
    private readonly RelayCommand openPreviewFolderCommand;

    private bool isBusy;
    private string projectTitle = "Proyecto sin nombre";
    private string clientName = "Cliente sin nombre";
    private string stateText = "Borrador";
    private string versionText = "Rev 0";
    private decimal totalUf;
    private string summaryText = "Sin proyecto abierto.";
    private int blockers;
    private int warnings;
    private decimal confidencePct;
    private string exportReadinessText = "Bloqueado";
    private string deliverySummaryText = "Selecciona los documentos para preparar la entrega.";
    private bool hasProject;

    public DeliveryViewModel(WpfAppHost host)
    {
        this.host = host;
        refreshCommand = new RelayCommand(Refresh);
        saveOfferSettingsCommand = new RelayCommand(SaveOfferSettings);
        previewCommand = new RelayCommand(async () => await PreviewAsync(), CanExport);
        deliverCommand = new RelayCommand(async () => await DeliverAsync(), CanExport);
        pickLogoCommand = new RelayCommand(PickLogo);
        pickSignatureCommand = new RelayCommand(PickSignature);
        openPreviewFolderCommand = new RelayCommand(OpenPreviewFolder, () => ExportResult.PreviewFilePath != null);

        OfferSettings = new OfferSettingsEditorVm(host.Session);
        DocumentSelector = new DeliveryDocumentSelectorVm();
        PreviewService = new DeliveryPreviewService(host);
        ExportResult = new DeliveryExportResultVm();

        host.Session.Changed += (_, _) => App.Current.Dispatcher.InvokeAsync(Refresh);
        Refresh();
    }

    public OfferSettingsEditorVm OfferSettings { get; }
    public DeliveryDocumentSelectorVm DocumentSelector { get; }
    public DeliveryPreviewService PreviewService { get; }
    public DeliveryExportResultVm ExportResult { get; }

    public ObservableCollection<string> DocumentErrors { get; } = new();

    public string ProjectTitle
    {
        get => projectTitle;
        private set => SetProperty(ref projectTitle, value);
    }

    public string ClientName
    {
        get => clientName;
        private set => SetProperty(ref clientName, value);
    }

    public string StateText
    {
        get => stateText;
        private set => SetProperty(ref stateText, value);
    }

    public string VersionText
    {
        get => versionText;
        private set => SetProperty(ref versionText, value);
    }

    public decimal TotalUf
    {
        get => totalUf;
        private set => SetProperty(ref totalUf, value);
    }

    public string SummaryText
    {
        get => summaryText;
        private set => SetProperty(ref summaryText, value);
    }

    public int Blockers
    {
        get => blockers;
        private set => SetProperty(ref blockers, value);
    }

    public int Warnings
    {
        get => warnings;
        private set => SetProperty(ref warnings, value);
    }

    public decimal ConfidencePct
    {
        get => confidencePct;
        private set => SetProperty(ref confidencePct, value);
    }

    public string ExportReadinessText
    {
        get => exportReadinessText;
        private set => SetProperty(ref exportReadinessText, value);
    }

    public string DeliverySummaryText
    {
        get => deliverySummaryText;
        private set => SetProperty(ref deliverySummaryText, value);
    }

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
                RaiseCanExecuteChanged();
        }
    }

    public bool HasProject
    {
        get => hasProject;
        private set => SetProperty(ref hasProject, value);
    }

    public ICommand RefreshCommand => refreshCommand;
    public ICommand SaveOfferSettingsCommand => saveOfferSettingsCommand;
    public ICommand PreviewCommand => previewCommand;
    public ICommand DeliverCommand => deliverCommand;
    public ICommand PickLogoCommand => pickLogoCommand;
    public ICommand PickSignatureCommand => pickSignatureCommand;
    public ICommand OpenPreviewFolderCommand => openPreviewFolderCommand;

    public void Refresh()
    {
        var snapshot = host.Session.CreateSnapshot();
        var dashboard = host.Dashboard.BuildPageState(snapshot, host.Session.IsDirty, host.Session.StateVersion);

        HasProject = host.ProjectWorkspace.HasOpenProject;
        ProjectTitle = host.Session.ProjectInfo.Nombre;
        ClientName = host.Session.ProjectInfo.Cliente;
        StateText = string.IsNullOrWhiteSpace(host.Session.ProjectInfo.EstadoPresupuesto) ? "Borrador" : host.Session.ProjectInfo.EstadoPresupuesto;
        VersionText = host.Session.ProjectInfo.OfertaPdf?.RevisionTag ?? "Rev 0";
        TotalUf = dashboard.Cost.TotalVentaUf;
        ConfidencePct = dashboard.Alerts.ConfidencePct;
        Blockers = dashboard.Alerts.BlockingCount;
        Warnings = dashboard.Alerts.WarningCount;
        ExportReadinessText = dashboard.Alerts.ReadyToExport ? "Listo para entregar" : "Revisar antes de exportar";
        SummaryText = HasProject
            ? $"{dashboard.Cost.TotalVentaUf:N3} UF · {dashboard.Alerts.TotalIssues:N0} alertas · {dashboard.Alerts.WarningCount:N0} advertencias"
            : "Sin proyecto abierto.";

        OfferSettings.LoadFromSession();
        ExportResult.Clear();

        UpdateDeliverySummary();
        RaiseCanExecuteChanged();
    }

    private void UpdateDeliverySummary()
    {
        var selected = DocumentSelector.Documents.Where(d => d.IsSelected).ToList();
        if (!HasProject)
        {
            DeliverySummaryText = "Abre un proyecto para preparar la oferta.";
            return;
        }

        if (selected.Count == 0)
        {
            DeliverySummaryText = "Selecciona al menos un documento para incluir en la entrega.";
            return;
        }

        DeliverySummaryText = $"{selected.Count} documento(s) seleccionado(s) para entrega.";
    }

    private bool CanExport() => HasProject && Blockers == 0 && !IsBusy && DocumentSelector.Documents.Any(d => d.IsSelected);

    private void SaveOfferSettings()
    {
        if (!HasProject) return;
        OfferSettings.ApplyToSession();
        host.Session.MarkDirty("project_info");
        WpfDialogService.Info("Oferta", "Configuración de oferta guardada.");
    }

    private void PickLogo()
    {
        var path = host.FileDialog.PromptOpenFile("Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos|*.*");
        if (path != null)
            OfferSettings.LogoPath = path;
    }

    private void OpenPreviewFolder()
    {
        var path = ExportResult.PreviewFilePath;
        if (path == null) return;
        var folder = System.IO.Path.GetDirectoryName(path);
        if (folder != null)
            host.FileOpener.OpenFolder(folder);
    }

    private void PickSignature()
    {
        var path = host.FileDialog.PromptOpenFile("Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos|*.*");
        if (path != null)
            OfferSettings.SignatureImagePath = path;
    }

    private async Task PreviewAsync()
    {
        if (!CanExport() || IsBusy) return;

        IsBusy = true;
        try
        {
            var result = await PreviewService.GeneratePreviewAsync(DocumentSelector.GetSelectedContext(host.Session));
            if (result.IsSuccess)
            {
                ExportResult.SetPreview(result.FilePath, result.OpenResult);
                openPreviewFolderCommand.RaiseCanExecuteChanged();

                if (result.OpenResult == FileOpenResult.ViewerFailed)
                {
                    WpfDialogService.Warning("Vista previa",
                        $"El documento se generó correctamente, pero no se pudo abrir el visor.{Environment.NewLine}" +
                        $"Puedes abrir el archivo manualmente en:{Environment.NewLine}{result.FilePath}");
                }
                else
                {
                    WpfDialogService.Info("Vista previa", $"Documento generado:{Environment.NewLine}{result.FilePath}");
                }
            }
            else
            {
                ExportResult.SetPreview(null);
                WpfDialogService.Error("Vista previa", result.ErrorMessage ?? "Error al generar la vista previa.");
            }
        }
        catch (Exception ex)
        {
            ExportResult.SetPreview(null);
            WpfDialogService.Error("Vista previa", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DeliverAsync()
    {
        if (!CanExport() || IsBusy) return;

        var folder = host.FileDialog.PromptFolder("Selecciona la carpeta de destino para los documentos de entrega");
        if (folder == null) return;

        IsBusy = true;
        try
        {
            SaveOfferSettings();
            var ctx = DocumentSelector.GetSelectedContext(host.Session);
            var selectedIds = DocumentSelector.GetSelectedDocumentIds();
            var baseName = ProjectTextValidator.MakeSafeFileName(ProjectTitle);
            var results = await PreviewService.ExportAllAsync(ctx, folder, selectedIds, baseName);
            ExportResult.SetResults(results);

            var successCount = results.Count(r => r.IsSuccess);
            var failCount = results.Count(r => !r.IsSuccess);

            DocumentErrors.Clear();
            foreach (var fail in results.Where(r => !r.IsSuccess))
                DocumentErrors.Add($"{fail.DocumentType}: {fail.ErrorMessage}");

            if (failCount == 0)
            {
                WpfDialogService.Info("Entrega", $"Todos los documentos ({successCount}) se generaron correctamente en:{Environment.NewLine}{folder}");
            }
            else
            {
                WpfDialogService.Info("Entrega", $"{successCount} documento(s) generado(s), {failCount} con errores.{Environment.NewLine}Revisa la sección de resultados para más detalles.");
            }
        }
        catch (Exception ex)
        {
            WpfDialogService.Error("Entrega", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RaiseCanExecuteChanged()
    {
        previewCommand.RaiseCanExecuteChanged();
        deliverCommand.RaiseCanExecuteChanged();
    }
}

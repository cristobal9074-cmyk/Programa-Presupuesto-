using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Project;

public sealed class ProjectAuditEntryVm
{
    public ProjectAuditEntryVm(ProjectAuditEntryRow row)
    {
        OccurredAtLabel = row.OccurredAt == default ? "" : row.OccurredAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.CurrentCulture);
        UserDisplayName = string.IsNullOrWhiteSpace(row.UserDisplayName) ? row.UserEmail : row.UserDisplayName;
        MachineName = row.MachineName;
        Action = row.Action;
        Detail = string.IsNullOrWhiteSpace(row.Detail)
            ? string.Join(" · ", new[] { row.Entity, row.Field, row.NewValue }.Where(s => !string.IsNullOrWhiteSpace(s)))
            : row.Detail;
    }

    public string OccurredAtLabel { get; }
    public string UserDisplayName { get; }
    public string MachineName { get; }
    public string Action { get; }
    public string Detail { get; }
}

public sealed class ProjectViewModel : ViewModelBase, IPageWithPendingChanges, IPageWithCommitChanges, IRefreshablePage
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private ProjectEditSnapshot snapshot = new();
    private ProjectEditSnapshot? baseline;
    private string validationSummary = "";
    private bool showEmptyState = true;

    public ProjectViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        SaveCommand = new RelayCommand(Save, () => HasPendingChanges && !ShowEmptyState && !host.Session.IsReadOnly);
        CancelCommand = new RelayCommand(Cancel, () => HasPendingChanges && !ShowEmptyState && !host.Session.IsReadOnly);
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
    }

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set => SetProperty(ref showEmptyState, value);
    }

    public string Nombre { get => snapshot.Nombre; set { snapshot.Nombre = value; OnPropertyChanged(); NotifyDirty(); } }
    public string Cliente { get => snapshot.Cliente; set { snapshot.Cliente = value; OnPropertyChanged(); NotifyDirty(); } }
    public string Ubicacion { get => snapshot.Ubicacion; set { snapshot.Ubicacion = value; OnPropertyChanged(); NotifyDirty(); } }
    public string TipoProyecto { get => snapshot.TipoProyecto; set { snapshot.TipoProyecto = value; OnPropertyChanged(); NotifyDirty(); } }
    public string UsuarioNombre { get => snapshot.UsuarioNombre; set { snapshot.UsuarioNombre = value; OnPropertyChanged(); NotifyDirty(); } }
    public string UsuarioRol { get => snapshot.UsuarioRol; set { snapshot.UsuarioRol = value; OnPropertyChanged(); NotifyDirty(); } }
    public string MonedaPresupuesto { get => snapshot.MonedaPresupuesto; set { snapshot.MonedaPresupuesto = value; OnPropertyChanged(); NotifyDirty(); } }
    public string EstadoPresupuesto { get => snapshot.EstadoPresupuesto; set { snapshot.EstadoPresupuesto = value; OnPropertyChanged(); NotifyDirty(); } }

    public string ValorUfClpText
    {
        get => snapshot.ValorUfClp > 0 ? snapshot.ValorUfClp.ToString("N2", CultureInfo.CurrentCulture) : "";
        set
        {
            if (decimal.TryParse(value.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                snapshot.ValorUfClp = parsed;
            else if (string.IsNullOrWhiteSpace(value))
                snapshot.ValorUfClp = 0;
            OnPropertyChanged();
            NotifyDirty();
        }
    }

    public string TipoCambioUsdText
    {
        get => snapshot.TipoCambioUsdClp > 0 ? snapshot.TipoCambioUsdClp.ToString("N2", CultureInfo.CurrentCulture) : "";
        set
        {
            if (decimal.TryParse(value.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                snapshot.TipoCambioUsdClp = parsed;
            else if (string.IsNullOrWhiteSpace(value))
                snapshot.TipoCambioUsdClp = 0;
            OnPropertyChanged();
            NotifyDirty();
        }
    }

    public string GastosGeneralesText
    {
        get => snapshot.GastosGeneralesPct.ToString("N1", CultureInfo.CurrentCulture);
        set { if (decimal.TryParse(value.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) snapshot.GastosGeneralesPct = v; OnPropertyChanged(); NotifyDirty(); }
    }

    public string UtilidadText
    {
        get => snapshot.UtilidadPct.ToString("N1", CultureInfo.CurrentCulture);
        set { if (decimal.TryParse(value.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) snapshot.UtilidadPct = v; OnPropertyChanged(); NotifyDirty(); }
    }

    public string MetrosCuadradosText
    {
        get => snapshot.MetrosCuadrados > 0 ? snapshot.MetrosCuadrados.ToString("N2", CultureInfo.CurrentCulture) : "";
        set { if (decimal.TryParse(value.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) snapshot.MetrosCuadrados = v; else if (string.IsNullOrWhiteSpace(value)) snapshot.MetrosCuadrados = 0; OnPropertyChanged(); NotifyDirty(); }
    }

    public string ScopeText { get => snapshot.ScopeText; set { snapshot.ScopeText = value; OnPropertyChanged(); NotifyDirty(); } }
    public string ExclusionsText { get => snapshot.ExclusionsText; set { snapshot.ExclusionsText = value; OnPropertyChanged(); NotifyDirty(); } }
    public string ValidityDaysText
    {
        get => snapshot.ValidityDays.ToString(CultureInfo.CurrentCulture);
        set { if (int.TryParse(value, out var days)) snapshot.ValidityDays = days; OnPropertyChanged(); NotifyDirty(); }
    }

    public string FechaCreacionLabel { get; private set; } = "No disponible";
    public string FechaModificacionLabel { get; private set; } = "No disponible";
    public string CodigoProyectoLabel { get; } = "No disponible";
    public string MandanteLabel { get; } = "No disponible (use Cliente)";

    public string ValidationSummary
    {
        get => validationSummary;
        private set => SetProperty(ref validationSummary, value);
    }

    public bool HasPendingChanges => baseline != null && !SnapshotsEqual(snapshot, baseline);
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand OpenProjectCommand { get; }
    public ObservableCollection<ProjectAuditEntryVm> AuditEntries { get; } = new();

    public void Refresh() => Load();

    public void Load()
    {
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        if (ShowEmptyState)
        {
            baseline = null;
            ValidationSummary = "";
            OnPropertyChanged(nameof(HasPendingChanges));
            return;
        }

        snapshot = host.ProjectEdit.Load();
        baseline = Clone(snapshot);
        var project = host.Session.ProjectInfo;
        FechaCreacionLabel = project.FechaCreacion == DateTime.MinValue ? "No disponible" : project.FechaCreacion.ToString("dd/MM/yyyy");
        FechaModificacionLabel = project.FechaModificacion == DateTime.MinValue ? "No disponible" : project.FechaModificacion.ToString("dd/MM/yyyy HH:mm");
        ReloadAuditEntries();
        ValidationSummary = "";
        NotifyAll();
    }

    public bool TryDiscardChanges()
    {
        if (!HasPendingChanges)
            return true;
        Cancel();
        return true;
    }

    public bool TryApplyChanges()
    {
        Save();
        return !HasPendingChanges;
    }

    private void ReloadAuditEntries()
    {
        AuditEntries.Clear();
        foreach (var entry in host.Audit.GetRecentEntries(300))
            AuditEntries.Add(new ProjectAuditEntryVm(entry));
    }

    private void Save()
    {
        if (host.Session.IsReadOnly)
            return;
        var errors = host.ProjectEdit.Validate(snapshot);
        if (errors.Count > 0)
        {
            ValidationSummary = string.Join(Environment.NewLine, errors);
            return;
        }

        host.ProjectEdit.Apply(snapshot);
        baseline = Clone(snapshot);
        ValidationSummary = "Cambios aplicados al proyecto. Use Guardar en la barra superior para persistir el archivo.";
        shell.RefreshChrome();
        OnPropertyChanged(nameof(HasPendingChanges));
        ((RelayCommand)SaveCommand).RaiseCanExecuteChanged();
        ((RelayCommand)CancelCommand).RaiseCanExecuteChanged();
    }

    private void Cancel()
    {
        if (host.Session.IsReadOnly)
            return;
        host.ProjectEdit.Discard();
        Load();
        ((RelayCommand)SaveCommand).RaiseCanExecuteChanged();
        ((RelayCommand)CancelCommand).RaiseCanExecuteChanged();
    }

    private void NotifyDirty()
    {
        OnPropertyChanged(nameof(HasPendingChanges));
        ((RelayCommand)SaveCommand).RaiseCanExecuteChanged();
        ((RelayCommand)CancelCommand).RaiseCanExecuteChanged();
        shell.RefreshChrome();
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(Nombre));
        OnPropertyChanged(nameof(Cliente));
        OnPropertyChanged(nameof(Ubicacion));
        OnPropertyChanged(nameof(TipoProyecto));
        OnPropertyChanged(nameof(UsuarioNombre));
        OnPropertyChanged(nameof(UsuarioRol));
        OnPropertyChanged(nameof(MonedaPresupuesto));
        OnPropertyChanged(nameof(EstadoPresupuesto));
        OnPropertyChanged(nameof(ValorUfClpText));
        OnPropertyChanged(nameof(TipoCambioUsdText));
        OnPropertyChanged(nameof(GastosGeneralesText));
        OnPropertyChanged(nameof(UtilidadText));
        OnPropertyChanged(nameof(MetrosCuadradosText));
        OnPropertyChanged(nameof(ScopeText));
        OnPropertyChanged(nameof(ExclusionsText));
        OnPropertyChanged(nameof(ValidityDaysText));
        OnPropertyChanged(nameof(FechaCreacionLabel));
        OnPropertyChanged(nameof(FechaModificacionLabel));
        OnPropertyChanged(nameof(HasPendingChanges));
    }

    private static ProjectEditSnapshot Clone(ProjectEditSnapshot source) => new()
    {
        Nombre = source.Nombre,
        Cliente = source.Cliente,
        Ubicacion = source.Ubicacion,
        TipoProyecto = source.TipoProyecto,
        UsuarioNombre = source.UsuarioNombre,
        UsuarioRol = source.UsuarioRol,
        MonedaPresupuesto = source.MonedaPresupuesto,
        EstadoPresupuesto = source.EstadoPresupuesto,
        ValorUfClp = source.ValorUfClp,
        TipoCambioUsdClp = source.TipoCambioUsdClp,
        GastosGeneralesPct = source.GastosGeneralesPct,
        UtilidadPct = source.UtilidadPct,
        MetrosCuadrados = source.MetrosCuadrados,
        ScopeText = source.ScopeText,
        ExclusionsText = source.ExclusionsText,
        ValidityDays = source.ValidityDays
    };

    private static bool SnapshotsEqual(ProjectEditSnapshot a, ProjectEditSnapshot b) =>
        a.Nombre == b.Nombre && a.Cliente == b.Cliente && a.Ubicacion == b.Ubicacion
        && a.TipoProyecto == b.TipoProyecto && a.UsuarioNombre == b.UsuarioNombre && a.UsuarioRol == b.UsuarioRol
        && a.MonedaPresupuesto == b.MonedaPresupuesto && a.EstadoPresupuesto == b.EstadoPresupuesto
        && a.ValorUfClp == b.ValorUfClp && a.TipoCambioUsdClp == b.TipoCambioUsdClp
        && a.GastosGeneralesPct == b.GastosGeneralesPct && a.UtilidadPct == b.UtilidadPct
        && a.MetrosCuadrados == b.MetrosCuadrados && a.ScopeText == b.ScopeText
        && a.ExclusionsText == b.ExclusionsText && a.ValidityDays == b.ValidityDays;
}

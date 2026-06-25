using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Wpf.Features.ChangeOrders;

public sealed class ChangeOrdersViewModel : INotifyPropertyChanged, IDisposable, IRefreshablePage
{
    private readonly WpfAppHost _host;
    private ChangeOrderRowVm? _selected;
    private string _filterEstado = "";
    private string _searchText = "";

    // ── Delegates sobreescribibles en tests ────────────────────────────────
    internal Func<ChangeOrderRow, bool, bool> ShowEditor = (oc, isNew) =>
        ChangeOrderEditorDialog.Show(oc, isNew);

    internal Func<string, bool> ConfirmDelete = msg =>
        WpfDialogService.Confirm("Eliminar orden de cambio", msg, isWarning: true);

    internal Func<string, string, bool> ConfirmTransition = (title, msg) =>
        WpfDialogService.Confirm(title, msg, isWarning: false);

    public ObservableCollection<ChangeOrderRowVm> Items { get; } = new();

    public ChangeOrderRowVm? Selected
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value)) return;
            OnPropertyChanged(nameof(CanEdit));
            OnPropertyChanged(nameof(CanDelete));
            OnPropertyChanged(nameof(CanEnviarRevision));
            OnPropertyChanged(nameof(CanAprobar));
            OnPropertyChanged(nameof(CanRechazar));
            OnPropertyChanged(nameof(CanReabrir));
        }
    }

    public string FilterEstado
    {
        get => _filterEstado;
        set { if (Set(ref _filterEstado, value)) ApplyFilter(); }
    }

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) ApplyFilter(); }
    }

    // ── Capacidades de acción ──────────────────────────────────────────────
    public bool CanEdit           => Selected != null && !ChangeOrderStateMachine.IsLocked(Selected.Estado) && !_host.Session.IsReadOnly;
    public bool CanDelete         => Selected != null && !ChangeOrderStateMachine.IsLocked(Selected.Estado) && !_host.Session.IsReadOnly;
    public bool CanEnviarRevision => Selected != null && ChangeOrderStateMachine.IsTransitionAllowed(Selected.Estado, "En revisión") && !_host.Session.IsReadOnly;
    public bool CanAprobar        => Selected != null && ChangeOrderStateMachine.IsTransitionAllowed(Selected.Estado, "Aprobado") && !_host.Session.IsReadOnly;
    public bool CanRechazar       => Selected != null && ChangeOrderStateMachine.IsTransitionAllowed(Selected.Estado, "Rechazado") && !_host.Session.IsReadOnly;
    public bool CanReabrir        => Selected != null && ChangeOrderStateMachine.IsTransitionAllowed(Selected.Estado, "Borrador") && Selected.Estado == "Rechazado" && !_host.Session.IsReadOnly;

    // ── Resumen ────────────────────────────────────────────────────────────
    public int     TotalOrdenes    => _host.Session.OrdenesCambio.Count;
    public int     TotalBorrador   => Count("Borrador");
    public int     TotalEnRevision => Count("En revisión");
    public int     TotalAprobado   => Count("Aprobado");
    public int     TotalRechazado  => Count("Rechazado");
    public decimal MontoAprobado   => _host.Session.OrdenesCambio
                                          .Where(x => x.Estado == "Aprobado")
                                          .Sum(x => x.DeltaVentaUf);
    public decimal MontoPendiente  => _host.Session.OrdenesCambio
                                          .Where(x => x.Estado is "Borrador" or "En revisión")
                                          .Sum(x => x.DeltaVentaUf);

    private bool HasProject => !string.IsNullOrEmpty(_host.Session.CurrentProjectPath);

    public ChangeOrdersViewModel(WpfAppHost host)
    {
        _host = host;
        Reload();
    }

    // ── IRefreshablePage ──────────────────────────────────────────────────
    public void Refresh() => Reload();

    // ── Comandos ──────────────────────────────────────────────────────────

    public void AddNew()
    {
        if (!HasProject || _host.Session.IsReadOnly) return;
        var oc = new ChangeOrderRow
        {
            Numero             = NextNumero(),
            Titulo             = "Nueva orden de cambio",
            Estado             = "Borrador",
            CreadoPor          = _host.Session.ProjectInfo.UsuarioNombre,
            GastosGeneralesPct = _host.Session.ProjectInfo.GastosGeneralesPct,
            UtilidadPct        = _host.Session.ProjectInfo.UtilidadPct,
        };

        var before = _host.Session.CreateSnapshot();
        if (!ShowEditor(oc, true)) return;

        _host.UndoService.PushSnapshot(before, "Nueva orden de cambio");
        _host.Session.OrdenesCambio.Add(oc);
        _host.Session.MarkDirty("ordenes_cambio");
        Reload();
        Selected = Items.FirstOrDefault(i => i.Id == oc.Id);
    }

    public void EditSelected()
    {
        if (_host.Session.IsReadOnly || Selected is not { } vm) return;
        if (ChangeOrderStateMachine.IsLocked(vm.Estado)) return;
        var oc = FindRow(vm.Id);
        if (oc == null) return;

        var before = _host.Session.CreateSnapshot();
        if (!ShowEditor(oc, false)) return;
        _host.UndoService.PushSnapshot(before, $"Editar orden {oc.Numero}");

        oc.FechaModificacion = AppClock.Now;
        _host.Session.MarkDirty("ordenes_cambio");
        Reload();
        Selected = Items.FirstOrDefault(i => i.Id == oc.Id);
    }

    public void DeleteSelected()
    {
        if (_host.Session.IsReadOnly || Selected is not { } vm) return;
        if (ChangeOrderStateMachine.IsLocked(vm.Estado)) return;
        var oc = FindRow(vm.Id);
        if (oc == null) return;

        if (!ConfirmDelete($"¿Eliminar «{oc.Numero} — {oc.Titulo}»? Esta acción no se puede deshacer."))
            return;

        _host.UndoService.PushUndoPoint(_host.Session, $"Eliminar orden {oc.Numero}");
        _host.Session.OrdenesCambio.Remove(oc);
        _host.Session.MarkDirty("ordenes_cambio");
        Reload();
    }

    public void EnviarARevision()
    {
        if (!CanEnviarRevision) return;
        var oc = FindRow(Selected!.Id);
        if (oc == null) return;
        _host.UndoService.PushUndoPoint(_host.Session, $"Enviar a revisión {oc.Numero}");
        Transition(oc, "En revisión");
    }

    public void AprobarSelected()
    {
        if (!CanAprobar) return;
        var oc = FindRow(Selected!.Id);
        if (oc == null) return;
        if (!ConfirmTransition("Aprobar orden", $"¿Aprobar «{oc.Numero}»? Una vez aprobada no podrá editarse."))
            return;
        _host.UndoService.PushUndoPoint(_host.Session, $"Aprobar orden {oc.Numero}");
        Transition(oc, "Aprobado");
    }

    public void RechazarSelected()
    {
        if (!CanRechazar) return;
        var oc = FindRow(Selected!.Id);
        if (oc == null) return;
        if (!ConfirmTransition("Rechazar orden", $"¿Rechazar «{oc.Numero}»?"))
            return;
        _host.UndoService.PushUndoPoint(_host.Session, $"Rechazar orden {oc.Numero}");
        Transition(oc, "Rechazado");
    }

    public void ReabrirSelected()
    {
        if (!CanReabrir) return;
        var oc = FindRow(Selected!.Id);
        if (oc == null) return;
        if (!ConfirmTransition("Reabrir orden", $"¿Reabrir «{oc.Numero}» y pasarla a Borrador?"))
            return;
        _host.UndoService.PushUndoPoint(_host.Session, $"Reabrir orden {oc.Numero}");
        Transition(oc, "Borrador");
    }

    // ── Estado vacío ──────────────────────────────────────────────────────
    public bool HasNoProject => !HasProject;

    // ── Helpers internos ──────────────────────────────────────────────────

    private void Transition(ChangeOrderRow oc, string newEstado)
    {
        oc.Estado = newEstado;
        oc.FechaModificacion = AppClock.Now;
        _host.Session.MarkDirty("ordenes_cambio");
        Reload();
        Selected = Items.FirstOrDefault(i => i.Id == oc.Id);
    }

    private void Reload()
    {
        var prevId = _selected?.Id;
        Items.Clear();

        if (!HasProject)
        {
            RefreshSummary();
            return;
        }

        var all = _host.Session.OrdenesCambio
            .OrderByDescending(r => r.FechaCreacion)
            .ToList();

        var filtered = FilterItems(all);

        int seq = 1;
        foreach (var row in filtered)
            Items.Add(new ChangeOrderRowVm(row, seq++));

        Selected = Items.FirstOrDefault(i => i.Id == prevId);
        RefreshSummary();
    }

    private IEnumerable<ChangeOrderRow> FilterItems(IEnumerable<ChangeOrderRow> source)
    {
        if (!string.IsNullOrWhiteSpace(_filterEstado))
            source = source.Where(r => r.Estado == _filterEstado);

        if (!string.IsNullOrWhiteSpace(_searchText))
        {
            var q = _searchText.Trim().ToUpperInvariant();
            source = source.Where(r =>
                r.Numero.ToUpperInvariant().Contains(q) ||
                r.Titulo.ToUpperInvariant().Contains(q) ||
                r.CreadoPor.ToUpperInvariant().Contains(q) ||
                r.Nota.ToUpperInvariant().Contains(q));
        }

        return source;
    }

    private void ApplyFilter() => Reload();

    private void RefreshSummary()
    {
        OnPropertyChanged(nameof(TotalOrdenes));
        OnPropertyChanged(nameof(TotalBorrador));
        OnPropertyChanged(nameof(TotalEnRevision));
        OnPropertyChanged(nameof(TotalAprobado));
        OnPropertyChanged(nameof(TotalRechazado));
        OnPropertyChanged(nameof(MontoAprobado));
        OnPropertyChanged(nameof(MontoPendiente));
        OnPropertyChanged(nameof(HasNoProject));
    }

    private string NextNumero()
    {
        int max = 0;
        foreach (var oc in _host.Session.OrdenesCambio)
        {
            if (oc.Numero.StartsWith("OC-") &&
                int.TryParse(oc.Numero[3..], out int n) && n > max)
                max = n;
        }
        return $"OC-{max + 1:D3}";
    }

    private ChangeOrderRow? FindRow(string id) =>
        _host.Session.OrdenesCambio.FirstOrDefault(r => r.Id == id);

    private int Count(string estado) =>
        _host.Session.OrdenesCambio.Count(x => x.Estado == estado);


    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose() { }
}

public sealed class ChangeOrderRowVm
{
    private readonly ChangeOrderRow _row;

    public ChangeOrderRowVm(ChangeOrderRow row, int seq)
    {
        _row = row;
        Seq  = seq;
    }

    public string   Id               => _row.Id;
    public int      Seq              { get; }
    public string   Numero           => _row.Numero;
    public string   Titulo           => _row.Titulo;
    public string   Estado           => _row.Estado;
    public string   CreadoPor        => _row.CreadoPor;
    public DateTime FechaCreacion    => _row.FechaCreacion;
    public DateTime FechaModificacion => _row.FechaModificacion;
    public decimal  DeltaVentaUf     => _row.DeltaVentaUf;
    public decimal  DeltaCostoUf     => _row.DeltaCostoUf;
    public string   Nota             => _row.Nota;

    public string EstadoDisplay => Estado switch
    {
        "Aprobado"    => "✓ Aprobado",
        "Rechazado"   => "✗ Rechazado",
        "En revisión" => "◷ En revisión",
        _             => "○ Borrador"
    };

    public string FechaDisplay      => FechaCreacion.ToString("dd/MM/yyyy");
    public string ModificadoDisplay => FechaModificacion.ToString("dd/MM/yyyy");
    public string DeltaDisplay      => $"{DeltaVentaUf:+0.###;-0.###;0} UF";
    public bool   EsBorrador        => Estado == "Borrador";
    public bool   EsAprobado        => Estado == "Aprobado";
}

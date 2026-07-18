using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Epp;

public sealed class EppItemVm
{
    public string Concepto { get; init; } = "";
    public decimal Cantidad { get; init; }
    public decimal PrecioUnitario { get; init; }
    public decimal Total => Math.Round(Cantidad * PrecioUnitario);
    public string CantidadLabel => $"{Cantidad:N2}";
    public string PrecioLabel => $"$ {PrecioUnitario:N0}";
    public string TotalLabel => $"$ {Total:N0}";
}

public sealed class EppSeccionVm
{
    public string Titulo { get; init; } = "";
    public string Badge { get; init; } = "";
    public ObservableCollection<EppItemVm> Items { get; } = new();
    public decimal Subtotal => Items.Sum(i => i.Total);
    public string SubtotalLabel => $"$ {Subtotal:N0}";
    public bool HasItems => Items.Count > 0;
}

public sealed class EppViewModel : ViewModelBase, IRefreshablePage
{
    private readonly IShellNavigationHost shell;
    private readonly WpfAppHost host;
    private bool showEmptyState = true;

    // KPIs
    private decimal totalEpp;
    private decimal totalMoDirecta;
    private decimal totalMoIndirecta;
    private decimal totalAccOpcionales;

    public EppViewModel(IShellNavigationHost shell, WpfAppHost host)
    {
        this.shell = shell;
        this.host = host;
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
    }

    public ICommand OpenProjectCommand { get; }
    private bool hasLoaded;

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set => SetProperty(ref showEmptyState, value);
    }

    public decimal TotalEpp { get => totalEpp; private set => SetProperty(ref totalEpp, value); }
    public decimal TotalMoDirecta { get => totalMoDirecta; private set => SetProperty(ref totalMoDirecta, value); }
    public decimal TotalMoIndirecta { get => totalMoIndirecta; private set => SetProperty(ref totalMoIndirecta, value); }
    public decimal TotalAccOpcionales { get => totalAccOpcionales; private set => SetProperty(ref totalAccOpcionales, value); }

    public string TotalEppLabel => $"$ {TotalEpp:N0}";
    public string TotalMoDirectaLabel => $"$ {TotalMoDirecta:N0}";
    public string TotalMoIndirectaLabel => $"$ {TotalMoIndirecta:N0}";
    public string TotalAccOpcionalesLabel => $"$ {TotalAccOpcionales:N0}";

    // Sections
    public ObservableCollection<EppSeccionVm> MoDirectaSecciones { get; } = new();
    public ObservableCollection<EppSeccionVm> MoIndirectaSecciones { get; } = new();
    public ObservableCollection<EppSeccionVm> AccOpcionalesSecciones { get; } = new();

    // Totals
    public string GranTotalLabel => $"$ {TotalEpp:N0}";
    public string FooterText => $"M.O. Directa (3m): {TotalMoDirectaLabel} · M.O. Indirecta (6m): {TotalMoIndirectaLabel} · Acc. Opcionales: {TotalAccOpcionalesLabel}";

    public void Refresh() => Load();

    public void Load()
    {
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        if (ShowEmptyState) return;
        if (hasLoaded) return;
        hasLoaded = true;
        LoadSeedData();
    }

    private void AddItem(EppSeccionVm sec, string concepto, decimal cant, decimal precio)
    {
        sec.Items.Add(new EppItemVm { Concepto = concepto, Cantidad = cant, PrecioUnitario = precio });
    }

    private void LoadSeedData()
    {
        MoDirectaSecciones.Clear();
        MoIndirectaSecciones.Clear();
        AccOpcionalesSecciones.Clear();

        // ── MO Directa (3 meses) ──────────────────────────────────────
        var dirVest = new EppSeccionVm { Titulo = "I — Vestimenta", Badge = "3 meses" };
        AddItem(dirVest, "Zapatos de seguridad", 51.33m, 6900);
        AddItem(dirVest, "Pantalones Jeans", 51.33m, 5050);
        AddItem(dirVest, "Polera", 51.33m, 2800);
        AddItem(dirVest, "Chaquetilla o Geólogo", 51.33m, 4490);
        AddItem(dirVest, "Casco Proseg Azul", 51.33m, 1180);
        AddItem(dirVest, "Barbiquejo", 51.33m, 180);
        MoDirectaSecciones.Add(dirVest);

        var dirAcc = new EppSeccionVm { Titulo = "II — Accesorios", Badge = "3 meses" };
        AddItem(dirAcc, "Antiparras Claras", 51.33m, 1980);
        AddItem(dirAcc, "Protectores Auditivo (Tapón)", 51.33m, 170);
        AddItem(dirAcc, "Guantes Cabritilla", 51.33m, 990);
        AddItem(dirAcc, "Mascarilla Desechable", 51.33m, 720);
        MoDirectaSecciones.Add(dirAcc);

        TotalMoDirecta = MoDirectaSecciones.Sum(s => s.Subtotal);

        // ── MO Indirecta (6 meses) ────────────────────────────────────
        var indVest = new EppSeccionVm { Titulo = "I — Vestimenta", Badge = "6 meses" };
        AddItem(indVest, "Zapatos de seguridad", 9.17m, 30000);
        AddItem(indVest, "Pantalones Jeans", 9.17m, 5050);
        AddItem(indVest, "Polera", 9.17m, 2800);
        AddItem(indVest, "Chaquetilla o Geólogo", 9.17m, 4490);
        AddItem(indVest, "Casco Blanco", 9.17m, 9200);
        AddItem(indVest, "Barbiquejo", 9.17m, 180);
        MoIndirectaSecciones.Add(indVest);

        var indAcc = new EppSeccionVm { Titulo = "II — Accesorios", Badge = "6 meses" };
        AddItem(indAcc, "Antiparras Claras", 9.17m, 1980);
        AddItem(indAcc, "Protectores Auditivo (Tapón)", 9.17m, 170);
        AddItem(indAcc, "Guantes Cabritilla", 9.17m, 990);
        AddItem(indAcc, "Mascarilla Desechable", 9.17m, 720);
        MoIndirectaSecciones.Add(indAcc);

        TotalMoIndirecta = MoIndirectaSecciones.Sum(s => s.Subtotal);

        // ── Accesorios Opcionales ─────────────────────────────────────
        var opc = new EppSeccionVm { Titulo = "III — Elementos Basicos", Badge = "Costo Fijo" };
        AddItem(opc, "Protectores Auditivo (Fono)", 25.67m, 3690);
        AddItem(opc, "Cubrenuca", 51.33m, 590);
        AddItem(opc, "Mascarilla \"Masprot P100\"", 26.00m, 4200);
        AddItem(opc, "Filtros P100", 25.67m, 1790);
        AddItem(opc, "Arnés", 28.00m, 7400);
        AddItem(opc, "Cabos de Vida", 28.00m, 3500);
        AddItem(opc, "Bloqueador Solar", 5.50m, 7590);
        AccOpcionalesSecciones.Add(opc);

        TotalAccOpcionales = AccOpcionalesSecciones.Sum(s => s.Subtotal);
        TotalEpp = TotalMoDirecta + TotalMoIndirecta + TotalAccOpcionales;

        OnPropertyChanged(nameof(TotalEppLabel));
        OnPropertyChanged(nameof(TotalMoDirectaLabel));
        OnPropertyChanged(nameof(TotalMoIndirectaLabel));
        OnPropertyChanged(nameof(TotalAccOpcionalesLabel));
        OnPropertyChanged(nameof(GranTotalLabel));
        OnPropertyChanged(nameof(FooterText));
    }
}

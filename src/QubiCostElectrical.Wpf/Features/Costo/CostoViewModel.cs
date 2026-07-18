using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Dashboard;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Shell;

namespace QubiCostElectrical.Wpf.Features.Costo;

public sealed class CostoRowVm
{
    public string Concepto { get; init; } = "";
    public decimal ValorUf { get; init; }
    public decimal ValorMoneda { get; init; }
    public string Explicacion { get; init; } = "";
    public string Kind { get; init; } = "regular";

    public string ValorUfLabel => $"{ValorUf:N2} UF";
    public string ValorMonedaLabel { get; init; } = "";
}

public sealed class CostoOrigenVm
{
    public string Origen { get; init; } = "";
    public string Descripcion { get; init; } = "";
    public decimal MaterialesUf { get; init; }
    public decimal ManoObraUf { get; init; }
    public decimal EquiposUf { get; init; }
    public decimal TotalUf { get; init; }
}

public sealed class CostoFamiliaVm
{
    public string Familia { get; init; } = "";
    public int MaterialesCount { get; init; }
    public decimal TotalClp { get; init; }
    public decimal TotalUf { get; init; }
    public string TotalLabel { get; init; } = "";
    public string TotalMonedaLabel { get; init; } = "";
    public string CountLabel { get; init; } = "";
}

public sealed class MoDirectaRowVm
{
    public string Cargo { get; init; } = "";
    public string Tag { get; init; } = "Dir";
    public int Dotacion { get; init; }
    public decimal SueldoMensualClp { get; init; }
    public decimal TotalAnualClp => Dotacion * SueldoMensualClp;
    public decimal Pct { get; init; }

    public string DotacionLabel => Dotacion + " contratos";
    public string SueldoLabel => $"$ {SueldoMensualClp:N0}";
    public string TotalLabel => $"$ {TotalAnualClp:N0}";
    public string PctLabel => $"{Pct:N1}";
}

public sealed class MoIndirectaRowVm
{
    public string Cargo { get; init; } = "";
    public string Tag { get; init; } = "Ind";
    public int Dotacion { get; init; }
    public decimal SueldoMensualClp { get; init; }
    public decimal TotalAnualClp => Dotacion * SueldoMensualClp;
    public decimal Pct { get; init; }

    public string DotacionLabel => Dotacion.ToString();
    public string SueldoLabel => $"$ {SueldoMensualClp:N0}";
    public string TotalLabel => $"$ {TotalAnualClp:N0}";
    public string PctLabel => $"{Pct:N1}";
}

public sealed class GastoOpItemVm
{
    public string Concepto { get; init; } = "";
    public string Unidad { get; init; } = "";
    public decimal Cantidad { get; init; }
    public decimal PrecioUnitarioClp { get; init; }
    public string CantidadLabel => $"{Cantidad:N2}";
    public string PrecioLabel => $"$ {PrecioUnitarioClp:N0}";
    public string TotalLabel => $"$ {Cantidad * PrecioUnitarioClp:N0}";
}

public sealed class GastoOpCategoriaVm
{
    public string Codigo { get; init; } = "";
    public string Concepto { get; init; } = "";
    public decimal MontoClp { get; init; }
    public decimal Uf { get; init; }
    public decimal Pct { get; init; }
    public string MontoLabel => $"$ {MontoClp:N0}";
    public string UfLabel => $"{Uf:N2} UF";
    public string PctLabel => $"{Pct:N1}% del GO";
    public ObservableCollection<GastoOpItemVm> Items { get; } = new();
    public bool HasItems => Items.Count > 0;
}

public sealed class CostoViewModel : SessionAwareViewModelBase, IRefreshablePage
{
    private readonly WpfAppHost host;
    private readonly IShellNavigationHost shell;

    private bool showEmptyState = true;
    private bool showFamilias;
    private bool showMoSection;
    private bool showGoSection;
    private string costDirectoLabel = "";
    private string costDirectoSubLabel = "";
    private string totalVentaLabel = "";
    private string totalVentaSubLabel = "";
    private string margenLabel = "";
    private string ufM2Label = "";
    private string ufM2SubLabel = "";
    private string resumenFooterText = "";
    private string currency = "CLP";
    private string totalMoDirectaLabel = "";
    private string totalMoIndirectaLabel = "";
    private string totalMoLabel = "";
    private string totalMoSubLabel = "";
    private decimal moDirectaPct;
    private decimal moIndirectaPct;
    private int totalMoDotacion;
    private string totalGoLabel = "";
    private string totalGoUfLabel = "";

    public CostoViewModel(IShellNavigationHost shell, WpfAppHost host) : base(host)
    {
        this.shell = shell;
        this.host = host;
        OpenProjectCommand = new RelayCommand(() => _ = shell.OpenProjectAsync());
        Refresh();
    }

    // ─── Propiedades ──────────────────────────────────────────────────────────

    public bool ShowEmptyState
    {
        get => showEmptyState;
        private set => SetProperty(ref showEmptyState, value);
    }

    public bool ShowFamilias
    {
        get => showFamilias;
        private set => SetProperty(ref showFamilias, value);
    }

    public bool ShowMoSection
    {
        get => showMoSection;
        private set => SetProperty(ref showMoSection, value);
    }

    public bool ShowGoSection
    {
        get => showGoSection;
        private set => SetProperty(ref showGoSection, value);
    }

    public string CostoDirectoLabel { get => costDirectoLabel; private set => SetProperty(ref costDirectoLabel, value); }
    public string CostoDirectoSubLabel { get => costDirectoSubLabel; private set => SetProperty(ref costDirectoSubLabel, value); }
    public string TotalVentaLabel { get => totalVentaLabel; private set => SetProperty(ref totalVentaLabel, value); }
    public string TotalVentaSubLabel { get => totalVentaSubLabel; private set => SetProperty(ref totalVentaSubLabel, value); }
    public string MargenLabel { get => margenLabel; private set => SetProperty(ref margenLabel, value); }
    public string UfM2Label { get => ufM2Label; private set => SetProperty(ref ufM2Label, value); }
    public string UfM2SubLabel { get => ufM2SubLabel; private set => SetProperty(ref ufM2SubLabel, value); }
    public string ResumenFooterText { get => resumenFooterText; private set => SetProperty(ref resumenFooterText, value); }
    public string Currency { get => currency; private set => SetProperty(ref currency, value); }

    public string TotalMoDirectaLabel { get => totalMoDirectaLabel; private set => SetProperty(ref totalMoDirectaLabel, value); }
    public string TotalMoIndirectaLabel { get => totalMoIndirectaLabel; private set => SetProperty(ref totalMoIndirectaLabel, value); }
    public string TotalMoLabel { get => totalMoLabel; private set => SetProperty(ref totalMoLabel, value); }
    public string TotalMoSubLabel { get => totalMoSubLabel; private set => SetProperty(ref totalMoSubLabel, value); }
    public decimal MoDirectaPct { get => moDirectaPct; private set => SetProperty(ref moDirectaPct, value); }
    public decimal MoIndirectaPct { get => moIndirectaPct; private set => SetProperty(ref moIndirectaPct, value); }
    public int TotalMoDotacion { get => totalMoDotacion; private set => SetProperty(ref totalMoDotacion, value); }
    public string TotalGoLabel { get => totalGoLabel; private set => SetProperty(ref totalGoLabel, value); }
    public string TotalGoUfLabel { get => totalGoUfLabel; private set => SetProperty(ref totalGoUfLabel, value); }

    public ObservableCollection<CostoRowVm> CostRows { get; } = new();
    public ObservableCollection<CostoOrigenVm> Origenes { get; } = new();
    public ObservableCollection<CostoFamiliaVm> Familias { get; } = new();
    public ObservableCollection<MoDirectaRowVm> MoDirectaRows { get; } = new();
    public ObservableCollection<MoIndirectaRowVm> MoIndirectaRows { get; } = new();
    public ObservableCollection<GastoOpCategoriaVm> GastosOperacionales { get; } = new();

    public ICommand OpenProjectCommand { get; }

    // ─── Sesión ───────────────────────────────────────────────────────────────

    protected override void OnSessionChanged(object? sender, ProjectSessionChangedEventArgs e) =>
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(Refresh);

    public void Refresh()
    {
        ShowEmptyState = !host.ProjectWorkspace.HasOpenProject;
        if (ShowEmptyState) return;

        var session = host.Session;
        var project = session.ProjectInfo;
        var data = session.Data;

        var cost = host.Dashboard.BuildCost(data);
        var svc = host.Services.CurrencyConversion;
        var moneda = svc.NormalizeCurrency(project.MonedaPresupuesto);
        var valorUf = project.ValorUfClp;
        var tipoCambio = project.TipoCambioUsdClp;

        Currency = moneda;

        // ─── Familias (desde catálogo de materiales) ────────────────────────
        var familias = Familias;
        familias.Clear();
        var cubicacion = data.Cubicacion ?? Enumerable.Empty<CubicacionRow>();
        var materiales = data.Materiales ?? Enumerable.Empty<MaterialRow>();
        var cubicacionByCode = cubicacion
            .Where(r => !string.IsNullOrWhiteSpace(r.Codigo))
            .ToLookup(r => r.Codigo, StringComparer.OrdinalIgnoreCase);
        var familiaGroups = materiales
            .Where(m => !string.IsNullOrWhiteSpace(m.Categoria) && !string.IsNullOrWhiteSpace(m.Codigo))
            .GroupBy(m => m.Categoria, StringComparer.OrdinalIgnoreCase);
        foreach (var grupo in familiaGroups)
        {
            var codesInFamily = grupo.Select(m => m.Codigo).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var cubRows = codesInFamily.SelectMany(c => cubicacionByCode[c]);
            var totalClp = cubRows.Sum(r => r.MatClp * r.Cantidad + r.MoClp * r.Cantidad);
            var totalUf = cubRows.Sum(r => r.UfTotal);
            var cantTotal = cubRows.Sum(r => Math.Abs(r.Cantidad));
            familias.Add(new CostoFamiliaVm
            {
                Familia = grupo.Key,
                MaterialesCount = codesInFamily.Count,
                TotalClp = totalClp,
                TotalUf = totalUf,
                TotalLabel = $"$ {totalClp:N0}",
                TotalMonedaLabel = $"{totalUf:N2} UF",
                CountLabel = $"{cantTotal:N2} {grupo.First().Unidad ?? ""}"
            });
        }
        ShowFamilias = familias.Count > 0;

        // ─── MO Dotación (desde datos del proyecto o seed) ──────────────────
        RefreshMoSection(data, valorUf);

        // ─── Gastos Operacionales ───────────────────────────────────────────
        RefreshGoSection(data);

        CostoDirectoLabel = $"{cost.CostoDirectoUf:N2} UF";
        CostoDirectoSubLabel = svc.FormatMoneyFromUf(cost.CostoDirectoUf, moneda, valorUf, tipoCambio);
        TotalVentaLabel = $"{cost.TotalVentaUf:N2} UF";
        TotalVentaSubLabel = svc.FormatMoneyFromUf(cost.TotalVentaUf, moneda, valorUf, tipoCambio);
        MargenLabel = $"{cost.MargenRealPct:N1} %";
        UfM2Label = $"{cost.UfM2:N2} UF";
        UfM2SubLabel = project.MetrosCuadrados > 0
            ? $"{project.MetrosCuadrados:N0} m² · {svc.FormatMoneyFromUf(cost.UfM2, moneda, valorUf, tipoCambio)} / m²"
            : "Sin m² configurados";

        var rows = CostRows;
        rows.Clear();

        AddRow(rows, "Mano de obra", cost.ManoObraUf, "Suma de mano de obra valorizada desde APU", moneda, valorUf, tipoCambio);
        AddRow(rows, "Materiales", cost.MaterialesUf, "Suma de materiales valorizados desde cubicación", moneda, valorUf, tipoCambio);
        AddRow(rows, "Equipos", cost.EquiposUf, "Equipos desde APU / costos complementarios", moneda, valorUf, tipoCambio);
        AddRow(rows, "Subcontratos", cost.SubcontratosUf, "Subcontratos desde APU", moneda, valorUf, tipoCambio);
        AddRow(rows, "Herramientas", cost.HerramientasUf, $"Herramientas cuando aplica", moneda, valorUf, tipoCambio);
        AddRow(rows, "Mermas", cost.MermasUf, $"Mermas cuando aplica", moneda, valorUf, tipoCambio);
        AddRow(rows, "Transporte", cost.TransporteUf, "Transporte desde APU", moneda, valorUf, tipoCambio);
        AddRow(rows, "Órdenes de cambio", cost.OrdenesCambioUf, "OC aprobadas — separadas de subcontratos", moneda, valorUf, tipoCambio);

        AddRow(rows, "Costo directo", cost.CostoDirectoUf, "Costo base del presupuesto", moneda, valorUf, tipoCambio, "total");

        AddRow(rows, $"Riesgo", cost.RiesgoUf, $"Imprevistos / riesgo comercial", moneda, valorUf, tipoCambio);
        AddRow(rows, $"Gastos generales", cost.GastosGeneralesUf, $"GG sobre costo directo según política", moneda, valorUf, tipoCambio);

        AddRow(rows, "Subtotal", cost.SubtotalUf, "Costo directo + riesgo + GG", moneda, valorUf, tipoCambio, "subtotal");

        AddRow(rows, "Utilidad", cost.UtilidadUf, "Utilidad sobre subtotal", moneda, valorUf, tipoCambio);
        AddRow(rows, "Descuento", cost.DescuentoUf, "Descuento comercial", moneda, valorUf, tipoCambio);

        AddRow(rows, "Total venta neto", cost.TotalVentaNetoUf, "Total antes de IVA", moneda, valorUf, tipoCambio, "subtotal");

        AddRow(rows, "IVA", cost.IvaUf, "IVA incluido en total", moneda, valorUf, tipoCambio);
        AddRow(rows, "TOTAL VENTA", cost.TotalVentaUf, "Neto + IVA", moneda, valorUf, tipoCambio, "total");

        if (project.MetrosCuadrados > 0)
            AddRow(rows, $"UF / m² ({project.MetrosCuadrados:N0} m²)", cost.UfM2, "Total venta / m²", moneda, valorUf, tipoCambio);

        // Orígenes
        var origenes = Origenes;
        origenes.Clear();
        foreach (var o in cost.OrigenesResumen.OrderByDescending(o => o.TotalUf))
            origenes.Add(new CostoOrigenVm
            {
                Origen = o.Origen,
                Descripcion = o.TotalUf.ToString("N2") + " UF",
                MaterialesUf = o.MaterialesUf,
                ManoObraUf = o.ManoObraUf,
                EquiposUf = o.EquiposUf,
                TotalUf = o.TotalUf
            });

        ResumenFooterText = $"Costo directo {cost.CostoDirectoUf:N2} UF · Total venta {cost.TotalVentaUf:N2} UF · Margen {cost.MargenRealPct:N1}%";
    }

    private void RefreshMoSection(ProjectFileData data, decimal valorUf)
    {
        MoDirectaRows.Clear();
        MoIndirectaRows.Clear();

        if (data.MoDirecta != null && data.MoDirecta.Count > 0)
        {
            var clp = 0m;
            foreach (var r in data.MoDirecta)
            {
                var itemTotal = r.Dotacion * r.SueldoMensualClp;
                clp += itemTotal;
            }
            foreach (var r in data.MoDirecta)
            {
                var itemTotal = r.Dotacion * r.SueldoMensualClp;
                MoDirectaRows.Add(new MoDirectaRowVm
                {
                    Cargo = r.Cargo,
                    Dotacion = r.Dotacion,
                    SueldoMensualClp = r.SueldoMensualClp,
                    Pct = clp > 0 ? itemTotal / clp * 100m : 0
                });
            }
        }
        else
        {
            MoDirectaRows.Add(new MoDirectaRowVm { Cargo = "Maestro eléctrico (M1/M2)", Dotacion = 77, SueldoMensualClp = 1012500m, Pct = 53.6m });
            MoDirectaRows.Add(new MoDirectaRowVm { Cargo = "Ayudante eléctrico (AA/AB)", Dotacion = 77, SueldoMensualClp = 877500m, Pct = 46.4m });
        }

        if (data.MoIndirecta != null && data.MoIndirecta.Count > 0)
        {
            var clpInd = 0m;
            foreach (var r in data.MoIndirecta)
            {
                var itemTotal = r.Dotacion * r.SueldoMensualClp;
                clpInd += itemTotal;
            }
            foreach (var r in data.MoIndirecta)
            {
                var itemTotal = r.Dotacion * r.SueldoMensualClp;
                MoIndirectaRows.Add(new MoIndirectaRowVm
                {
                    Cargo = r.Cargo,
                    Dotacion = r.Dotacion,
                    SueldoMensualClp = r.SueldoMensualClp,
                    Pct = clpInd > 0 ? itemTotal / clpInd * 100m : 0
                });
            }
        }
        else
        {
            MoIndirectaRows.Add(new MoIndirectaRowVm { Cargo = "Administrador de obra", Dotacion = 1, SueldoMensualClp = 1670625m, Pct = 21.9m });
            MoIndirectaRows.Add(new MoIndirectaRowVm { Cargo = "Supervisor de obra", Dotacion = 1, SueldoMensualClp = 1980000m, Pct = 26.0m });
            MoIndirectaRows.Add(new MoIndirectaRowVm { Cargo = "Capataz de obra", Dotacion = 1, SueldoMensualClp = 1237500m, Pct = 16.3m });
            MoIndirectaRows.Add(new MoIndirectaRowVm { Cargo = "Oficina técnica", Dotacion = 1, SueldoMensualClp = 1051875m, Pct = 13.8m });
            MoIndirectaRows.Add(new MoIndirectaRowVm { Cargo = "Encargado de bodega", Dotacion = 1, SueldoMensualClp = 804375m, Pct = 10.6m });
            MoIndirectaRows.Add(new MoIndirectaRowVm { Cargo = "Prevencionista de riesgos", Dotacion = 1, SueldoMensualClp = 866250m, Pct = 11.4m });
        }

        var totalDir = MoDirectaRows.Sum(r => r.TotalAnualClp);
        var totalInd = MoIndirectaRows.Sum(r => r.TotalAnualClp);
        var totalMo = totalDir + totalInd;

        TotalMoDirectaLabel = $"$ {totalDir:N0}";
        TotalMoIndirectaLabel = $"$ {totalInd:N0}";
        TotalMoLabel = $"$ {totalMo:N0}";
        TotalMoSubLabel = valorUf > 0 ? $"{totalMo / valorUf:N2} UF" : "";
        MoDirectaPct = totalMo > 0 ? totalDir / totalMo * 100m : 0;
        MoIndirectaPct = totalMo > 0 ? totalInd / totalMo * 100m : 0;
        TotalMoDotacion = MoDirectaRows.Sum(r => r.Dotacion) + MoIndirectaRows.Sum(r => r.Dotacion);

        ShowMoSection = totalMo > 0;
    }

    private void AddGoItem(GastoOpCategoriaVm cat, string concepto, string unidad, decimal cantidad, decimal precio)
    {
        cat.Items.Add(new GastoOpItemVm
        {
            Concepto = concepto,
            Unidad = unidad,
            Cantidad = cantidad,
            PrecioUnitarioClp = precio
        });
    }

    private void RefreshGoSection(ProjectFileData data)
    {
        GastosOperacionales.Clear();

        if (data.GastosOperacionales != null && data.GastosOperacionales.Count > 0)
        {
            foreach (var r in data.GastosOperacionales)
            {
                var cat = new GastoOpCategoriaVm
                {
                    Codigo = r.Codigo,
                    Concepto = r.Concepto,
                    MontoClp = r.MontoClp,
                    Uf = r.Uf,
                    Pct = 0
                };
                if (r.Items != null)
                {
                    foreach (var item in r.Items)
                        cat.Items.Add(new GastoOpItemVm
                        {
                            Concepto = item.Concepto,
                            Unidad = item.Unidad,
                            Cantidad = item.Cantidad,
                            PrecioUnitarioClp = item.PrecioUnitarioClp
                        });
                }
                GastosOperacionales.Add(cat);
            }
        }
        else
        {
            var c1 = new GastoOpCategoriaVm { Codigo = "3.1", Concepto = "Gastos de oficina", MontoClp = 1320000m, Uf = 32.55m };
            AddGoItem(c1, "Instalación de faena (oficina, bodega, container)", "GL", 1, 320000);
            AddGoItem(c1, "Teléfono e internet", "mes", 12, 35000);
            AddGoItem(c1, "Radios de comunicación (arriendo)", "mes", 12, 25000);
            AddGoItem(c1, "Implementos de oficina", "mes", 12, 15000);
            AddGoItem(c1, "Gastos bancarios y notariales", "mes", 12, 8333);
            GastosOperacionales.Add(c1);

            var c2 = new GastoOpCategoriaVm { Codigo = "3.2", Concepto = "Arriendos y mant. herramientas", MontoClp = 1250000m, Uf = 30.82m };
            AddGoItem(c2, "Arriendo de grúas", "día", 5, 60000);
            AddGoItem(c2, "Arriendo plataformas elevadoras", "día", 8, 45000);
            AddGoItem(c2, "Arriendo de andamios", "mes", 3, 80000);
            AddGoItem(c2, "Mantención herramientas menores", "mes", 10, 25000);
            AddGoItem(c2, "Fletes internos en obra", "GL", 1, 100000);
            GastosOperacionales.Add(c2);

            var c3 = new GastoOpCategoriaVm { Codigo = "3.3", Concepto = "Movilización y viáticos", MontoClp = 41100000m, Uf = 1013.27m };
            AddGoItem(c3, "Pasajes MO directa (154 contratos × $ 20.000/día)", "día", 2032, 20000);
            AddGoItem(c3, "Viáticos MO indirecta (6 roles × $ 6.166/mes)", "mes", 72, 6166);
            GastosOperacionales.Add(c3);

            var c4 = new GastoOpCategoriaVm { Codigo = "3.4", Concepto = "Transporte de materiales / fletes", MontoClp = 1500000m, Uf = 36.98m };
            AddGoItem(c4, "Vehículo de terreno (arriendo + combustible)", "mes", 10, 100000);
            AddGoItem(c4, "Fletes especiales (conductores, tableros)", "GL", 2, 250000);
            GastosOperacionales.Add(c4);

            var c5 = new GastoOpCategoriaVm { Codigo = "3.5", Concepto = "Costos por EPP", MontoClp = 2392181m, Uf = 58.97m };
            AddGoItem(c5, "Casco de seguridad", "un", 160, 3500);
            AddGoItem(c5, "Chaleco reflectante", "un", 160, 2500);
            AddGoItem(c5, "Guantes de seguridad (juego)", "par", 320, 1500);
            AddGoItem(c5, "Botas de seguridad", "par", 160, 4500);
            AddGoItem(c5, "Arnés de seguridad", "un", 20, 8000);
            AddGoItem(c5, "Implementos menores", "GL", 1, 72181);
            GastosOperacionales.Add(c5);

            var c6 = new GastoOpCategoriaVm { Codigo = "3.6", Concepto = "Trámites y documentación", MontoClp = 500000m, Uf = 12.33m };
            AddGoItem(c6, "Ensayos eléctricos y protocolos", "GL", 1, 150000);
            AddGoItem(c6, "Boletas de garantía", "un", 3, 40000);
            AddGoItem(c6, "Certificaciones SEC", "GL", 1, 120000);
            AddGoItem(c6, "Trámites municipales y permisos", "GL", 1, 110000);
            GastosOperacionales.Add(c6);
        }

        var totalGoClp = GastosOperacionales.Sum(r => r.MontoClp);
        var totalGoUf = GastosOperacionales.Sum(r => r.Uf);

        TotalGoLabel = $"$ {totalGoClp:N0}";
        TotalGoUfLabel = $"{totalGoUf:N2} UF";
        ShowGoSection = totalGoClp > 0;
    }

    private void AddRow(ObservableCollection<CostoRowVm> rows, string label, decimal uf, string explanation,
        string moneda, decimal valorUf, decimal tipoCambio, string kind = "regular")
    {
        var svc = host.Services.CurrencyConversion;
        rows.Add(new CostoRowVm
        {
            Concepto = label,
            ValorUf = uf,
            ValorMoneda = uf,
            Explicacion = explanation,
            Kind = kind,
            ValorMonedaLabel = uf > 0
                ? svc.FormatMoneyFromUf(uf, moneda, valorUf, tipoCambio)
                : "$ 0"
        });
    }
}

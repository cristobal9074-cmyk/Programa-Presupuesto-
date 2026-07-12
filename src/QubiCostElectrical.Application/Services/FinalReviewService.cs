using System;
using System.Collections.Generic;
using System.Linq;

namespace QubiCostElectrical;

public enum FinalReviewSeverity
{
    Blocker,
    Critical,
    Warning,
    Info
}

public enum FinalReviewCategory
{
    EmptyPartida,
    MaterialWithoutPrice,
    AreaNotAssigned,
    MissingApu,
    ZeroQuantity,
    MissingCurrencyUf,
    NegativeMargin,
    ZeroTotalSale,
    IvaInconsistent,
    ApuIncomplete,
    PriceTraceability,
    MarkupInvalid,
    AntecedentePendienteMandante,
    MedicionSinRegistroPlano,
    FechaCorteAntecedentesNoDefinida
}

public sealed record FinalReviewIssue(
    string Id,
    FinalReviewSeverity Severity,
    FinalReviewCategory Category,
    string ItemId,
    string Item,
    string Partida,
    string Codigo,
    string Descripcion,
    int Count,
    string Problem,
    string Recommendation)
{
    public string SeverityText => Severity switch
    {
        FinalReviewSeverity.Blocker => "Bloqueante",
        FinalReviewSeverity.Critical => "Crítico",
        FinalReviewSeverity.Warning => "Advertencia",
        _ => "Info"
    };

    public string CategoryText => Category switch
    {
        FinalReviewCategory.EmptyPartida => "Partida vacía",
        FinalReviewCategory.MaterialWithoutPrice => "Material sin precio",
        FinalReviewCategory.AreaNotAssigned => "Área no asignada",
        FinalReviewCategory.MissingApu => "Partida sin APU",
        FinalReviewCategory.ZeroQuantity => "Cantidad cero",
        FinalReviewCategory.MissingCurrencyUf => "UF / moneda no configurada",
        FinalReviewCategory.NegativeMargin => "Margen negativo",
        FinalReviewCategory.ZeroTotalSale => "Total venta cero",
        FinalReviewCategory.IvaInconsistent => "IVA inconsistente",
        FinalReviewCategory.ApuIncomplete => "APU incompleto",
        FinalReviewCategory.PriceTraceability => "Trazabilidad de precio",
        FinalReviewCategory.MarkupInvalid => "Markup inválido",
        FinalReviewCategory.AntecedentePendienteMandante => "Pendiente del mandante",
        FinalReviewCategory.MedicionSinRegistroPlano => "Medición sin registro de plano",
        FinalReviewCategory.FechaCorteAntecedentesNoDefinida => "Fecha de corte no definida",
        _ => "Revisión"
    };
}

public sealed class FinalReviewSummary
{
    public IReadOnlyList<FinalReviewIssue> Issues { get; init; } = Array.Empty<FinalReviewIssue>();
    public int TotalIssues => Issues.Count;
    public int BlockingCount => Issues.Count(x => x.Severity == FinalReviewSeverity.Blocker);
    public int CriticalCount => Issues.Count(x => x.Severity == FinalReviewSeverity.Critical);
    public int WarningCount => Issues.Count(x => x.Severity == FinalReviewSeverity.Warning);
    public int InfoCount => Issues.Count(x => x.Severity == FinalReviewSeverity.Info);
    public int EmptyPartidas => Issues.Count(x => x.Category == FinalReviewCategory.EmptyPartida);
    public int MaterialsWithoutPrice => Issues.Count(x => x.Category == FinalReviewCategory.MaterialWithoutPrice);
    public int AreasNotAssigned => Issues.Count(x => x.Category == FinalReviewCategory.AreaNotAssigned);
    public int MissingApus => Issues.Count(x => x.Category == FinalReviewCategory.MissingApu || x.Category == FinalReviewCategory.ApuIncomplete);
    public bool ReadyToExport => BlockingCount == 0;

    public decimal ConfidencePct
    {
        get
        {
            decimal score = 100m - BlockingCount * 20m - CriticalCount * 10m - WarningCount * 4m - InfoCount * 1m;
            return Math.Max(0m, Math.Min(100m, score));
        }
    }
}

public interface IFinalReviewService
{
    FinalReviewSummary Build(
        IEnumerable<ItemizadoRow> itemizado,
        IEnumerable<MaterialRow> materiales,
        IEnumerable<CubicacionRow> cubicacion,
        IEnumerable<ApuRow> apus,
        ProjectInfoRow? proyecto = null,
        BudgetSettings? settings = null,
        IEnumerable<ChangeOrderRow>? changeOrders = null,
        IEnumerable<AntecedenteTecnicoRow>? antecedentes = null,
        IEnumerable<MeasurementLineRow>? mediciones = null);

    bool IsAreaNotAssigned(string? area);
}

public sealed class FinalReviewService : IFinalReviewService
{
    private static string S(string? value) => value ?? string.Empty;
    private readonly AntecedentesTecnicosService _antecedentes = new();

    public FinalReviewSummary Build(
        IEnumerable<ItemizadoRow>? itemizado,
        IEnumerable<MaterialRow>? materiales,
        IEnumerable<CubicacionRow>? cubicacion,
        IEnumerable<ApuRow>? apus,
        ProjectInfoRow? proyecto = null,
        BudgetSettings? settings = null,
        IEnumerable<ChangeOrderRow>? changeOrders = null,
        IEnumerable<AntecedenteTecnicoRow>? antecedentes = null,
        IEnumerable<MeasurementLineRow>? mediciones = null)
    {
        var itemList = (itemizado ?? Enumerable.Empty<ItemizadoRow>()).ToList();
        var materialList = (materiales ?? Enumerable.Empty<MaterialRow>()).ToList();
        var cubList = (cubicacion ?? Enumerable.Empty<CubicacionRow>()).ToList();
        var apuList = (apus ?? Enumerable.Empty<ApuRow>()).ToList();
        var issues = new List<FinalReviewIssue>();

        var itemById = itemList
            .Where(x => !string.IsNullOrWhiteSpace(x.Id))
            .GroupBy(x => S(x.Id), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        AddEmptyOrIncompletePartidas(issues, itemList, cubList);
        AddZeroQuantities(issues, cubList, itemById);
        AddMaterialsWithoutPrice(issues, cubList, materialList, itemById);
        AddAreasNotAssigned(issues, cubList, itemById);
        AddMissingOrIncompleteApus(issues, itemList, cubList, apuList, settings);
        AddFinancialGuards(issues, proyecto, settings, cubList, apuList, itemList, changeOrders);
        AddPriceTraceabilityWarnings(issues, apuList);
        AddAntecedentesTecnicosWarnings(issues, proyecto, antecedentes ?? proyecto?.AntecedentesTecnicos, mediciones);

        return new FinalReviewSummary
        {
            Issues = issues
                .OrderBy(x => SeveritySort(x.Severity))
                .ThenBy(x => CategorySort(x.Category))
                .ThenBy(x => NaturalKey(x.Item))
                .ThenBy(x => x.Codigo)
                .ToList()
        };
    }

    public bool IsAreaNotAssigned(string? area)
    {
        if (string.IsNullOrWhiteSpace(area)) return true;
        string clean = Normalize(area);
        return clean == "GENERAL" || clean == "SIN AREA" || clean == "NO ASIGNADA" || clean == "NO ASIGNADO" || clean == "N/A" || clean == "NA";
    }

    private static void AddEmptyOrIncompletePartidas(List<FinalReviewIssue> issues, IReadOnlyList<ItemizadoRow> itemList, IReadOnlyList<CubicacionRow> cubList)
    {
        // Agrupar por ItemId UNA vez: antes se filtraba cubList completo por CADA partida
        // (O(N*M) — con miles de recursos y cientos de partidas eso es costoso en cada
        // export/revisión final).
        var rowsByItem = cubList
            .GroupBy(x => S(x.ItemId), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<CubicacionRow>)g.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var item in itemList.Where(x => !x.EsTitulo))
        {
            var rows = rowsByItem.TryGetValue(S(item.Id), out var found) ? found : Array.Empty<CubicacionRow>();
            bool hasAnyInput = rows.Any(HasAnyInput);
            bool hasCompletedLine = rows.Any(IsCompletedCubicacionLine);
            bool hasIncompleteLine = rows.Any(IsIncompleteCubicacionLine);

            if (!hasAnyInput)
            {
                issues.Add(new FinalReviewIssue($"EMPTY|{S(item.Id)}", FinalReviewSeverity.Blocker, FinalReviewCategory.EmptyPartida, S(item.Id), S(item.Item), S(item.Descripcion), "", S(item.Descripcion), 1, "La partida no tiene cubicación.", "Abrir la partida y agregar materiales/cantidades antes de exportar."));
            }
            else if (!hasCompletedLine || hasIncompleteLine)
            {
                issues.Add(new FinalReviewIssue($"INCOMPLETE|{S(item.Id)}", FinalReviewSeverity.Blocker, FinalReviewCategory.EmptyPartida, S(item.Id), S(item.Item), S(item.Descripcion), "", S(item.Descripcion), Math.Max(1, rows.Count(IsIncompleteCubicacionLine)), "La partida tiene cubicación incompleta.", "Revisar código, descripción y cantidades; al menos una línea debe tener código y cantidad mayor que cero."));
            }
        }
    }

    private static void AddZeroQuantities(List<FinalReviewIssue> issues, IReadOnlyList<CubicacionRow> cubList, IReadOnlyDictionary<string, ItemizadoRow> itemById)
    {
        var groups = cubList
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad == 0m)
            .GroupBy(x => S(x.ItemId) + "|" + S(x.Codigo), StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            var first = group.First();
            itemById.TryGetValue(S(first.ItemId), out var item);
            issues.Add(new FinalReviewIssue($"ZEROQTY|{S(first.ItemId)}|{S(first.Codigo)}", FinalReviewSeverity.Blocker, FinalReviewCategory.ZeroQuantity, S(first.ItemId), item?.Item ?? "", item?.Descripcion ?? "Partida no encontrada", S(first.Codigo), S(first.Descripcion), group.Count(), "Existe una línea con código pero cantidad cero.", "Corregir cantidad, eliminar línea o justificarla fuera de la oferta final."));
        }
    }

    private static void AddMaterialsWithoutPrice(List<FinalReviewIssue> issues, IReadOnlyList<CubicacionRow> cubList, IReadOnlyList<MaterialRow> materialList, IReadOnlyDictionary<string, ItemizadoRow> itemById)
    {
        var materialByCode = materialList
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.Codigo.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var groups = cubList
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad > 0m)
            .Where(x => IsRowWithoutPrice(x, materialByCode))
            .GroupBy(x => S(x.ItemId) + "|" + S(x.Codigo).Trim(), StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            var first = group.First();
            itemById.TryGetValue(S(first.ItemId), out var item);
            string source = materialByCode.ContainsKey(S(first.Codigo).Trim()) ? "lista de precios" : "cubicación sin precio en lista";
            issues.Add(new FinalReviewIssue($"PRICE|{S(first.ItemId)}|{S(first.Codigo)}", FinalReviewSeverity.Blocker, FinalReviewCategory.MaterialWithoutPrice, S(first.ItemId), item?.Item ?? "", item?.Descripcion ?? "Partida no encontrada", S(first.Codigo), S(first.Descripcion), group.Count(), $"Material usado con precio unitario cero o no encontrado en {source}.", "Abrir la lista de precios y completar MAT/M.O. en UF o en la moneda del proyecto."));
        }
    }

    private void AddAreasNotAssigned(List<FinalReviewIssue> issues, IReadOnlyList<CubicacionRow> cubList, IReadOnlyDictionary<string, ItemizadoRow> itemById)
    {
        var groups = cubList
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad > 0m)
            .Where(x => IsAreaNotAssigned(x.Area))
            .GroupBy(x => S(x.ItemId), StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            var first = group.First();
            itemById.TryGetValue(S(first.ItemId), out var item);
            issues.Add(new FinalReviewIssue($"AREA|{S(first.ItemId)}", FinalReviewSeverity.Warning, FinalReviewCategory.AreaNotAssigned, S(first.ItemId), item?.Item ?? "", item?.Descripcion ?? "Partida no encontrada", "", item?.Descripcion ?? "", group.Count(), $"{group.Count():N0} línea(s) cubicadas siguen en área 'General' o sin área.", "Asignar un área real: Servicios Comunes, Departamentos, Subterráneo, Corrientes Débiles, etc."));
        }
    }

    private static void AddMissingOrIncompleteApus(List<FinalReviewIssue> issues, IReadOnlyList<ItemizadoRow> itemList, IReadOnlyList<CubicacionRow> cubList, IReadOnlyList<ApuRow> apuList, BudgetSettings? settings)
    {
        var apuByItem = apuList
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // Igual que en AddEmptyOrIncompletePartidas: índice por ItemId en vez de escanear
        // cubList completo por cada partida dentro del loop.
        var hasValuedCubicacionByItem = new HashSet<string>(
            cubList.Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad > 0m).Select(x => S(x.ItemId)),
            StringComparer.OrdinalIgnoreCase);

        bool apuPolicyRequiresApu = settings == null || settings.ApuMode != BudgetApuMode.CubicacionManda;
        foreach (var item in itemList.Where(x => !x.EsTitulo))
        {
            apuByItem.TryGetValue(S(item.Id), out var apu);
            if (apu == null || apu.Recursos == null || apu.Recursos.Count == 0)
            {
                var severity = apuPolicyRequiresApu && hasValuedCubicacionByItem.Contains(S(item.Id))
                    ? FinalReviewSeverity.Blocker
                    : FinalReviewSeverity.Critical;
                issues.Add(new FinalReviewIssue($"APU|{S(item.Id)}", severity, FinalReviewCategory.MissingApu, S(item.Id), S(item.Item), S(item.Descripcion), "", S(item.Descripcion), 1, "La partida no tiene APU profesional con recursos asociados.", "Crear APU desde cubicación o completar recursos, rendimientos, cuadrilla, HH y precios."));
                continue;
            }

            int missingPrice = apu.Recursos.Count(r => r.PrecioBaseUf <= 0m);
            int badRend = apu.Recursos.Count(r => r.Rendimiento <= 0m || ((r.Tipo == ApuTipoRecurso.MO || r.Tipo == ApuTipoRecurso.HH) && r.HHUnitarias <= 0m));
            if (missingPrice > 0 || badRend > 0)
            {
                issues.Add(new FinalReviewIssue($"APU_INCOMPLETE|{S(item.Id)}", FinalReviewSeverity.Blocker, FinalReviewCategory.ApuIncomplete, S(item.Id), S(item.Item), S(item.Descripcion), "", S(item.Descripcion), missingPrice + badRend, "El APU tiene recursos sin precio o rendimiento/HH inválido.", "Abrir APU profesional y corregir precio, cuadrilla, rendimiento y HH unitarias."));
            }
        }
    }

    private static void AddFinancialGuards(List<FinalReviewIssue> issues, ProjectInfoRow? proyecto, BudgetSettings? settings, IReadOnlyList<CubicacionRow> cubList, IReadOnlyList<ApuRow> apuList, IReadOnlyList<ItemizadoRow> itemList, IEnumerable<ChangeOrderRow>? changeOrders)
    {
        proyecto ??= new ProjectInfoRow();
        settings ??= BudgetSettings.FromProject(proyecto);
        var currency = (settings.Currency?.MonedaPresupuesto ?? proyecto.MonedaPresupuesto ?? "CLP").Trim().ToUpperInvariant();

        // CLP no requiere UF — solo USD necesita ambas tasas para la conversión de moneda
        if (currency == "USD" && (settings.Currency?.ValorUfClp ?? proyecto.ValorUfClp) <= 0m)
            issues.Add(new FinalReviewIssue("CURRENCY|UF", FinalReviewSeverity.Blocker, FinalReviewCategory.MissingCurrencyUf, "", "", "Datos del proyecto", "UF", "Valor UF", 1, "La exportación en USD requiere valor UF, pero no está configurado.", "Configurar valor UF vigente antes de exportar en USD."));

        if (currency == "USD" && (settings.Currency?.TipoCambioUsdClp ?? proyecto.TipoCambioUsdClp) <= 0m)
            issues.Add(new FinalReviewIssue("CURRENCY|USD", FinalReviewSeverity.Blocker, FinalReviewCategory.MissingCurrencyUf, "", "", "Datos del proyecto", "USD", "Tipo de cambio USD", 1, "La exportación USD requiere tipo de cambio USD/CLP.", "Configurar tipo de cambio USD/CLP en Monedas."));

        if (settings.Markup == null || settings.Markup.IvaPct < 0m || settings.Markup.IvaPct > 30m)
            issues.Add(new FinalReviewIssue("IVA|PCT", FinalReviewSeverity.Blocker, FinalReviewCategory.IvaInconsistent, "", "", "Datos del proyecto", "IVA", "IVA", 1, "El IVA configurado está fuera de rango razonable.", "Configurar IVA entre 0% y 30%. Para Chile, usar 19%."));

        foreach (var markupError in (settings.Markup?.Validate() ?? Array.Empty<string>()))
            issues.Add(new FinalReviewIssue("MARKUP|INVALID", FinalReviewSeverity.Blocker, FinalReviewCategory.MarkupInvalid, "", "", "Política de recargo", "", "Markup", 1, markupError, "Corregir el porcentaje a un valor entre 0% y 100%."));

        var cost = new BudgetEngine().Calculate(cubList, settings, apuList, itemList, changeOrders);
        if (cost.TotalVentaUf <= 0m)
            issues.Add(new FinalReviewIssue("TOTAL|ZERO", FinalReviewSeverity.Blocker, FinalReviewCategory.ZeroTotalSale, "", "", "Presupuesto", "", "Total venta", 1, "El total de venta es cero.", "Revisar cubicación, APU, precios y políticas de recargo antes de exportar."));
        if (cost.TotalVentaUf > 0m && cost.MargenRealPct < 0m)
            issues.Add(new FinalReviewIssue("MARGIN|NEGATIVE", FinalReviewSeverity.Blocker, FinalReviewCategory.NegativeMargin, "", "", "Presupuesto", "", "Margen real", 1, "El margen real es negativo.", "Revisar descuento, utilidad, GG, riesgo y costos directos."));
    }

    private static void AddPriceTraceabilityWarnings(List<FinalReviewIssue> issues, IReadOnlyList<ApuRow> apuList)
    {
        foreach (var apu in apuList)
        {
            var stale = (apu.Recursos ?? new List<ApuRecursoRow>())
                .Where(x => x.FechaPrecio != default && x.FechaPrecio < DateTime.Today.AddMonths(-6))
                .Take(5)
                .ToList();
            if (stale.Count > 0)
            {
                issues.Add(new FinalReviewIssue($"PRICE_STALE|{S(apu.ItemId)}", FinalReviewSeverity.Warning, FinalReviewCategory.PriceTraceability, S(apu.ItemId), "", S(apu.Descripcion), "", "Precio vencido", stale.Count, "El APU tiene precios con más de 6 meses de antigüedad.", "Actualizar fuente, fecha de precio y proveedor antes de ofertar."));
            }
        }
    }

    private void AddAntecedentesTecnicosWarnings(
        List<FinalReviewIssue> issues,
        ProjectInfoRow? proyecto,
        IEnumerable<AntecedenteTecnicoRow>? antecedentes,
        IEnumerable<MeasurementLineRow>? mediciones)
    {
        var antList = (antecedentes ?? Enumerable.Empty<AntecedenteTecnicoRow>()).ToList();
        if (proyecto != null
            && (proyecto.FechaCorteAntecedentes == null || proyecto.FechaCorteAntecedentes == DateTime.MinValue)
            && antList.Count > 0)
        {
            issues.Add(new FinalReviewIssue(
                "ANTECEDENTES|FECHA_CORTE",
                FinalReviewSeverity.Warning,
                FinalReviewCategory.FechaCorteAntecedentesNoDefinida,
                "", "", "", "", "",
                1,
                "Hay antecedentes técnicos registrados pero no se definió fecha de corte.",
                "Abrir Proyecto → Antecedentes técnicos y registrar la fecha de corte del mandante."));
        }

        foreach (var row in antList.Where(x => x.EsPendienteMandante))
        {
            string label = string.IsNullOrWhiteSpace(row.Codigo) ? row.Tipo : $"{row.Tipo} {row.Codigo}";
            issues.Add(new FinalReviewIssue(
                $"ANTECEDENTES|PEND|{S(row.Id)}",
                FinalReviewSeverity.Warning,
                FinalReviewCategory.AntecedentePendienteMandante,
                "", "", label, S(row.Revision), S(row.Descripcion),
                1,
                "Antecedente marcado como pendiente del mandante.",
                "Resolver consulta, addenda o aclaración antes de cerrar la oferta."));
        }

        foreach (var (line, problema) in _antecedentes.FindMedicionesSinRegistro(mediciones, antList))
        {
            issues.Add(new FinalReviewIssue(
                $"ANTECEDENTES|MED|{S(line.Id)}",
                FinalReviewSeverity.Warning,
                FinalReviewCategory.MedicionSinRegistroPlano,
                S(line.ItemId), "", S(line.Plano), S(line.RevisionPlano), S(line.Nota),
                1,
                problema,
                "Registrar el plano en Antecedentes técnicos o corregir la revisión en mediciones."));
        }
    }

    private static bool IsRowWithoutPrice(CubicacionRow row, IReadOnlyDictionary<string, MaterialRow> materialByCode)
    {
        bool rowHasPrice = row.MatUf > 0m || row.MoUf > 0m;
        if (rowHasPrice) return false;
        if (!materialByCode.TryGetValue(S(row.Codigo).Trim(), out var material)) return true;
        return material.MatUf <= 0m && material.MoUf <= 0m;
    }

    private static bool HasAnyInput(CubicacionRow row)
    {
        return !string.IsNullOrWhiteSpace(row.Codigo) || !string.IsNullOrWhiteSpace(row.Descripcion) || row.Cantidad != 0m || row.MatUf != 0m || row.MoUf != 0m;
    }

    private static bool IsCompletedCubicacionLine(CubicacionRow row) => !string.IsNullOrWhiteSpace(row.Codigo) && row.Cantidad > 0m;

    private static bool IsIncompleteCubicacionLine(CubicacionRow row)
    {
        if (!HasAnyInput(row)) return false;
        return string.IsNullOrWhiteSpace(row.Codigo) || row.Cantidad < 0m;
    }

    private static int SeveritySort(FinalReviewSeverity severity) => severity switch
    {
        FinalReviewSeverity.Blocker => 0,
        FinalReviewSeverity.Critical => 1,
        FinalReviewSeverity.Warning => 2,
        _ => 3
    };

    private static int CategorySort(FinalReviewCategory category) => category switch
    {
        FinalReviewCategory.EmptyPartida => 0,
        FinalReviewCategory.ZeroQuantity => 1,
        FinalReviewCategory.MaterialWithoutPrice => 2,
        FinalReviewCategory.MissingCurrencyUf => 3,
        FinalReviewCategory.ZeroTotalSale => 4,
        FinalReviewCategory.NegativeMargin => 5,
        FinalReviewCategory.IvaInconsistent => 6,
        FinalReviewCategory.ApuIncomplete => 7,
        FinalReviewCategory.MissingApu => 8,
        FinalReviewCategory.AreaNotAssigned => 9,
        FinalReviewCategory.MarkupInvalid => 10,
        _ => 20
    };

    private static string NaturalKey(string value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim().PadLeft(20, '0');
    private static bool Same(string? left, string? right) => string.Equals(left ?? "", right ?? "", StringComparison.OrdinalIgnoreCase);
    private static string Normalize(string value)
    {
        return (value ?? "").Trim()
            .Replace("á", "a", StringComparison.OrdinalIgnoreCase)
            .Replace("é", "e", StringComparison.OrdinalIgnoreCase)
            .Replace("í", "i", StringComparison.OrdinalIgnoreCase)
            .Replace("ó", "o", StringComparison.OrdinalIgnoreCase)
            .Replace("ú", "u", StringComparison.OrdinalIgnoreCase)
            .ToUpperInvariant();
    }
}

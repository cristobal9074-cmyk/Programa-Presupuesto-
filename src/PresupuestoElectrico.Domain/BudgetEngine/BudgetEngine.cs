using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

public enum BudgetApuMode
{
    CubicacionManda = 1,
    ApuManda = 2,
    CubicacionMasApuComplementarios = 3,
    Manual = 4
}

public static class BudgetCostOrigin
{
    public const string Cubicacion = "Cubicación";
    public const string Apu = "APU";
    public const string Plantilla = "Plantilla";
    public const string Manual = "Manual";
    public const string OrdenCambio = "Orden de cambio";
}

/// <summary>
/// Política de recargos centralizada. Todas las pantallas deben calcular GG, utilidad,
/// riesgo, descuento e IVA desde esta misma política para evitar diferencias de totales.
/// </summary>
public sealed class MarkupPolicy
{
    public decimal GastosGeneralesPct { get; set; } = 14m;
    public decimal UtilidadPct { get; set; } = 18m;
    public decimal RiesgoPct { get; set; } = 0m;
    public decimal DescuentoPct { get; set; } = 0m;
    public decimal IvaPct { get; set; } = 19m;
    public bool IncluirIvaEnTotal { get; set; } = false;

    public decimal SafeGastosGeneralesPct => ClampPct(GastosGeneralesPct);
    public decimal SafeUtilidadPct => ClampPct(UtilidadPct);
    public decimal SafeRiesgoPct => ClampPct(RiesgoPct);
    public decimal SafeDescuentoPct => ClampPct(DescuentoPct);
    public decimal SafeIvaPct => ClampPct(IvaPct);

    /// <summary>
    /// Clampea entre 0 y 100 exclusivamente para porcentajes aditivos internos
    /// (herramientas, mermas). No usar para markup de venta: ahí se valida con Validate().
    /// </summary>
    public static decimal ClampPct(decimal value)
    {
        if (value < 0m) return 0m;
        if (value > 100m) return 100m;
        return value;
    }

    /// <summary>
    /// Devuelve los errores de configuración sin modificar los valores ni interrumpir el cálculo.
    /// La UI usa esta lista para advertir o bloquear antes de exportar.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (GastosGeneralesPct < 0m || GastosGeneralesPct > 100m)
            errors.Add($"Gastos generales {GastosGeneralesPct:0.##}% fuera de rango [0-100].");
        if (UtilidadPct < 0m || UtilidadPct > 100m)
            errors.Add($"Utilidad {UtilidadPct:0.##}% fuera de rango [0-100].");
        if (RiesgoPct < 0m || RiesgoPct > 100m)
            errors.Add($"Riesgo {RiesgoPct:0.##}% fuera de rango [0-100].");
        if (DescuentoPct < 0m || DescuentoPct > 100m)
            errors.Add($"Descuento {DescuentoPct:0.##}% fuera de rango [0-100].");
        if (IvaPct < 0m || IvaPct > 100m)
            errors.Add($"IVA {IvaPct:0.##}% fuera de rango [0-100].");
        return errors;
    }
}

/// <summary>
/// Política de moneda. El motor calcula siempre en UF; la conversión visual se mantiene
/// en CurrencyConversionService para no mezclar presentación con cálculo base.
/// </summary>
public sealed class CurrencyPolicy
{
    public string MonedaPresupuesto { get; set; } = "UF";
    public decimal ValorUfClp { get; set; }
    public decimal TipoCambioUsdClp { get; set; }
}

/// <summary>
/// Configuración completa del presupuesto para BudgetEngine.
/// </summary>
public sealed class BudgetSettings
{
    public MarkupPolicy Markup { get; set; } = new();
    public CurrencyPolicy Currency { get; set; } = new();
    public decimal MetrosCuadrados { get; set; }
    public decimal HerramientasPct { get; set; } = 0m;
    public decimal MermasPct { get; set; } = 0m;

    /// <summary>
    /// Define cómo se integran Cubicación y APU cuando ambos existen para una misma partida.
    /// - CubicacionManda: mantiene compatibilidad histórica; el APU solo entra cuando no hay cubicación valorizada.
    /// - ApuManda: el APU es la fuente técnica del precio unitario; la cubicación solo entra en partidas sin APU.
    /// - CubicacionMasApuComplementarios: la cubicación aporta materiales/MO y el APU suma equipos, subcontratos, HH, herramientas e imprevistos.
    /// - Manual: usa los valores manuales de esta configuración.
    /// </summary>
    public BudgetApuMode ApuMode { get; set; } = BudgetApuMode.CubicacionMasApuComplementarios;

    // Modo Manual: útil para ofertas cerradas o presupuestos importados desde otro sistema.
    public decimal ManualMaterialesUf { get; set; }
    public decimal ManualManoObraUf { get; set; }
    public decimal ManualEquiposUf { get; set; }
    public decimal ManualSubcontratosUf { get; set; }
    public decimal ManualHerramientasUf { get; set; }
    public decimal ManualMermasUf { get; set; }

    public static BudgetSettings FromProject(ProjectInfoRow? project)
    {
        project ??= new ProjectInfoRow();
        return new BudgetSettings
        {
            MetrosCuadrados = project.MetrosCuadrados,
            HerramientasPct = MarkupPolicy.ClampPct(project.HerramientasPct),
            MermasPct = MarkupPolicy.ClampPct(project.MermasPct),
            ApuMode = ParseApuMode(project.ApuCostingMode),
            Markup = new MarkupPolicy
            {
                GastosGeneralesPct = project.GastosGeneralesPct,
                UtilidadPct = project.UtilidadPct,
                RiesgoPct = project.RiesgoPct,
                DescuentoPct = project.DescuentoPct,
                IvaPct = project.IvaPct,
                IncluirIvaEnTotal = project.IncluirIvaEnTotal
            },
            Currency = new CurrencyPolicy
            {
                MonedaPresupuesto = string.IsNullOrWhiteSpace(project.MonedaPresupuesto) ? "UF" : project.MonedaPresupuesto.Trim().ToUpperInvariant(),
                ValorUfClp = project.ValorUfClp,
                TipoCambioUsdClp = project.TipoCambioUsdClp
            }
        };
    }

    public static BudgetSettings FromValues(decimal gastosGeneralesPct, decimal utilidadPct, decimal metrosCuadrados)
    {
        return new BudgetSettings
        {
            MetrosCuadrados = metrosCuadrados,
            Markup = new MarkupPolicy
            {
                GastosGeneralesPct = gastosGeneralesPct,
                UtilidadPct = utilidadPct
            }
        };
    }

    public static BudgetApuMode ParseApuMode(string? value)
    {
        if (Enum.TryParse<BudgetApuMode>(value, true, out var mode)) return mode;
        var normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        return normalized switch
        {
            "CUBICACION" or "CUBICACIÓN" or "CUBICACION MANDA" or "CUBICACIÓN MANDA" => BudgetApuMode.CubicacionManda,
            "APU" or "APU MANDA" => BudgetApuMode.ApuManda,
            "COMPLEMENTARIO" or "CUBICACION+APU" or "CUBICACIÓN+APU" or "CUBICACION MAS APU" => BudgetApuMode.CubicacionMasApuComplementarios,
            "MANUAL" => BudgetApuMode.Manual,
            _ => BudgetApuMode.CubicacionMasApuComplementarios
        };
    }
}

/// <summary>
/// Error o anomalía detectada durante el cálculo. No interrumpe el cálculo;
/// se acumula en CostBreakdown.Inconsistencias para que la UI decida si bloquear o advertir.
/// </summary>
public sealed class BudgetInconsistencia
{
    public string? ItemId { get; set; }
    public string? Descripcion { get; set; }
    /// <summary>CantidadCero | PorcentajeInvalido | ValorNegativo</summary>
    public string Tipo { get; set; } = "";
    public string Detalle { get; set; } = "";
}

/// <summary>
/// Desglose auditable por origen. Permite responder de dónde salió cada número.
/// </summary>
public sealed class CostOriginBreakdown
{
    public string Origen { get; set; } = BudgetCostOrigin.Cubicacion;
    public string ItemId { get; set; } = "";
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Area { get; set; } = "General";
    public decimal MaterialesUf { get; set; }
    public decimal ManoObraUf { get; set; }
    public decimal EquiposUf { get; set; }
    public decimal SubcontratosUf { get; set; }
    public decimal HerramientasUf { get; set; }
    public decimal TransporteUf { get; set; }
    public decimal MermasUf { get; set; }
    public decimal OrdenesCambioUf { get; set; }
    // Hist.: permite auditar si esta línea usa un recargo por partida
    // y no la regla global del proyecto. -1 = usar global.
    public decimal MermaPctOverride { get; set; } = -1m;
    public decimal HerramientasPctOverride { get; set; } = -1m;
    public decimal TotalUf => MaterialesUf + ManoObraUf + EquiposUf + SubcontratosUf + HerramientasUf + TransporteUf + MermasUf + OrdenesCambioUf;
}

public sealed class CostOriginSummary
{
    public string Origen { get; set; } = "";
    public decimal MaterialesUf { get; set; }
    public decimal ManoObraUf { get; set; }
    public decimal EquiposUf { get; set; }
    public decimal SubcontratosUf { get; set; }
    public decimal HerramientasUf { get; set; }
    public decimal TransporteUf { get; set; }
    public decimal MermasUf { get; set; }
    public decimal OrdenesCambioUf { get; set; }
    public decimal TotalUf { get; set; }
}

/// <summary>
/// Resultado único de costos. Este objeto es la fuente oficial para Dashboard, Cubicación,
/// APU, Sensibilidad, PDF y Excel.
/// </summary>
public sealed class CostBreakdown
{
    public decimal MaterialesUf { get; set; }
    public decimal ManoObraUf { get; set; }
    public decimal EquiposUf { get; set; }
    public decimal SubcontratosUf { get; set; }
    public decimal HerramientasUf { get; set; }
    public decimal TransporteUf { get; set; }
    public decimal MermasUf { get; set; }
    public decimal OrdenesCambioUf { get; set; }
    public decimal CostoDirectoUf { get; set; }
    public decimal RiesgoUf { get; set; }
    public decimal BaseCostoUf { get; set; }
    public decimal GastosGeneralesUf { get; set; }
    public decimal SubtotalUf { get; set; }
    public decimal UtilidadUf { get; set; }
    public decimal DescuentoUf { get; set; }
    public decimal TotalVentaNetoUf { get; set; }
    public decimal IvaUf { get; set; }
    public decimal TotalVentaConIvaUf { get; set; }
    public decimal TotalVentaUf { get; set; }
    public decimal UfM2 { get; set; }
    public decimal MargenRealPct { get; set; }
    public BudgetApuMode ApuMode { get; set; } = BudgetApuMode.CubicacionMasApuComplementarios;
    public List<CostOriginBreakdown> Origenes { get; set; } = new();
    public List<CostOriginSummary> OrigenesResumen { get; set; } = new();

    /// <summary>
    /// Totales de materiales calculados durante la misma pasada del BudgetEngine.
    /// Permite que el Dashboard muestre materiales críticos sin volver a recorrer
    /// Cubicación ni APUs en el hilo UI.
    /// </summary>
    public List<MaterialCostTotal> MaterialesCriticos { get; set; } = new();

    /// <summary>
    /// Anomalías detectadas durante el cálculo. Si hay entradas aquí, la oferta debería
    /// pedir confirmación antes de exportar o emitir.
    /// </summary>
    public List<BudgetInconsistencia> Inconsistencias { get; set; } = new();

    // Alias para mantener legibilidad en las pantallas antiguas.
    public decimal Directo => CostoDirectoUf;
    public decimal GastosGenerales => GastosGeneralesUf;
    public decimal Subtotal => SubtotalUf;
    public decimal Utilidad => UtilidadUf;
    public decimal Venta => TotalVentaUf;
}

public sealed class AreaCostBreakdown
{
    public string Area { get; set; } = "General";
    public decimal MaterialesUf { get; set; }
    public decimal ManoObraUf { get; set; }
    public decimal EquiposUf { get; set; }
    public decimal SubcontratosUf { get; set; }
    public decimal HerramientasUf { get; set; }
    public decimal TransporteUf { get; set; }
    public decimal MermasUf { get; set; }
    public decimal OrdenesCambioUf { get; set; }
    public decimal TotalUf { get; set; }
}

public sealed class MaterialCostTotal
{
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal TotalUf { get; set; }
}

internal sealed class DirectCostResult
{
    public decimal MaterialesUf { get; set; }
    public decimal ManoObraUf { get; set; }
    public decimal EquiposUf { get; set; }
    public decimal SubcontratosUf { get; set; }
    public decimal HerramientasUf { get; set; }
    public decimal TransporteUf { get; set; }
    public decimal MermasUf { get; set; }
    public decimal OrdenesCambioUf { get; set; }
    public List<CostOriginBreakdown> Origenes { get; } = new();
    public List<MaterialCostTotal> Materiales { get; } = new();
    public List<BudgetInconsistencia> Inconsistencias { get; } = new();
    public decimal TotalUf => MaterialesUf + ManoObraUf + EquiposUf + SubcontratosUf + HerramientasUf + TransporteUf + MermasUf + OrdenesCambioUf;

    public AreaCostBreakdown ToArea(string area = "General") => new()
    {
        Area = area,
        MaterialesUf = MaterialesUf,
        ManoObraUf = ManoObraUf,
        EquiposUf = EquiposUf,
        SubcontratosUf = SubcontratosUf,
        HerramientasUf = HerramientasUf,
        TransporteUf = TransporteUf,
        MermasUf = MermasUf,
        OrdenesCambioUf = OrdenesCambioUf,
        TotalUf = TotalUf
    };
}

public sealed class BudgetEngine
{
    private readonly HashSet<string> dirtyItems = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Hist.: lista granular de partidas modificadas. La UI marca aquí el ItemId editado
    /// y el cálculo incremental intenta recomponer el presupuesto sin recorrer todo cuando es seguro.
    /// </summary>
    public IReadOnlyCollection<string> DirtyItems => dirtyItems.ToArray();

    public void MarkDirtyItem(string? itemId)
    {
        if (!string.IsNullOrWhiteSpace(itemId))
            dirtyItems.Add(itemId.Trim());
    }

    public void MarkDirtyItems(IEnumerable<string>? itemIds)
    {
        foreach (string itemId in itemIds ?? Enumerable.Empty<string>())
            MarkDirtyItem(itemId);
    }

    public void ClearDirtyItems() => dirtyItems.Clear();

    public CostBreakdown Calculate(
        IEnumerable<CubicacionRow>? cubicacion,
        BudgetSettings? settings = null,
        IEnumerable<ApuRow>? apus = null,
        IEnumerable<ItemizadoRow>? itemizado = null,
        IEnumerable<ChangeOrderRow>? changeOrders = null)
    {
        settings ??= new BudgetSettings();
        var direct = CalculateDirectCostsDetailed(
            cubicacion ?? Enumerable.Empty<CubicacionRow>(),
            settings,
            apus,
            itemizado,
            changeOrders);

        return BuildCostBreakdown(direct, settings);
    }

    public CostBreakdown CalculateIncremental(
        IEnumerable<CubicacionRow>? cubicacion,
        BudgetSettings? settings,
        IEnumerable<ApuRow>? apus,
        IEnumerable<ItemizadoRow>? itemizado,
        IEnumerable<ChangeOrderRow>? changeOrders,
        CostBreakdown? previous,
        IEnumerable<string>? dirtyItemIds = null)
    {
        settings ??= new BudgetSettings();
        var dirty = (dirtyItemIds ?? dirtyItems)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // El modo manual, APUs y órdenes de cambio tienen dependencias cruzadas; en esos casos
        // la ruta segura es el cálculo completo. La ruta incremental se usa para edición pura
        // de cubicación, que es el caso de mayor frecuencia en proyectos grandes.
        bool hasApu = (apus ?? Enumerable.Empty<ApuRow>()).Any();
        bool hasChangeOrders = (changeOrders ?? Enumerable.Empty<ChangeOrderRow>()).Any();
        if (previous == null || dirty.Count == 0 || settings.ApuMode == BudgetApuMode.Manual || hasApu || hasChangeOrders)
        {
            var full = Calculate(cubicacion, settings, apus, itemizado, changeOrders);
            ClearDirtyItems();
            return full;
        }

        var rows = (cubicacion ?? Enumerable.Empty<CubicacionRow>()).ToList();
        var result = new DirectCostResult();

        foreach (var origin in previous.Origenes ?? new List<CostOriginBreakdown>())
        {
            bool isGlobalAuto = string.IsNullOrWhiteSpace(origin.ItemId) &&
                (origin.Descripcion.StartsWith("Herramientas globales", StringComparison.OrdinalIgnoreCase) ||
                 origin.Descripcion.StartsWith("Mermas globales", StringComparison.OrdinalIgnoreCase));
            if (isGlobalAuto) continue;
            if (!string.IsNullOrWhiteSpace(origin.ItemId) && dirty.Contains(origin.ItemId)) continue;
            var clone = CloneOrigin(origin);
            AddOrigin(result, clone);
        }

        foreach (var row in rows.Where(x => string.IsNullOrWhiteSpace(x.ItemId) || !dirty.Contains(x.ItemId)))
        {
            AddMaterialTotalFromCubicacionRow(result, row);
        }

        foreach (var row in rows.Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && dirty.Contains(x.ItemId)))
        {
            if (string.IsNullOrWhiteSpace(row.Codigo)) continue;
            AddCubicacionRow(result, row);
        }

        AddGlobalPercentages(result, settings);
        ClearDirtyItems();
        return BuildCostBreakdown(result, settings);
    }

    private static CostBreakdown BuildCostBreakdown(DirectCostResult direct, BudgetSettings settings)
        => BudgetTotalsCalculator.Build(direct, settings);

    private static CostOriginBreakdown CloneOrigin(CostOriginBreakdown source) => new()
    {
        Origen = source.Origen,
        ItemId = source.ItemId,
        Codigo = source.Codigo,
        Descripcion = source.Descripcion,
        Area = source.Area,
        MaterialesUf = source.MaterialesUf,
        ManoObraUf = source.ManoObraUf,
        EquiposUf = source.EquiposUf,
        SubcontratosUf = source.SubcontratosUf,
        HerramientasUf = source.HerramientasUf,
        TransporteUf = source.TransporteUf,
        MermasUf = source.MermasUf,
        OrdenesCambioUf = source.OrdenesCambioUf,
        MermaPctOverride = source.MermaPctOverride,
        HerramientasPctOverride = source.HerramientasPctOverride
    };

    public AreaCostBreakdown CalculateDirectCosts(IEnumerable<CubicacionRow> rows, BudgetSettings? settings = null)
    {
        settings ??= new BudgetSettings { ApuMode = BudgetApuMode.CubicacionManda };
        var result = CalculateDirectCostsDetailed(rows ?? Enumerable.Empty<CubicacionRow>(), settings, null, null, null);
        return result.ToArea();
    }

    public List<AreaCostBreakdown> CalculateByArea(
        IEnumerable<CubicacionRow>? cubicacion,
        BudgetSettings? settings = null,
        IEnumerable<ApuRow>? apus = null,
        IEnumerable<ItemizadoRow>? itemizado = null)
    {
        settings ??= new BudgetSettings();
        var cost = Calculate(cubicacion, settings, apus, itemizado);
        return cost.Origenes
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Area) ? "General" : x.Area.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new AreaCostBreakdown
            {
                Area = g.Key,
                MaterialesUf = g.Sum(x => x.MaterialesUf),
                ManoObraUf = g.Sum(x => x.ManoObraUf),
                EquiposUf = g.Sum(x => x.EquiposUf),
                SubcontratosUf = g.Sum(x => x.SubcontratosUf),
                HerramientasUf = g.Sum(x => x.HerramientasUf),
                TransporteUf = g.Sum(x => x.TransporteUf),
                MermasUf = g.Sum(x => x.MermasUf),
                OrdenesCambioUf = g.Sum(x => x.OrdenesCambioUf),
                TotalUf = g.Sum(x => x.TotalUf)
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    public List<MaterialCostTotal> CalculateMaterialTotals(IEnumerable<CubicacionRow>? cubicacion)
    {
        return (cubicacion ?? Enumerable.Empty<CubicacionRow>())
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => new { Codigo = (x.Codigo ?? "").Trim(), Descripcion = x.Descripcion ?? "", Unidad = x.Unidad ?? "" })
            .Select(g => new MaterialCostTotal
            {
                Codigo = g.Key.Codigo,
                Descripcion = g.Key.Descripcion,
                Unidad = g.Key.Unidad,
                Cantidad = g.Sum(x => x.Cantidad),
                TotalUf = g.Sum(x => RowTotalUf(x))
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    private static DirectCostResult CalculateDirectCostsDetailed(
        IEnumerable<CubicacionRow> cubicacion,
        BudgetSettings settings,
        IEnumerable<ApuRow>? apus,
        IEnumerable<ItemizadoRow>? itemizado,
        IEnumerable<ChangeOrderRow>? changeOrders)
    {
        var result = new DirectCostResult();
        var rows = (cubicacion ?? Enumerable.Empty<CubicacionRow>()).ToList();
        var apuList = (apus ?? Enumerable.Empty<ApuRow>()).Where(x => x != null).ToList();
        var itemList = (itemizado ?? Enumerable.Empty<ItemizadoRow>()).ToList();

        if (settings.ApuMode == BudgetApuMode.Manual)
        {
            AddOrigin(result, new CostOriginBreakdown
            {
                Origen = BudgetCostOrigin.Manual,
                Descripcion = "Costo directo manual",
                MaterialesUf = settings.ManualMaterialesUf,
                ManoObraUf = settings.ManualManoObraUf,
                EquiposUf = settings.ManualEquiposUf,
                SubcontratosUf = settings.ManualSubcontratosUf,
                HerramientasUf = settings.ManualHerramientasUf,
                MermasUf = settings.ManualMermasUf
            });
            AddApprovedChangeOrders(result, changeOrders);
            return result;
        }

        var itemsWithApu = apuList
            .Where(a => !string.IsNullOrWhiteSpace(a.ItemId))
            .Select(a => a.ItemId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var itemsWithValuedCubicacion = rows
            .Where(HasValuedCubicacionRow)
            .Select(x => x.ItemId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool includeCubicacion = settings.ApuMode != BudgetApuMode.ApuManda;
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Codigo)) continue;
            if (settings.ApuMode == BudgetApuMode.ApuManda && !string.IsNullOrWhiteSpace(row.ItemId) && itemsWithApu.Contains(row.ItemId))
                continue;

            if (includeCubicacion)
                AddCubicacionRow(result, row);
        }

        switch (settings.ApuMode)
        {
            case BudgetApuMode.CubicacionManda:
                foreach (var apu in apuList.Where(a => !itemsWithValuedCubicacion.Contains(a.ItemId)))
                    AddApuRow(result, apu, GetItemQuantity(itemList, apu.ItemId, result), fullApu: true, area: InferArea(rows, apu.ItemId));
                break;

            case BudgetApuMode.ApuManda:
                foreach (var apu in apuList)
                    AddApuRow(result, apu, GetItemQuantity(itemList, apu.ItemId, result), fullApu: true, area: InferArea(rows, apu.ItemId));
                foreach (var row in rows.Where(x => string.IsNullOrWhiteSpace(x.ItemId) || !itemsWithApu.Contains(x.ItemId)))
                    AddCubicacionRow(result, row);
                break;

            case BudgetApuMode.CubicacionMasApuComplementarios:
                foreach (var apu in apuList)
                {
                    bool hasCubicacion = !string.IsNullOrWhiteSpace(apu.ItemId) && itemsWithValuedCubicacion.Contains(apu.ItemId);
                    AddApuRow(result, apu, GetItemQuantity(itemList, apu.ItemId, result), fullApu: !hasCubicacion, area: InferArea(rows, apu.ItemId));
                }
                break;
        }

        AddGlobalPercentages(result, settings);
        AddApprovedChangeOrders(result, changeOrders);
        return result;
    }

    private static void AddCubicacionRow(DirectCostResult result, CubicacionRow row)
    {
        decimal material = row.Cantidad * row.MatUf;
        decimal manoObra = row.Cantidad * row.MoUf;
        decimal total = material + manoObra;
        string tipo = (row.Tipo ?? "MAT").Trim().ToUpperInvariant();

        var origin = new CostOriginBreakdown
        {
            Origen = IsLikelyTemplate(row) ? BudgetCostOrigin.Plantilla : BudgetCostOrigin.Cubicacion,
            ItemId = row.ItemId,
            Codigo = row.Codigo,
            Descripcion = row.Descripcion,
            Area = string.IsNullOrWhiteSpace(row.Area) ? "General" : row.Area.Trim(),
            MermaPctOverride = row.MermaPctOverride,
            HerramientasPctOverride = row.HerramientasPctOverride
        };

        switch (tipo)
        {
            case "EQ":
            case "EQUIPO":
            case "EQUIPOS":
                origin.EquiposUf = total;
                break;
            case "SC":
            case "SUBCONTRATO":
            case "SUBCONTRATOS":
                origin.SubcontratosUf = total;
                break;
            case "HERR":
            case "HERRAMIENTA":
            case "HERRAMIENTAS":
                origin.HerramientasUf = total;
                break;
            case "TR":
            case "TRANSPORTE":
            case "TRANSPORTES":
                origin.TransporteUf = total;
                break;
            case "MERMA":
            case "MERMAS":
                origin.MermasUf = total;
                break;
            case "MO":
            case "HH":
                origin.ManoObraUf = total;
                break;
            default:
                origin.MaterialesUf = material;
                origin.ManoObraUf = manoObra;
                break;
        }

        if (row.HerramientasPctOverride >= 0m && origin.ManoObraUf != 0m)
            origin.HerramientasUf += origin.ManoObraUf * MarkupPolicy.ClampPct(row.HerramientasPctOverride) / 100m;

        if (row.MermaPctOverride >= 0m && origin.MaterialesUf != 0m)
            origin.MermasUf += origin.MaterialesUf * MarkupPolicy.ClampPct(row.MermaPctOverride) / 100m;

        AddMaterialTotalFromCubicacionRow(result, row);

        AddOrigin(result, origin);
    }

    private static bool HasValuedCubicacionRow(CubicacionRow row)
    {
        if (row == null) return false;
        if (string.IsNullOrWhiteSpace(row.ItemId)) return false;
        if (string.IsNullOrWhiteSpace(row.Codigo)) return false;
        if (row.Cantidad == 0m) return false;
        return row.MatUf != 0m || row.MoUf != 0m;
    }

    private static void AddMaterialTotalFromCubicacionRow(DirectCostResult result, CubicacionRow row)
    {
        if (row == null || string.IsNullOrWhiteSpace(row.Codigo)) return;
        decimal material = MaterialTotalForMaterialSummary(row);
        if (material != 0m)
            AddMaterialTotal(result, row.Codigo, row.Descripcion, row.Unidad, row.Cantidad, material);
    }

    private static decimal MaterialTotalForMaterialSummary(CubicacionRow row)
    {
        string tipo = (row.Tipo ?? "MAT").Trim().ToUpperInvariant();
        return tipo switch
        {
            "EQ" or "EQUIPO" or "EQUIPOS" => 0m,
            "SC" or "SUBCONTRATO" or "SUBCONTRATOS" => 0m,
            "HERR" or "HERRAMIENTA" or "HERRAMIENTAS" => 0m,
            "TR" or "TRANSPORTE" or "TRANSPORTES" => 0m,
            "MERMA" or "MERMAS" => 0m,
            "MO" or "HH" => 0m,
            _ => row.Cantidad * row.MatUf
        };
    }

    private static bool IsLikelyTemplate(CubicacionRow row)
    {
        var code = (row.Codigo ?? string.Empty).Trim().ToUpperInvariant();
        return code.StartsWith("TPL-", StringComparison.OrdinalIgnoreCase)
            || code.StartsWith("PLANTILLA", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddApuRow(DirectCostResult result, ApuRow apu, decimal cantidadPartida, bool fullApu, string area)
    {
        if (apu == null) return;
        if (cantidadPartida == 0m)
        {
            result.Inconsistencias.Add(new BudgetInconsistencia
            {
                ItemId = apu.ItemId,
                Descripcion = apu.Descripcion,
                Tipo = "CantidadCero",
                Detalle = $"APU '{apu.Descripcion}' tiene cantidad 0; el costo de esta partida es 0."
            });
            return;
        }

        decimal materiales = fullApu ? apu.CostoMaterialUf * cantidadPartida : 0m;
        decimal manoObra = fullApu ? (apu.CostoMoUf + apu.CostoHhUf) * cantidadPartida : 0m;
        decimal equipos = apu.CostoEquipoUf * cantidadPartida;
        decimal subcontratos = apu.CostoScUf * cantidadPartida;
        decimal herramientas = apu.HerramientasCalculadoUf * cantidadPartida;
        decimal transporte = apu.TransporteUf * cantidadPartida;
        decimal mermas = (apu.MermaUf + apu.ImprevistosUf) * cantidadPartida;

        if (!fullApu && equipos == 0m && subcontratos == 0m && herramientas == 0m && transporte == 0m && mermas == 0m) return;

        if (fullApu && materiales > 0m)
        {
            foreach (var r in apu.Recursos.Where(x => x.Tipo == ApuTipoRecurso.MAT))
            {
                var cantidad = r.Rendimiento * cantidadPartida;
                var totalUf = r.CostoUnitUf * cantidadPartida;
                if (totalUf > 0m)
                    AddMaterialTotal(result, r.CodigoMaterial, r.Descripcion, r.Unidad, cantidad, totalUf);
            }
        }

        AddOrigin(result, new CostOriginBreakdown
        {
            Origen = BudgetCostOrigin.Apu,
            ItemId = apu.ItemId,
            Descripcion = fullApu ? apu.Descripcion : $"Recursos complementarios APU: {apu.Descripcion}",
            Area = area,
            MaterialesUf = materiales,
            ManoObraUf = manoObra,
            EquiposUf = equipos,
            SubcontratosUf = subcontratos,
            HerramientasUf = herramientas,
            TransporteUf = transporte,
            MermasUf = mermas
        });
    }

    private static void AddGlobalPercentages(DirectCostResult result, BudgetSettings settings)
    {
        decimal herramientasGlobalBase = result.Origenes
            .Where(x => x.HerramientasPctOverride < 0m)
            .Sum(x => x.ManoObraUf);
        decimal herramientasAuto = herramientasGlobalBase * MarkupPolicy.ClampPct(settings.HerramientasPct) / 100m;
        if (herramientasAuto != 0m)
        {
            AddOrigin(result, new CostOriginBreakdown
            {
                Origen = BudgetCostOrigin.Manual,
                Descripcion = $"Herramientas globales {settings.HerramientasPct:0.##}% sobre mano de obra",
                HerramientasUf = herramientasAuto
            });
        }

        decimal mermasGlobalBase = result.Origenes
            .Where(x => x.MermaPctOverride < 0m)
            .Sum(x => x.MaterialesUf);
        decimal mermasAuto = mermasGlobalBase * MarkupPolicy.ClampPct(settings.MermasPct) / 100m;
        if (mermasAuto != 0m)
        {
            AddOrigin(result, new CostOriginBreakdown
            {
                Origen = BudgetCostOrigin.Manual,
                Descripcion = $"Mermas globales {settings.MermasPct:0.##}% sobre materiales",
                MermasUf = mermasAuto
            });
        }
    }

    private static void AddApprovedChangeOrders(DirectCostResult result, IEnumerable<ChangeOrderRow>? changeOrders)
    {
        foreach (var oc in changeOrders ?? Enumerable.Empty<ChangeOrderRow>())
        {
            if (!string.Equals(NormalizeStatus(oc.Estado), "APROBADA", StringComparison.OrdinalIgnoreCase)) continue;
            if (oc.DeltaCostoUf == 0m) continue;
            AddOrigin(result, new CostOriginBreakdown
            {
                Origen = BudgetCostOrigin.OrdenCambio,
                Codigo = oc.Numero,
                Descripcion = oc.Titulo,
                Area = "OC aprobadas",
                OrdenesCambioUf = oc.DeltaCostoUf
            });
        }
    }

    private static string NormalizeStatus(string? status)
    {
        return (status ?? string.Empty).Trim().ToUpperInvariant()
            .Replace("Á", "A")
            .Replace("É", "E")
            .Replace("Í", "I")
            .Replace("Ó", "O")
            .Replace("Ú", "U");
    }

    private static void AddMaterialTotal(DirectCostResult result, string? codigo, string? descripcion, string? unidad, decimal cantidad, decimal totalUf)
    {
        if (totalUf == 0m) return;
        result.Materiales.Add(new MaterialCostTotal
        {
            Codigo = (codigo ?? string.Empty).Trim(),
            Descripcion = (descripcion ?? string.Empty).Trim(),
            Unidad = (unidad ?? string.Empty).Trim(),
            Cantidad = cantidad,
            TotalUf = totalUf
        });
    }

    private static List<MaterialCostTotal> SummarizeMaterialTotals(IEnumerable<MaterialCostTotal>? rows)
    {
        static string Clean(string? value) => (value ?? string.Empty).Trim();

        return (rows ?? Enumerable.Empty<MaterialCostTotal>())
            .Where(x => x.TotalUf != 0m)
            .Select(x => new MaterialCostTotal
            {
                Codigo = Clean(x.Codigo),
                Descripcion = Clean(x.Descripcion),
                Unidad = Clean(x.Unidad),
                Cantidad = x.Cantidad,
                TotalUf = x.TotalUf
            })
            .GroupBy(x => string.Join("\u001F", x.Codigo, x.Descripcion, x.Unidad), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                return new MaterialCostTotal
                {
                    Codigo = string.IsNullOrWhiteSpace(first.Codigo) ? "APU" : first.Codigo,
                    Descripcion = string.IsNullOrWhiteSpace(first.Descripcion) ? "Material sin descripción" : first.Descripcion,
                    Unidad = first.Unidad,
                    Cantidad = g.Sum(x => x.Cantidad),
                    TotalUf = g.Sum(x => x.TotalUf)
                };
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    private static void AddOrigin(DirectCostResult result, CostOriginBreakdown origin)
    {
        result.MaterialesUf += origin.MaterialesUf;
        result.ManoObraUf += origin.ManoObraUf;
        result.EquiposUf += origin.EquiposUf;
        result.SubcontratosUf += origin.SubcontratosUf;
        result.HerramientasUf += origin.HerramientasUf;
        result.TransporteUf += origin.TransporteUf;
        result.MermasUf += origin.MermasUf;
        result.OrdenesCambioUf += origin.OrdenesCambioUf;
        result.Origenes.Add(origin);
    }

    private static decimal RowTotalUf(CubicacionRow row) => row.Cantidad * (row.MatUf + row.MoUf);

    private static decimal GetItemQuantity(IEnumerable<ItemizadoRow> itemizado, string? itemId, DirectCostResult result)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return 1m;
        var item = itemizado.FirstOrDefault(x => string.Equals(x.Id, itemId, StringComparison.OrdinalIgnoreCase));
        if (item == null) return 1m;
        if (item.Cantidad == 0m)
        {
            result.Inconsistencias.Add(new BudgetInconsistencia
            {
                ItemId = itemId,
                Descripcion = item.Descripcion,
                Tipo = "CantidadCero",
                Detalle = $"Partida '{item.Item}' tiene cantidad 0; se retorna 0."
            });
            return 0m;
        }
        return item.Cantidad;
    }

    private static string InferArea(IEnumerable<CubicacionRow> rows, string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return "General";
        return rows.FirstOrDefault(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(x.Area))?.Area ?? "General";
    }

    private static List<CostOriginSummary> SummarizeOrigins(IEnumerable<CostOriginBreakdown> origins)
    {
        return (origins ?? Enumerable.Empty<CostOriginBreakdown>())
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Origen) ? "Sin origen" : x.Origen.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new CostOriginSummary
            {
                Origen = g.Key,
                MaterialesUf = g.Sum(x => x.MaterialesUf),
                ManoObraUf = g.Sum(x => x.ManoObraUf),
                EquiposUf = g.Sum(x => x.EquiposUf),
                SubcontratosUf = g.Sum(x => x.SubcontratosUf),
                HerramientasUf = g.Sum(x => x.HerramientasUf),
                TransporteUf = g.Sum(x => x.TransporteUf),
                MermasUf = g.Sum(x => x.MermasUf),
                OrdenesCambioUf = g.Sum(x => x.OrdenesCambioUf),
                TotalUf = g.Sum(x => x.TotalUf)
            })
            .OrderByDescending(x => x.TotalUf)
            .ToList();
    }

    /// <summary>
    /// Devuelve los ItemId que tienen TANTO cubicación valorizada COMO APU con materiales o MO,
    /// en el modo CubicacionMasApuComplementarios. En ese modo, el APU silenciosamente ignora
    /// sus materiales/MO para esas partidas — lo cual puede ser correcto o un error involuntario.
    /// </summary>
    public static IReadOnlyList<string> DetectDoubleCountingRisk(
        IEnumerable<CubicacionRow>? cubicacion,
        IEnumerable<ApuRow>? apus,
        BudgetApuMode mode)
    {
        if (mode != BudgetApuMode.CubicacionMasApuComplementarios)
            return Array.Empty<string>();

        var itemsWithValuedCubicacion = (cubicacion ?? Enumerable.Empty<CubicacionRow>())
            .Where(HasValuedCubicacionRow)
            .Select(x => x.ItemId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return (apus ?? Enumerable.Empty<ApuRow>())
            .Where(a => !string.IsNullOrWhiteSpace(a.ItemId)
                     && itemsWithValuedCubicacion.Contains(a.ItemId)
                     && (a.CostoMaterialUf > 0m || a.CostoMoUf > 0m || a.CostoHhUf > 0m))
            .Select(a => a.ItemId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

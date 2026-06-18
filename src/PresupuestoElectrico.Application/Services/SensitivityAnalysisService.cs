using System;
using System.Collections.Generic;
using System.Linq;

namespace PresupuestoElectrico;

public sealed class SensitivityPolicy
{
    public decimal MaterialesPct { get; set; }
    public decimal ManoObraPct { get; set; }
    public decimal EquiposPct { get; set; }
    public decimal SubcontratosPct { get; set; }
    public decimal HerramientasPct { get; set; }
    public decimal MermasPct { get; set; }
    public decimal DolarPct { get; set; }
    public decimal UfPct { get; set; }
    public decimal GastosGeneralesPct { get; set; }
    public decimal UtilidadPct { get; set; }
    public decimal RiesgoPct { get; set; }

    public static SensitivityPolicy Materials(decimal pct) => new() { MaterialesPct = pct };
}

[System.Obsolete("Legacy. Sensibilidad fue retirada del producto estable.")]
public sealed class SensitivityAnalysisService : ISensitivityAnalysisService
{
    private readonly IBudgetCalculationService budgetCalculationService;

    public SensitivityAnalysisService(IBudgetCalculationService budgetCalculationService)
    {
        this.budgetCalculationService = budgetCalculationService;
    }

    public SensitivityScenarioRow Calculate(
        IEnumerable<CubicacionRow> cubicacion,
        decimal materialVariationPct,
        decimal gastosGeneralesPct,
        decimal utilidadPct,
        decimal metrosCuadrados)
    {
        var settings = BudgetSettings.FromValues(gastosGeneralesPct, utilidadPct, metrosCuadrados);
        return CalculateWithPolicy(cubicacion, null, null, SensitivityPolicy.Materials(materialVariationPct), settings);
    }

    public SensitivityScenarioRow Calculate(
        IEnumerable<CubicacionRow> cubicacion,
        decimal materialVariationPct,
        BudgetSettings settings)
    {
        return CalculateWithPolicy(cubicacion, null, null, SensitivityPolicy.Materials(materialVariationPct), settings ?? new BudgetSettings());
    }

    public SensitivityScenarioRow Calculate(
        IEnumerable<CubicacionRow> cubicacion,
        IEnumerable<ApuRow>? apus,
        IEnumerable<ItemizadoRow>? itemizado,
        decimal materialVariationPct,
        BudgetSettings settings)
    {
        return CalculateWithPolicy(cubicacion, apus, itemizado, SensitivityPolicy.Materials(materialVariationPct), settings ?? new BudgetSettings());
    }

    public SensitivityScenarioRow Calculate(
        IEnumerable<CubicacionRow> cubicacion,
        IEnumerable<ApuRow>? apus,
        IEnumerable<ItemizadoRow>? itemizado,
        SensitivityPolicy policy,
        BudgetSettings settings)
    {
        return CalculateWithPolicy(cubicacion, apus, itemizado, policy ?? new SensitivityPolicy(), settings ?? new BudgetSettings());
    }

    public List<SensitivityScenarioRow> BuildScenarios(
        IEnumerable<CubicacionRow> cubicacion,
        IEnumerable<decimal> scenarioPcts,
        decimal gastosGeneralesPct,
        decimal utilidadPct,
        decimal metrosCuadrados)
    {
        return BuildScenarios(cubicacion, null, null, scenarioPcts, BudgetSettings.FromValues(gastosGeneralesPct, utilidadPct, metrosCuadrados));
    }

    public List<SensitivityScenarioRow> BuildScenarios(
        IEnumerable<CubicacionRow> cubicacion,
        IEnumerable<decimal> scenarioPcts,
        BudgetSettings settings)
    {
        return BuildScenarios(cubicacion, null, null, scenarioPcts, settings);
    }

    public List<SensitivityScenarioRow> BuildScenarios(
        IEnumerable<CubicacionRow> cubicacion,
        IEnumerable<ApuRow>? apus,
        IEnumerable<ItemizadoRow>? itemizado,
        IEnumerable<decimal> scenarioPcts,
        BudgetSettings settings)
    {
        settings ??= new BudgetSettings();
        decimal baseVenta = budgetCalculationService.CalculateBudget(
            cubicacion ?? Enumerable.Empty<CubicacionRow>(),
            settings,
            apus,
            itemizado).TotalVentaUf;

        return (scenarioPcts ?? Enumerable.Empty<decimal>())
            .Distinct()
            .OrderBy(x => x)
            .Select(pct =>
            {
                var row = CalculateWithPolicy(cubicacion, apus, itemizado, SensitivityPolicy.Materials(pct), settings);
                row.DeltaVentaUf = row.TotalVentaUf - baseVenta;
                row.DeltaVentaPct = baseVenta != 0m ? row.DeltaVentaUf / baseVenta * 100m : 0m;
                row.Estado = BuildScenarioStatus(row.DeltaVentaPct);
                return row;
            })
            .ToList();
    }

    public List<SensitivityAreaScenarioRow> BuildAreaImpact(
        IEnumerable<CubicacionRow> cubicacion,
        decimal materialVariationPct,
        decimal gastosGeneralesPct,
        decimal utilidadPct)
    {
        return BuildAreaImpact(cubicacion, null, null, materialVariationPct, BudgetSettings.FromValues(gastosGeneralesPct, utilidadPct, 0m));
    }

    public List<SensitivityAreaScenarioRow> BuildAreaImpact(
        IEnumerable<CubicacionRow> cubicacion,
        decimal materialVariationPct,
        BudgetSettings settings)
    {
        return BuildAreaImpact(cubicacion, null, null, materialVariationPct, settings);
    }

    public List<SensitivityAreaScenarioRow> BuildAreaImpact(
        IEnumerable<CubicacionRow> cubicacion,
        IEnumerable<ApuRow>? apus,
        IEnumerable<ItemizadoRow>? itemizado,
        decimal materialVariationPct,
        BudgetSettings settings)
    {
        settings ??= new BudgetSettings();
        var baseCost = budgetCalculationService.CalculateBudget(cubicacion ?? Enumerable.Empty<CubicacionRow>(), settings, apus, itemizado);
        var adjusted = ApplyPolicy(cubicacion, apus, SensitivityPolicy.Materials(materialVariationPct), settings);
        var newCost = budgetCalculationService.CalculateBudget(adjusted.Cubicacion, adjusted.Settings, adjusted.Apus, itemizado);

        var areas = baseCost.Origenes.Select(x => string.IsNullOrWhiteSpace(x.Area) ? "General" : x.Area.Trim())
            .Concat(newCost.Origenes.Select(x => string.IsNullOrWhiteSpace(x.Area) ? "General" : x.Area.Trim()))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return areas.Select(area =>
            {
                var baseArea = baseCost.Origenes.Where(x => string.Equals(NormalizeArea(x.Area), NormalizeArea(area), StringComparison.OrdinalIgnoreCase)).ToList();
                var newArea = newCost.Origenes.Where(x => string.Equals(NormalizeArea(x.Area), NormalizeArea(area), StringComparison.OrdinalIgnoreCase)).ToList();
                decimal baseDirect = baseArea.Sum(x => x.TotalUf);
                decimal newDirect = newArea.Sum(x => x.TotalUf);
                decimal baseRatio = baseCost.CostoDirectoUf != 0m ? baseDirect / baseCost.CostoDirectoUf : 0m;
                decimal newRatio = newCost.CostoDirectoUf != 0m ? newDirect / newCost.CostoDirectoUf : 0m;
                decimal baseVenta = baseCost.TotalVentaUf * baseRatio;
                decimal newVenta = newCost.TotalVentaUf * newRatio;
                return new SensitivityAreaScenarioRow
                {
                    Area = area,
                    MaterialBaseUf = baseArea.Sum(x => x.MaterialesUf),
                    ManoObraUf = newArea.Sum(x => x.ManoObraUf),
                    TotalVentaBaseUf = baseVenta,
                    TotalVentaNuevoUf = newVenta,
                    DeltaVentaUf = newVenta - baseVenta,
                    DeltaVentaPct = baseVenta != 0m ? (newVenta - baseVenta) / baseVenta * 100m : 0m
                };
            })
            .OrderByDescending(x => Math.Abs(x.DeltaVentaUf))
            .ToList();
    }

    private SensitivityScenarioRow CalculateWithPolicy(
        IEnumerable<CubicacionRow>? cubicacion,
        IEnumerable<ApuRow>? apus,
        IEnumerable<ItemizadoRow>? itemizado,
        SensitivityPolicy policy,
        BudgetSettings settings)
    {
        var baseCost = budgetCalculationService.CalculateBudget(cubicacion ?? Enumerable.Empty<CubicacionRow>(), settings, apus, itemizado);
        var adjusted = ApplyPolicy(cubicacion, apus, policy, settings);
        var newCost = budgetCalculationService.CalculateBudget(adjusted.Cubicacion, adjusted.Settings, adjusted.Apus, itemizado);

        return new SensitivityScenarioRow
        {
            MaterialVariationPct = policy.MaterialesPct,
            MaterialBaseUf = baseCost.MaterialesUf,
            MaterialNuevoUf = newCost.MaterialesUf,
            ManoObraUf = newCost.ManoObraUf,
            EquiposUf = newCost.EquiposUf,
            SubcontratosUf = newCost.SubcontratosUf,
            HerramientasUf = newCost.HerramientasUf,
            MermasUf = newCost.MermasUf,
            CostoDirectoUf = newCost.CostoDirectoUf,
            RiesgoUf = newCost.RiesgoUf,
            GastosGeneralesUf = newCost.GastosGeneralesUf,
            UtilidadUf = newCost.UtilidadUf,
            TotalVentaUf = newCost.TotalVentaUf,
            DeltaVentaUf = newCost.TotalVentaUf - baseCost.TotalVentaUf,
            DeltaVentaPct = baseCost.TotalVentaUf != 0m ? (newCost.TotalVentaUf - baseCost.TotalVentaUf) / baseCost.TotalVentaUf * 100m : 0m,
            UfM2 = newCost.UfM2,
            Estado = BuildScenarioStatus(baseCost.TotalVentaUf != 0m ? (newCost.TotalVentaUf - baseCost.TotalVentaUf) / baseCost.TotalVentaUf * 100m : policy.MaterialesPct)
        };
    }

    private static (List<CubicacionRow> Cubicacion, List<ApuRow> Apus, BudgetSettings Settings) ApplyPolicy(
        IEnumerable<CubicacionRow>? cubicacion,
        IEnumerable<ApuRow>? apus,
        SensitivityPolicy policy,
        BudgetSettings settings)
    {
        policy ??= new SensitivityPolicy();
        settings ??= new BudgetSettings();
        decimal ufFactor = SafeInverseFactor(policy.UfPct);
        decimal dolarFactor = Factor(policy.DolarPct);

        var adjustedRows = (cubicacion ?? Enumerable.Empty<CubicacionRow>())
            .Select(x => CloneCubicacionWithPolicy(x, policy, ufFactor, dolarFactor))
            .ToList();

        var adjustedApus = (apus ?? Enumerable.Empty<ApuRow>())
            .Select(x => CloneApuWithPolicy(x, policy, ufFactor, dolarFactor))
            .ToList();

        var adjustedSettings = CloneSettings(settings);
        adjustedSettings.MermasPct = MarkupPolicy.ClampPct(adjustedSettings.MermasPct + policy.MermasPct);
        adjustedSettings.Markup.GastosGeneralesPct = MarkupPolicy.ClampPct(adjustedSettings.Markup.GastosGeneralesPct + policy.GastosGeneralesPct);
        adjustedSettings.Markup.UtilidadPct = MarkupPolicy.ClampPct(adjustedSettings.Markup.UtilidadPct + policy.UtilidadPct);
        adjustedSettings.Markup.RiesgoPct = MarkupPolicy.ClampPct(adjustedSettings.Markup.RiesgoPct + policy.RiesgoPct);
        return (adjustedRows, adjustedApus, adjustedSettings);
    }

    private static CubicacionRow CloneCubicacionWithPolicy(CubicacionRow source, SensitivityPolicy policy, decimal ufFactor, decimal dolarFactor)
    {
        string tipo = (source.Tipo ?? "MAT").Trim().ToUpperInvariant();
        decimal materialFactor = Factor(policy.MaterialesPct) * ufFactor * dolarFactor;
        decimal laborFactor = Factor(policy.ManoObraPct) * ufFactor;
        decimal equipmentFactor = Factor(policy.EquiposPct) * ufFactor * dolarFactor;
        decimal subcontractFactor = Factor(policy.SubcontratosPct) * ufFactor * dolarFactor;
        decimal toolsFactor = Factor(policy.HerramientasPct) * ufFactor;
        decimal wasteFactor = Factor(policy.MermasPct) * ufFactor;

        decimal matFactor = materialFactor;
        decimal moFactor = laborFactor;
        if (tipo is "EQ" or "EQUIPO" or "EQUIPOS") matFactor = moFactor = equipmentFactor;
        else if (tipo is "SC" or "SUBCONTRATO" or "SUBCONTRATOS") matFactor = moFactor = subcontractFactor;
        else if (tipo is "HERR" or "HERRAMIENTA" or "HERRAMIENTAS") matFactor = moFactor = toolsFactor;
        else if (tipo is "MERMA" or "MERMAS") matFactor = moFactor = wasteFactor;
        else if (tipo is "MO" or "HH") matFactor = moFactor = laborFactor;

        return new CubicacionRow
        {
            Id = source.Id ?? Guid.NewGuid().ToString("N"),
            ItemId = source.ItemId ?? string.Empty,
            Tipo = source.Tipo ?? "MAT",
            Codigo = source.Codigo ?? string.Empty,
            Descripcion = source.Descripcion ?? string.Empty,
            Unidad = source.Unidad ?? string.Empty,
            Cantidad = source.Cantidad,
            MatUf = source.MatUf * matFactor,
            MoUf = source.MoUf * moFactor,
            Area = string.IsNullOrWhiteSpace(source.Area) ? "General" : source.Area,
            QtyExpressions = source.QtyExpressions ?? Array.Empty<string>()
        };
    }

    private static ApuRow CloneApuWithPolicy(ApuRow source, SensitivityPolicy policy, decimal ufFactor, decimal dolarFactor)
    {
        return new ApuRow
        {
            Id = source.Id,
            ItemId = source.ItemId,
            Descripcion = source.Descripcion,
            Unidad = source.Unidad,
            HerramientasPct = source.HerramientasPct,
            ImprevistosAlzaPct = source.ImprevistosAlzaPct,
            Recursos = (source.Recursos ?? new List<ApuRecursoRow>()).Select(r => CloneApuResourceWithPolicy(r, policy, ufFactor, dolarFactor)).ToList()
        };
    }

    private static ApuRecursoRow CloneApuResourceWithPolicy(ApuRecursoRow source, SensitivityPolicy policy, decimal ufFactor, decimal dolarFactor)
    {
        decimal factor = source.Tipo switch
        {
            ApuTipoRecurso.MAT => Factor(policy.MaterialesPct) * ufFactor * dolarFactor,
            ApuTipoRecurso.MO => Factor(policy.ManoObraPct) * ufFactor,
            ApuTipoRecurso.EQ => Factor(policy.EquiposPct) * ufFactor * dolarFactor,
            ApuTipoRecurso.SC => Factor(policy.SubcontratosPct) * ufFactor * dolarFactor,
            ApuTipoRecurso.HH => Factor(policy.HerramientasPct) * ufFactor,
            _ => ufFactor
        };

        return new ApuRecursoRow
        {
            Id = source.Id,
            Tipo = source.Tipo,
            CodigoMaterial = source.CodigoMaterial,
            Descripcion = source.Descripcion,
            Unidad = source.Unidad,
            Rendimiento = source.Rendimiento,
            PrecioUf = source.PrecioUf * factor,
            Cuadrilla = source.Cuadrilla,
            RendHH = source.RendHH
        };
    }

    private static BudgetSettings CloneSettings(BudgetSettings source)
    {
        return new BudgetSettings
        {
            MetrosCuadrados = source.MetrosCuadrados,
            HerramientasPct = source.HerramientasPct,
            MermasPct = source.MermasPct,
            ApuMode = source.ApuMode,
            ManualMaterialesUf = source.ManualMaterialesUf,
            ManualManoObraUf = source.ManualManoObraUf,
            ManualEquiposUf = source.ManualEquiposUf,
            ManualSubcontratosUf = source.ManualSubcontratosUf,
            ManualHerramientasUf = source.ManualHerramientasUf,
            ManualMermasUf = source.ManualMermasUf,
            Markup = new MarkupPolicy
            {
                GastosGeneralesPct = source.Markup?.GastosGeneralesPct ?? 0m,
                UtilidadPct = source.Markup?.UtilidadPct ?? 0m,
                RiesgoPct = source.Markup?.RiesgoPct ?? 0m,
                DescuentoPct = source.Markup?.DescuentoPct ?? 0m,
                IvaPct = source.Markup?.IvaPct ?? 19m,
                IncluirIvaEnTotal = source.Markup?.IncluirIvaEnTotal ?? false
            },
            Currency = new CurrencyPolicy
            {
                MonedaPresupuesto = source.Currency?.MonedaPresupuesto ?? "UF",
                ValorUfClp = source.Currency?.ValorUfClp ?? 0m,
                TipoCambioUsdClp = source.Currency?.TipoCambioUsdClp ?? 0m
            }
        };
    }

    private static decimal Factor(decimal pct)
    {
        decimal factor = 1m + pct / 100m;
        return factor < 0m ? 0m : factor;
    }

    private static decimal SafeInverseFactor(decimal pct)
    {
        decimal factor = Factor(pct);
        return factor <= 0m ? 0m : 1m / factor;
    }

    private static string NormalizeArea(string? value) => string.IsNullOrWhiteSpace(value) ? "General" : value.Trim();

    private static string BuildScenarioStatus(decimal deltaVentaPct)
    {
        if (deltaVentaPct <= 0m) return "Mejora margen";
        if (deltaVentaPct <= 3m) return "Controlado";
        if (deltaVentaPct <= 8m) return "Revisar oferta";
        return "Alto impacto";
    }
}

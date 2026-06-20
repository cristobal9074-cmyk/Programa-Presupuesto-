namespace PresupuestoElectrico;

public static class ProactiveAlertDefaults
{
    public const decimal DefaultVariancePct = 8m;
    public const int DefaultPartidasSinApu = 3;
    public const decimal DefaultPriceIncreasePct = 8m;
    public const int DefaultMaterialesSinPrecio = 0;

    public static void EnsureDefaults(
        IList<ProactiveAlertRuleRow> rules,
        ProjectInfoRow project,
        decimal legacyBudgetTotalAlertUf = 0m,
        decimal legacyVarianceAlertPct = 0m,
        int legacyPartidasSinApu = 0)
    {
        if (rules.Count > 0) return;

        decimal variance = legacyVarianceAlertPct > 0m ? legacyVarianceAlertPct : DefaultVariancePct;
        int sinApu = legacyPartidasSinApu > 0 ? legacyPartidasSinApu : DefaultPartidasSinApu;

        rules.Add(new ProactiveAlertRuleRow
        {
            Nombre = "Costo total supera umbral",
            Tipo = "CostoTotalUf",
            Umbral = legacyBudgetTotalAlertUf,
            Severidad = "Crítica",
            Mensaje = "El presupuesto supera el monto máximo definido."
        });
        rules.Add(new ProactiveAlertRuleRow
        {
            Nombre = "Desviación sobre base",
            Tipo = "VariacionPct",
            Umbral = variance,
            Severidad = "Advertencia",
            Mensaje = "La desviación contra el presupuesto base supera el umbral."
        });
        rules.Add(new ProactiveAlertRuleRow
        {
            Nombre = "Partidas sin APU",
            Tipo = "PartidasSinApu",
            Umbral = sinApu,
            Severidad = "Advertencia",
            Mensaje = "Hay demasiadas partidas sin análisis de precio unitario."
        });
        rules.Add(new ProactiveAlertRuleRow
        {
            Nombre = "Precios vencidos",
            Tipo = "PrecioVencido",
            Umbral = project.PriceExpiryCriticalDays <= 0 ? 180 : project.PriceExpiryCriticalDays,
            Severidad = "Advertencia",
            Mensaje = "Hay materiales con precio vencido que deben actualizarse antes de ofertar."
        });
        rules.Add(new ProactiveAlertRuleRow
        {
            Nombre = "Materiales sin precio",
            Tipo = "MaterialesSinPrecio",
            Umbral = DefaultMaterialesSinPrecio,
            Severidad = "Advertencia",
            Mensaje = "Hay materiales sin precio — los totales del presupuesto no son confiables."
        });

        if (project.PriceIncreaseAlertThresholdPct <= 0m)
            project.PriceIncreaseAlertThresholdPct = DefaultPriceIncreasePct;
    }

    public static decimal GetThreshold(IEnumerable<ProactiveAlertRuleRow> rules, string tipo, decimal fallback)
    {
        var rule = rules.FirstOrDefault(r =>
            r.Activa && string.Equals(r.Tipo, tipo, StringComparison.OrdinalIgnoreCase));
        if (rule == null) return fallback;
        if (string.Equals(tipo, "CostoTotalUf", StringComparison.OrdinalIgnoreCase))
            return rule.Umbral;
        return rule.Umbral > 0m ? rule.Umbral : fallback;
    }
}

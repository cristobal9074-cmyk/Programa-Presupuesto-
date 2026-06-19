using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Domain;

public sealed class ProactiveAlertDefaultsTests
{
    [Fact]
    public void EnsureDefaults_CreatesProjectRulesWithoutGlobalPrefs()
    {
        var rules = new List<ProactiveAlertRuleRow>();
        var project = new ProjectInfoRow();

        ProactiveAlertDefaults.EnsureDefaults(rules, project);

        Assert.Equal(4, rules.Count);
        Assert.Contains(rules, r => r.Tipo == "CostoTotalUf");
        Assert.Contains(rules, r => r.Tipo == "VariacionPct" && r.Umbral == ProactiveAlertDefaults.DefaultVariancePct);
        Assert.Equal(ProactiveAlertDefaults.DefaultPriceIncreasePct, project.PriceIncreaseAlertThresholdPct);
    }

    [Fact]
    public void GetThreshold_ReadsActiveProjectRule()
    {
        var rules = new List<ProactiveAlertRuleRow>
        {
            new() { Tipo = "VariacionPct", Umbral = 12m, Activa = true }
        };

        Assert.Equal(12m, ProactiveAlertDefaults.GetThreshold(rules, "VariacionPct", 8m));
        Assert.Equal(8m, ProactiveAlertDefaults.GetThreshold(rules, "Missing", 8m));
    }
}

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

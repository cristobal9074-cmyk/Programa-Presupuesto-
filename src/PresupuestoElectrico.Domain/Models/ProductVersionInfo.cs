namespace PresupuestoElectrico;

public static class ProductVersionInfo
{
    public const string ProductVersion = "3.140.0";
    public const int DatabaseSchemaVersion = 16;
    public const int ProjectFormatVersion = 6;
    public const int CalculationEngineVersion = 2;

    public static string ProductVersionLabel => $"v{ProductVersion}";
    public static string ProjectFormatLabel => $"pepro-{ProjectFormatVersion}";
    public static string CalculationEngineLabel => $"cost-engine-{CalculationEngineVersion}";

    public static string TechnicalSummary =>
        $"Producto {ProductVersionLabel} · DB {DatabaseSchemaVersion} · Proyecto {ProjectFormatVersion} · Motor {CalculationEngineVersion}";
}

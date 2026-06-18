namespace PresupuestoElectrico;

public static class ProductVersionInfo
{
    public const int DatabaseSchemaVersion = 17;
    public const int ProjectFormatVersion = 6;
    public const int CalculationEngineVersion = 2;

    public static string ProductVersion => AssemblyVersion(3);
    public static string ProductVersionLabel => $"v{ProductVersion}";
    public static string ProjectFormatLabel => $"pepro-{ProjectFormatVersion}";
    public static string CalculationEngineLabel => $"cost-engine-{CalculationEngineVersion}";

    public static string TechnicalSummary =>
        $"Producto {ProductVersionLabel} · DB {DatabaseSchemaVersion} · Proyecto {ProjectFormatVersion} · Motor {CalculationEngineVersion}";

    private static string AssemblyVersion(int fieldCount)
    {
        var v = System.Reflection.Assembly.GetEntryAssembly()?.GetName()?.Version;
        return v is null ? "0.0.0" : fieldCount switch
        {
            1 => $"{v.Major}",
            2 => $"{v.Major}.{v.Minor}",
            3 => $"{v.Major}.{v.Minor}.{v.Build}",
            _ => v.ToString()
        };
    }
}

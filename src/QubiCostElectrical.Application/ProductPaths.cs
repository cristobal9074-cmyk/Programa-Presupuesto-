using System.IO;

namespace QubiCostElectrical;

public static class ProductPaths
{
    public static string GetLocalAppDataRoot()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string canonical = Path.Combine(local, ProductIdentity.AppDataFolderName);
        string legacy = Path.Combine(local, ProductIdentity.LegacyAppDataFolderName);

        if (Directory.Exists(canonical))
            return canonical;

        if (Directory.Exists(legacy))
        {
            try
            {
                Directory.Move(legacy, canonical);
                return canonical;
            }
            catch
            {
                return legacy;
            }
        }

        Directory.CreateDirectory(canonical);
        return canonical;
    }

    public static string AutoSaveDirectory()
        => Path.Combine(GetLocalAppDataRoot(), "Autosave");

    public static string DatabaseDirectory()
        => Path.Combine(GetLocalAppDataRoot(), "Database");

    public static string PreferencesFile()
        => Path.Combine(GetLocalAppDataRoot(), "preferences.json");

    public static string AuthDatabaseFile()
        => Path.Combine(GetLocalAppDataRoot(), "auth.db");

    public static string PriceBankDatabaseFile()
        => Path.Combine(GetLocalAppDataRoot(), "banco_precios.db");

    public static string ResolvePriceBankDatabaseFile(string? overridePath)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
            return overridePath.Trim();
        return PriceBankDatabaseFile();
    }

    public static bool IsUncPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var trimmed = path.Trim();
        return trimmed.StartsWith(@"\\", StringComparison.Ordinal);
    }

    public static bool IsAbsolutePriceBankPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var trimmed = path.Trim();
        return IsUncPath(trimmed) || Path.IsPathRooted(trimmed);
    }

    public static string EconomicIndicatorsCacheFile()
        => Path.Combine(GetLocalAppDataRoot(), "indicators_cache.json");
}

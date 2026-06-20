using System;
using System.IO;

namespace PresupuestoElectrico;

public static class ProjectStoragePaths
{
    public static bool IsSqliteProjectFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        if (path.EndsWith(".pepro.db", StringComparison.OrdinalIgnoreCase))
            return true;

        string ext = Path.GetExtension(path);
        return ext.Equals(".pepro", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".db", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsJsonProjectFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase);
    }

    internal static string AutoSaveDirectory()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "PresupuestoElectricoPRO", "Autosave");
    }

    internal static string SQLiteDirectory()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "PresupuestoElectricoPRO", "Database");
    }

    public static string GetAutoSavePathForProject(string projectPath, string fallbackProjectName)
    {
        string dir = Path.GetDirectoryName(projectPath) ?? AutoSaveDirectory();
        string name = Path.GetFileNameWithoutExtension(projectPath);
        if (string.IsNullOrWhiteSpace(name))
            name = fallbackProjectName;

        return Path.Combine(dir, name + ".pepro.autosave");
    }

    internal static string GetSqliteSidecarPath(IProjectRepository repository, string projectPath, string fallbackProjectName)
    {
        return repository.GetSQLiteDatabasePathForProject(
            projectPath,
            SQLiteDirectory(),
            fallbackProjectName);
    }
}

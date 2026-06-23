using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class ProjectStoragePathsTests
{
    [Theory]
    [InlineData(@"C:\obra\presupuesto.db", true)]
    [InlineData(@"C:\obra\presupuesto.DB", true)]
    [InlineData(@"C:\obra\presupuesto.pepro.db", true)]
    [InlineData(@"C:\obra\presupuesto.PEPRO.DB", true)]
    [InlineData(@"C:\obra\presupuesto.pepro", true)]
    [InlineData(@"C:\obra\presupuesto.PEPRO", true)]
    [InlineData(@"C:\obra\presupuesto.json", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void IsSqliteProjectFile_DetectsDatabaseExtensions(string path, bool expected)
    {
        Assert.Equal(expected, ProjectStoragePaths.IsSqliteProjectFile(path));
    }

    [Theory]
    [InlineData(@"C:\obra\presupuesto.json", true)]
    [InlineData(@"C:\obra\presupuesto.JSON", true)]
    [InlineData(@"C:\obra\presupuesto.pepro", false)]
    [InlineData(@"C:\obra\presupuesto.PEPRO", false)]
    [InlineData(@"C:\obra\presupuesto.db", false)]
    [InlineData(@"C:\obra\presupuesto.pepro.db", false)]
    [InlineData("", false)]
    public void IsJsonProjectFile_DetectsJsonExtensions(string path, bool expected)
    {
        Assert.Equal(expected, ProjectStoragePaths.IsJsonProjectFile(path));
    }

    [Fact]
    public void GetAutoSavePathForProject_UsesSidecarNextToProject()
    {
        string path = ProjectStoragePaths.GetAutoSavePathForProject(@"D:\clientes\Edificio Norte.pepro", "Proyecto");

        Assert.EndsWith("Edificio Norte.pepro.autosave", path);
        Assert.StartsWith(@"D:\clientes", path);
    }

    [Fact]
    public void GetAutoSavePathForProject_UsesFallbackNameWhenPathIsEmpty()
    {
        string result = ProjectStoragePaths.GetAutoSavePathForProject("", "mi-proyecto");

        Assert.EndsWith("mi-proyecto.pepro.autosave", result);
    }

    [Fact]
    public void GetAutoSavePathForProject_AutosaveExtensionAlwaysPresent()
    {
        string result = ProjectStoragePaths.GetAutoSavePathForProject(@"C:\a\b.db", "fallback");

        Assert.EndsWith(".pepro.autosave", result);
    }
}

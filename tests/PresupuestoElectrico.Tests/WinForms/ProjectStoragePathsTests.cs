using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class ProjectStoragePathsTests
{
    [Theory]
    [InlineData(@"C:\obra\presupuesto.db", true)]
    [InlineData(@"C:\obra\presupuesto.pepro.db", true)]
    [InlineData(@"C:\obra\presupuesto.pepro", false)]
    [InlineData(@"C:\obra\presupuesto.json", false)]
    public void IsSqliteProjectFile_DetectsDatabaseExtensions(string path, bool expected)
    {
        Assert.Equal(expected, ProjectStoragePaths.IsSqliteProjectFile(path));
    }

    [Theory]
    [InlineData(@"C:\obra\presupuesto.pepro", true)]
    [InlineData(@"C:\obra\presupuesto.json", true)]
    [InlineData(@"C:\obra\presupuesto.db", false)]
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
}

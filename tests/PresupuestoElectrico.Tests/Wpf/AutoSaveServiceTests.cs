using System.IO;
using QubiCostElectrical.Wpf.Infrastructure;
using Xunit;

namespace PresupuestoElectrico.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class AutoSaveServiceTests
{
    public AutoSaveServiceTests()
    {
        QubiCostElectrical.Wpf.Infrastructure.WpfAppHost.Initialize();
    }

    [Fact]
    public void GetAutoSavePath_ReturnsProjectPathPlusExtension()
    {
        var path = AutoSaveService.GetAutoSavePath(@"C:\proyecto.pepro");
        Assert.Equal(@"C:\proyecto.pepro.autosave", path);
    }

    [Fact]
    public void GetAutoSavePath_ReturnsFallback_WhenProjectPathEmpty()
    {
        var path = AutoSaveService.GetAutoSavePath("");
        Assert.Contains("QubiCostElectrical", path);
        Assert.EndsWith(".pepro.autosave", path);
    }

    [Fact]
    public void IsAutoSaveNewer_ReturnsFalse_WhenNoAutoSave()
    {
        var result = AutoSaveService.IsAutoSaveNewer(@"C:\__nonexistent__\test.pepro");
        Assert.False(result);
    }

    [Fact]
    public void DeleteAutoSave_RemovesAutoSaveFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "test");
            var autoPath = AutoSaveService.GetAutoSavePath(path);
            File.WriteAllText(autoPath, "autosave");
            Assert.True(File.Exists(autoPath));
            AutoSaveService.DeleteAutoSave(path);
            Assert.False(File.Exists(autoPath));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            var autoPath = AutoSaveService.GetAutoSavePath(path);
            if (File.Exists(autoPath)) File.Delete(autoPath);
        }
    }
}

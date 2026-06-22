using System.IO;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Infrastructure;
using Xunit;

namespace PresupuestoElectrico.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class RecentProjectsServiceTests : IDisposable
{
    private readonly string tempFile;
    private readonly IDisposable scope;
    private readonly RecentProjectsService svc;

    public RecentProjectsServiceTests()
    {
        tempFile = Path.Combine(Path.GetTempPath(), $"recent_test_{Guid.NewGuid():N}.json");
        scope = UserPreferencesStore.UsePreferencesFilePathForTests(tempFile);
        svc = new RecentProjectsService();
    }

    public void Dispose() => scope.Dispose();

    [Fact]
    public void Add_SingleProject_AppearsInGetProjects()
    {
        svc.AddProject(@"C:\proyecto\test.pepro");
        var list = svc.GetProjects();
        Assert.Single(list);
        Assert.Equal(@"C:\proyecto\test.pepro", list[0].Path);
    }

    [Fact]
    public void Add_SamePath_NoDuplicate()
    {
        svc.AddProject(@"C:\proyecto\test.pepro");
        svc.AddProject(@"C:\proyecto\test.pepro");
        Assert.Single(svc.GetProjects());
    }

    [Fact]
    public void Add_SamePathDifferentCase_NoDuplicate()
    {
        svc.AddProject(@"C:\Proyecto\Test.pepro");
        svc.AddProject(@"c:\proyecto\test.pepro");
        Assert.Single(svc.GetProjects());
    }

    [Fact]
    public void Add_MoreThan8_KepsOnlyLast8()
    {
        for (int i = 1; i <= 10; i++)
            svc.AddProject($@"C:\p{i}\proj.pepro");

        Assert.Equal(8, svc.GetProjects().Count);
    }

    [Fact]
    public void Add_ReordersToMRU()
    {
        svc.AddProject(@"C:\a\a.pepro");
        svc.AddProject(@"C:\b\b.pepro");
        svc.AddProject(@"C:\a\a.pepro");

        var list = svc.GetProjects();
        Assert.Equal(@"C:\a\a.pepro", list[0].Path);
        Assert.Equal(@"C:\b\b.pepro", list[1].Path);
    }

    [Fact]
    public void Remove_ExistingEntry_Removed()
    {
        svc.AddProject(@"C:\a\a.pepro");
        svc.AddProject(@"C:\b\b.pepro");
        svc.RemoveProject(@"C:\a\a.pepro");

        var list = svc.GetProjects();
        Assert.Single(list);
        Assert.Equal(@"C:\b\b.pepro", list[0].Path);
    }

    [Fact]
    public void Remove_NonExistentEntry_NoError()
    {
        svc.AddProject(@"C:\a\a.pepro");
        svc.RemoveProject(@"C:\inexistente\x.pepro");
        Assert.Single(svc.GetProjects());
    }

    [Fact]
    public void GetProjects_MissingFile_ReturnsEntryWithMinDate()
    {
        svc.AddProject(@"C:\no\existe.pepro");
        var list = svc.GetProjects();
        Assert.Single(list);
        Assert.Equal(DateTime.MinValue, list[0].LastModified);
    }

    [Fact]
    public void GetProjects_ExistingFile_ReturnsRealDate()
    {
        var path = Path.GetTempFileName();
        try
        {
            svc.AddProject(path);
            var list = svc.GetProjects();
            Assert.Single(list);
            Assert.NotEqual(DateTime.MinValue, list[0].LastModified);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RemoveMissing_RemovesOnlyNonExistentFiles()
    {
        var existing = Path.GetTempFileName();
        try
        {
            svc.AddProject(existing);
            svc.AddProject(@"C:\ghost\file.pepro");
            svc.RemoveMissing();
            var list = svc.GetProjects();
            Assert.Single(list);
            Assert.Equal(existing, list[0].Path);
        }
        finally
        {
            File.Delete(existing);
        }
    }

    [Fact]
    public void Persistence_SurvivesNewInstance()
    {
        svc.AddProject(@"C:\mi\proyecto.pepro");

        var svc2 = new RecentProjectsService();
        var list = svc2.GetProjects();
        Assert.Single(list);
        Assert.Equal(@"C:\mi\proyecto.pepro", list[0].Path);
    }
}

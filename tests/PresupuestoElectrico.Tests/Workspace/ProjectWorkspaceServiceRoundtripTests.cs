using System.IO;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Workspace;

public sealed class ProjectWorkspaceServiceRoundtripTests
{
    [Fact]
    public async Task SaveAsAndOpen_PreservesProjectInfoFields()
    {
        var services = AppServices.CreateDefault();
        var session = new BudgetProjectSession();
        session.NewProject("roundtrip");
        session.ProjectInfo.Nombre = "Proyecto WPF Roundtrip";
        session.ProjectInfo.Cliente = "Cliente QA";
        session.ProjectInfo.MetrosCuadrados = 1250m;
        session.ProjectInfo.OfertaPdf.ScopeText = "Alcance persistido";
        session.MarkDirty("test");

        var workspace = new ProjectWorkspaceService(session, services.ProjectRepository, services.Validation);
        string path = Path.Combine(Path.GetTempPath(), $"pepro-wpf-{Guid.NewGuid():N}.json");

        try
        {
            await workspace.SaveAsAsync(path);

            var session2 = new BudgetProjectSession();
            var workspace2 = new ProjectWorkspaceService(session2, services.ProjectRepository, services.Validation);
            await workspace2.OpenAsync(path);

            Assert.Equal("Proyecto WPF Roundtrip", session2.ProjectInfo.Nombre);
            Assert.Equal("Cliente QA", session2.ProjectInfo.Cliente);
            Assert.Equal(1250m, session2.ProjectInfo.MetrosCuadrados);
            Assert.Equal("Alcance persistido", session2.ProjectInfo.OfertaPdf.ScopeText);
            Assert.False(session2.IsDirty);
        }
        finally
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException)
            {
            }
        }
    }

    [Fact]
    public async Task Open_WhenJsonIsCorrupted_UsesBackup()
    {
        var services = AppServices.CreateDefault();
        var session = new BudgetProjectSession();
        session.NewProject("backup");
        session.ProjectInfo.Nombre = "Proyecto con respaldo";
        session.ProjectInfo.Cliente = "Cliente Respaldo";
        session.MarkDirty("test");

        var workspace = new ProjectWorkspaceService(session, services.ProjectRepository, services.Validation);
        string path = Path.Combine(Path.GetTempPath(), $"pepro-backup-{Guid.NewGuid():N}.json");
        string backupPath = path + ".bak";

        try
        {
            await workspace.SaveAsAsync(path);

            File.Copy(path, backupPath, overwrite: true);
            await File.WriteAllTextAsync(path, "{invalid json");

            var session2 = new BudgetProjectSession();
            var workspace2 = new ProjectWorkspaceService(session2, services.ProjectRepository, services.Validation);
            await workspace2.OpenAsync(path);

            Assert.Equal("Proyecto con respaldo", session2.ProjectInfo.Nombre);
            Assert.Equal("Cliente Respaldo", session2.ProjectInfo.Cliente);
            Assert.False(session2.IsDirty);
        }
        finally
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
                if (File.Exists(backupPath))
                    File.Delete(backupPath);
            }
            catch (IOException)
            {
            }
        }
    }
}

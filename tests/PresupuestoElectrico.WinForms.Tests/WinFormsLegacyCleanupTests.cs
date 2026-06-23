using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class WinFormsLegacyCleanupTests
{
    private static readonly string WinFormsRoot = FindWinFormsRoot();

    private static readonly string[] RemovedRelativePaths =
    [
        "Forms/MainForm.Pages.cs",
        "Forms/MainForm.ProjectLoader.cs",
        "Forms/MainForm.ProjectCenter.cs",
        "Pages/AppPageRenderer.cs",
        "Pages/PageRenderRegistry.cs",
        "Pages/ViewModels.cs",
        "Pages/ProyectoPage.cs",
        "Pages/ExportarPage.cs",
        "Pages/MonedasPage.cs",
        "Pages/DashboardPage/DashboardPage.cs",
        "Forms/MainForm.Dashboard.cs",
        "Forms/MainForm.DashboardExpandedCharts.cs",
        "Forms/MainForm.Database.cs",
        "Forms/MainForm.AutoSave.cs",
        "Forms/MainForm.ProjectLoader.cs",
        "Forms/MainForm.ProjectHome.cs",
        "Forms/MainForm.ProjectSwitcher.cs",
        "Forms/MainForm.ProjectCenter.cs",
        "Pages/CubicacionPage/CubicacionPage.cs",
        "Pages/CubicacionSCPage/CubicacionSCPage.cs",
        "Pages/CubicacionWorkspacePage/CubicacionWorkspacePage.cs",
        "Pages/CubicacionSCWorkspacePage/CubicacionSCWorkspacePage.cs",
        "Pages/DashboardWorkspacePage/DashboardWorkspacePage.cs",
        "Pages/ProyectoWorkspacePage.cs",
        "Pages/BudgetUi.cs",
        "Features/Apus/ApuPage.cs",
        "Features/Precios/PreciosPage.cs",
        "Features/Itemizado/ItemizadoPage.cs",
        "Features/Plantillas/PlantillasPage.cs",
        "Features/Revision/RevisionPage.cs",
        "Composition/PageServiceFactory.cs",
        "Composition/PageServiceImplementations.cs",
        "Composition/Interfaces/PageServicesInterfaces.cs",
        "Hybrid/HybridUiContracts.cs",
        "Navigation/NavigationService.cs",
    ];

    [Fact]
    public void LegacyPageRendererFiles_AreRemoved()
    {
        var present = RemovedRelativePaths
            .Select(rel => Path.Combine(WinFormsRoot, rel))
            .Where(File.Exists)
            .Select(rel => Path.GetRelativePath(WinFormsRoot, rel))
            .ToList();

        Assert.True(
            present.Count == 0,
            "Archivos legacy que debían eliminarse:" + Environment.NewLine + string.Join(Environment.NewLine, present));
    }

    [Fact]
    public void Navigation_UsesWorkspacePageFactoryOnly()
    {
        var navigator = File.ReadAllText(Path.Combine(WinFormsRoot, "Navigation", "PageNavigator.cs"));
        Assert.Contains("IWorkspacePageFactory", navigator, StringComparison.Ordinal);
        Assert.DoesNotContain("IAppPageRenderer", navigator, StringComparison.Ordinal);
        Assert.DoesNotContain("PageRenderRegistry", navigator, StringComparison.Ordinal);
    }

    [Fact]
    public void WorkspacePages_LiveUnderFeaturesOnly()
    {
        var featuresRoot = Path.Combine(WinFormsRoot, "Features");
        var pagesRoot = Path.Combine(WinFormsRoot, "Pages");

        Assert.False(Directory.Exists(pagesRoot), "El directorio Pages/ ya no debe existir; las pantallas viven en Features/.");

        var workspacePagesOutsideFeatures = Directory
            .GetFiles(WinFormsRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => IsWorkspacePageImplementation(Path.GetFileName(path)))
            .Where(path => !path.StartsWith(featuresRoot, StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(WinFormsRoot, path))
            .ToList();

        Assert.True(
            workspacePagesOutsideFeatures.Count == 0,
            "Workspace pages fuera de Features/:" + Environment.NewLine + string.Join(Environment.NewLine, workspacePagesOutsideFeatures));
    }

    private static bool IsWorkspacePageImplementation(string fileName)
    {
        if (fileName is "WorkspacePageBase.cs" or "WorkspacePageFactory.cs" or "IWorkspacePage.cs" or "IWorkspacePageFactory.cs")
            return false;

        return fileName.EndsWith("WorkspacePage.cs", StringComparison.Ordinal)
            || fileName.Contains("WorkspacePage.", StringComparison.Ordinal);
    }

    private static string FindWinFormsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "PresupuestoElectrico.WinForms");
            if (Directory.Exists(candidate))
                return candidate;

            candidate = Path.Combine(dir.FullName, "PresupuestoElectrico.WinForms");
            if (Directory.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        throw new InvalidOperationException("No se encontró PresupuestoElectrico.WinForms.");
    }
}

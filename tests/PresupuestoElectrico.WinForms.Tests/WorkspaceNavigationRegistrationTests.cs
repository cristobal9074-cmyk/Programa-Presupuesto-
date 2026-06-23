using System.IO;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class WorkspaceNavigationRegistrationTests
{
    private static readonly NavigationPage[] RequiredFactoryPages =
    [
        NavigationPage.Inicio,
        NavigationPage.Proyecto,
        NavigationPage.Dashboard,
        NavigationPage.Itemizado,
        NavigationPage.Cubicacion,
        NavigationPage.CubicacionSC,
        NavigationPage.Buscador,
        NavigationPage.ListaCompra,
        NavigationPage.Plantillas,
        NavigationPage.ConjuntosElectricos,
        NavigationPage.HojaCosto,
        NavigationPage.Monedas,
        NavigationPage.Preferencias,
        NavigationPage.RevisionFinal,
        NavigationPage.Exportar,
        NavigationPage.Versiones,
    ];

    [Fact]
    public void MainForm_registers_all_workspace_pages_in_factory()
    {
        string source = File.ReadAllText(LocateWorkspaceNavigationSource());

        foreach (NavigationPage page in RequiredFactoryPages)
        {
            string pattern = $@"workspacePageFactory\.Register\(\s*NavigationPage\.{page}\s*,";
            Assert.Matches(pattern, source);
        }
    }

    [Fact]
    public void Workspace_factory_count_matches_primary_routes()
    {
        string source = File.ReadAllText(LocateWorkspaceNavigationSource());
        int count = source.Split("workspacePageFactory.Register(", StringSplitOptions.None).Length - 1;
        Assert.Equal(RequiredFactoryPages.Length, count);
    }

    private static string LocateWorkspaceNavigationSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "PresupuestoElectrico.WinForms",
                "Forms",
                "MainForm.WorkspaceNavigation.cs");
            if (File.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        throw new FileNotFoundException("MainForm.WorkspaceNavigation.cs no encontrado");
    }
}

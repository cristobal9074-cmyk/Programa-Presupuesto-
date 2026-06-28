using System.IO;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.Itemizado;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;
using Xunit;

namespace QubiCostElectrical.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class ItemizadoViewModelTests
{
    private sealed class FakeShell : IShellNavigationHost
    {
        public ShellRoute CurrentRoute { get; private set; } = ShellRoute.Itemized;
        public string ActiveProjectLabel => "";

        public bool RequestNavigate(ShellRoute route, bool force = false)
        {
            CurrentRoute = route;
            return true;
        }

        public bool RequestNavigate(ShellRoute route, WorkspaceNavigationContext? context, bool force = false) =>
            RequestNavigate(route, force);

        public WpfAppHost Host => WpfAppHost.Current;
        public Task NewProjectAsync() => Task.CompletedTask;
        public Task OpenProjectAsync() => Task.CompletedTask;
        public Task<bool> CloseProjectAsync() => Task.FromResult(true);
        public Task OpenRecentProjectAsync(string path) => Task.CompletedTask;
        public void RemoveRecentProject(string path) { }
        public Task SaveProjectAsync() => Task.CompletedTask;
        public Task SaveProjectAsAsync() => Task.CompletedTask;
        public void RefreshChrome() { }
    }

    public ItemizadoViewModelTests() => WpfTestHost.EnsureInitialized();

    [Fact]
    public void Refresh_WithoutOpenProject_ShowsEmptyState()
    {
        var host = WpfAppHost.Current;
        host.Session.NewProject("itemizado-empty");

        var vm = new ItemizadoViewModel(new FakeShell(), host);
        vm.Refresh();

        Assert.True(vm.ShowEmptyState);
        Assert.Empty(vm.Rows);
    }

    [Fact]
    public async Task FilterMode_ChangesActiveFilterFlags()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"itemizado-filter-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("itemizado-filter");
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "P1",
            Item = "1.1",
            Descripcion = "Canalización",
            Unidad = "ML",
            Cantidad = 10m
        });
        await host.ProjectWorkspace.SaveAsAsync(path);

        var vm = new ItemizadoViewModel(new FakeShell(), host);
        vm.Refresh();

        Assert.True(vm.IsFilterTodos);

        vm.FilterMode = ItemizadoFilterMode.Incompletos;
        Assert.True(vm.IsFilterIncompletos);
        Assert.False(vm.IsFilterTodos);

        vm.FilterMode = ItemizadoFilterMode.SinPrecio;
        Assert.True(vm.IsFilterSinPrecio);
        Assert.False(vm.IsFilterIncompletos);
    }

    [Fact]
    public async Task ReadOnly_DisablesAddCommands()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"itemizado-readonly-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("itemizado-readonly");
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "P1",
            Item = "1.1",
            Descripcion = "Tablero",
            Unidad = "UN",
            Cantidad = 1m
        });
        await host.ProjectWorkspace.SaveAsAsync(path);

        host.Session.SetRoleReadOnly(true, "Prueba solo lectura");

        var vm = new ItemizadoViewModel(new FakeShell(), host);
        vm.Refresh();

        Assert.True(vm.IsReadOnly);
        Assert.False(vm.AddPartidaCommand.CanExecute(null));
        Assert.False(vm.AddTitleCommand.CanExecute(null));
    }

    [Fact]
    public async Task Refresh_UpdatesSummaryCounts()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"itemizado-summary-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("itemizado-summary");
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "T1",
            Item = "1",
            Descripcion = "INSTALACIONES",
            EsTitulo = true
        });
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "P1",
            Item = "1.1",
            Descripcion = "Canalización PVC",
            Unidad = "ML",
            Cantidad = 25m
        });
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "P2",
            Item = "1.2",
            Descripcion = "Cableado",
            Unidad = "ML",
            Cantidad = 40m
        });
        await host.ProjectWorkspace.SaveAsAsync(path);

        var vm = new ItemizadoViewModel(new FakeShell(), host);
        vm.Refresh();

        Assert.False(vm.ShowEmptyState);
        Assert.Equal("2", vm.SummaryPartidas);
        Assert.Contains("2 partidas", vm.SummaryStripText);
    }

    [Fact]
    public async Task FilterIncompletos_ExcludesCompletedPartidas()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"itemizado-incompletos-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("itemizado-incompletos");
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "P1",
            Item = "1.1",
            Descripcion = "Sin cubicar",
            Unidad = "UN",
            Cantidad = 1m
        });
        await host.ProjectWorkspace.SaveAsAsync(path);

        var vm = new ItemizadoViewModel(new FakeShell(), host);
        vm.Refresh();
        vm.FilterMode = ItemizadoFilterMode.Incompletos;

        Assert.True(vm.IsFilterIncompletos);
        Assert.Contains(vm.Rows, r => r.Item == "1.1");
    }
}

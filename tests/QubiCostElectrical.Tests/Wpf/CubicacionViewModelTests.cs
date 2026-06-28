using System.IO;
using QubiCostElectrical;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;
using CubicacionPageVm = QubiCostElectrical.Wpf.Features.Cubicacion.CubicacionViewModel;
using Xunit;

namespace QubiCostElectrical.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class CubicacionViewModelTests
{
    private sealed class FakeShell : IShellNavigationHost
    {
        public ShellRoute CurrentRoute { get; private set; } = ShellRoute.Takeoff;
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

    public CubicacionViewModelTests() => WpfTestHost.EnsureInitialized();

    [Fact]
    public async Task Load_WhenPartidaHasNoRows_IsEmpty()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"cubicacion-empty-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("cubicacion-empty");
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "P1",
            Item = "1.1",
            Descripcion = "Canalización",
            Unidad = "ML",
            Cantidad = 10m
        });
        await host.ProjectWorkspace.SaveAsAsync(path);

        var vm = new CubicacionPageVm(new FakeShell(), host);

        Assert.True(vm.HasPartida);
        Assert.Empty(vm.Rows);
        Assert.True(vm.IsEmpty);
    }

    [Fact]
    public async Task ReadOnly_DisablesAddRow()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"cubicacion-readonly-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("cubicacion-readonly");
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

        var vm = new CubicacionPageVm(new FakeShell(), host);

        Assert.False(vm.AddRowCommand.CanExecute(null));
        Assert.False(vm.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task SelectedRow_UpdatesFormulaBarText()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"cubicacion-formula-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("cubicacion-formula");
        host.Session.Itemizado.Add(new ItemizadoRow
        {
            Id = "P1",
            Item = "1.1",
            Descripcion = "Canalización",
            Unidad = "ML",
            Cantidad = 10m
        });
        host.Session.Cubicacion.Add(new CubicacionRow
        {
            Id = "C1",
            ItemId = "P1",
            Tipo = "MAT",
            Codigo = "PVC20",
            Descripcion = "Tubo PVC",
            Unidad = "ML",
            Cantidad = 12m,
            TotalExpression = "10+2"
        });
        await host.ProjectWorkspace.SaveAsAsync(path);

        var vm = new CubicacionPageVm(new FakeShell(), host);
        vm.SelectedRow = vm.Rows[0];

        Assert.Equal("10+2", vm.FormulaBarText);
        Assert.False(vm.FormulaBarHasError);
        Assert.StartsWith("= ", vm.FormulaBarResult);

        vm.FormulaBarText = "5*3";
        Assert.Equal("5*3", vm.FormulaBarText);
        Assert.Contains("15", vm.FormulaBarResult);
    }

    [Fact]
    public async Task SelectPartida_LoadsRowsForItem()
    {
        var host = WpfAppHost.Current;
        var path = Path.Combine(Path.GetTempPath(), $"cubicacion-partida-{Guid.NewGuid():N}.qce");
        host.Session.NewProject("cubicacion-partida");
        host.Session.Itemizado.Add(new ItemizadoRow { Id = "P1", Item = "1.1", Descripcion = "A", Unidad = "ML", Cantidad = 1m });
        host.Session.Itemizado.Add(new ItemizadoRow { Id = "P2", Item = "1.2", Descripcion = "B", Unidad = "ML", Cantidad = 1m });
        host.Session.Cubicacion.Add(new CubicacionRow { Id = "C1", ItemId = "P1", Tipo = "MAT", Codigo = "A1", Descripcion = "Mat A", Unidad = "ML", Cantidad = 1m });
        await host.ProjectWorkspace.SaveAsAsync(path);

        var vm = new CubicacionPageVm(new FakeShell(), host);
        var second = vm.Partidas.FirstOrDefault(p => p.Id == "P2");
        Assert.NotNull(second);
        vm.SelectPartida(second!);

        Assert.Empty(vm.Rows);
        Assert.True(vm.IsEmpty);
    }
}

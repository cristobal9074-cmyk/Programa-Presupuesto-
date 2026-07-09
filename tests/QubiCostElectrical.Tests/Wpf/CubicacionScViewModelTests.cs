using QubiCostElectrical;
using QubiCostElectrical.Wpf.Features.CubicacionSc;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;
using Xunit;

namespace QubiCostElectrical.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class CubicacionScViewModelTests
{
    private sealed class FakeShell : IShellNavigationHost
    {
        public ShellRoute CurrentRoute { get; private set; } = ShellRoute.CubicacionSc;
        public string ActiveProjectLabel => "";
        public bool RequestNavigate(ShellRoute route, bool force = false) { CurrentRoute = route; return true; }
        public bool RequestNavigate(ShellRoute route, WorkspaceNavigationContext? context, bool force = false) => RequestNavigate(route, force);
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

    public CubicacionScViewModelTests() => WpfTestHost.EnsureInitialized();

    private static CubicacionScViewModel CreateWithProject(string projectName)
    {
        var host = WpfAppHost.Current;
        host.Session.NewProject(projectName);
        host.Session.CurrentProjectPath = $"{projectName}.qce";
        return new CubicacionScViewModel(new FakeShell(), host);
    }

    [Fact]
    public void Tipos_ExposeLosCincoSistemasDeUso()
    {
        var vm = CreateWithProject("csc-tipos");

        Assert.Equal(new[] { "A", "E", "CL", "C", "F" }, vm.Tipos);
    }

    [Fact]
    public void Fase_AlCambiar_AplicaNumConductoresYMermaDelSistema()
    {
        var vm = CreateWithProject("csc-fase");
        vm.AddCircuitoCommand.Execute(null);
        var circuito = vm.SelectedCircuito!;

        circuito.Fase = "T";

        Assert.Equal(5m, circuito.NumConductores);
        Assert.Equal(8m, circuito.MermaPct);
    }

    // Regresión: agregar un artefacto que YA existe en el catálogo del proyecto debe heredar
    // su categoría; agregar uno nuevo debe registrarlo en el catálogo (con categoría "Otro")
    // para que quede disponible la próxima vez, sin duplicar la entrada si se repite.
    [Fact]
    public void AddArtefacto_ConNombreExistenteEnCatalogo_HeredaCategoria()
    {
        var vm = CreateWithProject("csc-artefacto-existente");
        vm.AddCircuitoCommand.Execute(null);

        vm.NuevoArtefactoNombre = "INT 9/12";
        vm.NuevoArtefactoCantidad = 3;
        vm.AddArtefactoCommand.Execute(null);

        var artefacto = Assert.Single(vm.SelectedCircuito!.Artefactos);
        Assert.Equal("INT 9/12", artefacto.Nombre);
        Assert.Equal("Interruptor", artefacto.Categoria);
        Assert.Equal(3m, artefacto.Cantidad);
    }

    [Fact]
    public void AddArtefacto_ConNombreNuevo_LoRegistraEnElCatalogoDelProyecto()
    {
        var vm = CreateWithProject("csc-artefacto-nuevo");
        vm.AddCircuitoCommand.Execute(null);

        vm.NuevoArtefactoNombre = "Extractor de baño";
        vm.AddArtefactoCommand.Execute(null);

        var artefacto = Assert.Single(vm.SelectedCircuito!.Artefactos);
        Assert.Equal("Otro", artefacto.Categoria);
        Assert.Contains("Extractor de baño", vm.ArtefactosCatalogo);
    }

    [Fact]
    public void AddArtefacto_LimpiaElFormularioDeCaptura()
    {
        var vm = CreateWithProject("csc-artefacto-limpia");
        vm.AddCircuitoCommand.Execute(null);

        vm.NuevoArtefactoNombre = "Sensor de movimiento";
        vm.NuevoArtefactoCantidad = 2;
        vm.AddArtefactoCommand.Execute(null);

        Assert.Equal("", vm.NuevoArtefactoNombre);
        Assert.Equal(1m, vm.NuevoArtefactoCantidad);
    }

    [Fact]
    public void RemoveArtefacto_LoQuitaDeLaListaDelCircuito()
    {
        var vm = CreateWithProject("csc-artefacto-quitar");
        vm.AddCircuitoCommand.Execute(null);
        vm.NuevoArtefactoNombre = "ENCH S10";
        vm.AddArtefactoCommand.Execute(null);
        var artefacto = vm.SelectedCircuito!.Artefactos[0];

        vm.RemoveArtefactoCommand.Execute(artefacto);

        Assert.Empty(vm.SelectedCircuito.Artefactos);
    }

    [Fact]
    public void TipoRecorrido_PorDefecto_EsTuberia()
    {
        var vm = CreateWithProject("csc-recorrido-default");
        vm.AddCircuitoCommand.Execute(null);

        Assert.True(vm.SelectedCircuito!.EsPorTuberia);
        Assert.False(vm.SelectedCircuito.EsPorBandeja);
    }

    [Fact]
    public void TipoRecorrido_CambiadoABandeja_ActualizaFlags()
    {
        var vm = CreateWithProject("csc-recorrido-bandeja");
        vm.AddCircuitoCommand.Execute(null);

        vm.SelectedCircuito!.TipoRecorrido = "Bandeja";

        Assert.False(vm.SelectedCircuito.EsPorTuberia);
        Assert.True(vm.SelectedCircuito.EsPorBandeja);
    }

    // Regresión: el contador "X / Y circuitos" del panel de tableros (CircuitosActivos)
    // debe reflejar en vivo los circuitos agregados, quitados o con Estado cambiado —
    // antes no se notificaba y quedaba desactualizado en la UI.
    [Fact]
    public void CircuitosActivos_SeActualizaAlAgregarCircuito()
    {
        var vm = CreateWithProject("csc-contador-agregar");
        var cuadro = vm.Cuadros[0];
        var cambios = 0;
        cuadro.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(cuadro.CircuitosActivos)) cambios++; };

        vm.AddCircuitoCommand.Execute(null);

        Assert.Equal(1, cuadro.CircuitosActivos);
        Assert.True(cambios > 0);
    }

    [Fact]
    public void CircuitosActivos_SeActualizaAlQuitarCircuito()
    {
        var vm = CreateWithProject("csc-contador-quitar");
        vm.AddCircuitoCommand.Execute(null);
        var cuadro = vm.Cuadros[0];
        Assert.Equal(1, cuadro.CircuitosActivos);

        vm.RemoveCircuitoCommand.Execute(null);

        Assert.Equal(0, cuadro.CircuitosActivos);
    }

    [Fact]
    public void CircuitosActivos_SeActualizaAlCambiarEstadoDeUnCircuito()
    {
        var vm = CreateWithProject("csc-contador-estado");
        vm.AddCircuitoCommand.Execute(null);
        var cuadro = vm.Cuadros[0];
        Assert.Equal(1, cuadro.CircuitosActivos);

        vm.SelectedCircuito!.Estado = "Reserva equipada";

        Assert.Equal(0, cuadro.CircuitosActivos);
    }

    [Fact]
    public void CircuitosActivos_NoCuentaCircuitosInactivos()
    {
        var vm = CreateWithProject("csc-contador-mixto");
        vm.AddCircuitoCommand.Execute(null);
        vm.SelectedCircuito!.Estado = "Reserva equipada";
        vm.AddCircuitoCommand.Execute(null);

        Assert.Equal(1, vm.Cuadros[0].CircuitosActivos);
    }

    [Fact]
    public void AddArtefacto_ConMismoNombreDosVeces_NoDuplicaEntradaEnCatalogo()
    {
        var vm = CreateWithProject("csc-catalogo-no-duplica");
        vm.AddCircuitoCommand.Execute(null);

        vm.NuevoArtefactoNombre = "Extractor de baño";
        vm.AddArtefactoCommand.Execute(null);
        vm.NuevoArtefactoNombre = "Extractor de baño";
        vm.AddArtefactoCommand.Execute(null);

        Assert.Single(vm.ArtefactosCatalogo, n => n == "Extractor de baño");
        Assert.Equal(2, vm.SelectedCircuito!.Artefactos.Count);
    }

    [Fact]
    public void AddArtefacto_NombreConDistintasMayusculas_CoincideConCatalogoExistente()
    {
        var vm = CreateWithProject("csc-catalogo-case-insensitive");
        vm.AddCircuitoCommand.Execute(null);

        vm.NuevoArtefactoNombre = "int 9/12";
        vm.AddArtefactoCommand.Execute(null);

        var artefacto = Assert.Single(vm.SelectedCircuito!.Artefactos);
        Assert.Equal("Interruptor", artefacto.Categoria);
    }

    [Fact]
    public void RemoveArtefacto_ConVariosDelMismoNombre_QuitaSoloUnaInstancia()
    {
        var vm = CreateWithProject("csc-artefacto-quitar-una-instancia");
        vm.AddCircuitoCommand.Execute(null);
        vm.NuevoArtefactoNombre = "ENCH S10";
        vm.AddArtefactoCommand.Execute(null);
        vm.NuevoArtefactoNombre = "ENCH S10";
        vm.AddArtefactoCommand.Execute(null);
        var primero = vm.SelectedCircuito!.Artefactos[0];

        vm.RemoveArtefactoCommand.Execute(primero);

        Assert.Single(vm.SelectedCircuito.Artefactos);
    }

    [Fact]
    public void AddCircuito_NumeroSiguienteConsideraElMaximoAunTrasEliminarUno()
    {
        var vm = CreateWithProject("csc-numero-tras-eliminar");
        vm.AddCircuitoCommand.Execute(null);
        vm.AddCircuitoCommand.Execute(null);
        vm.AddCircuitoCommand.Execute(null);
        vm.RemoveCircuitoCommand.Execute(null);

        vm.AddCircuitoCommand.Execute(null);

        Assert.Equal(3, vm.SelectedCircuito!.Numero);
    }

    [Fact]
    public void RemoveCuadro_CuandoEsElUltimo_DejaListaDeCircuitosVacia()
    {
        var vm = CreateWithProject("csc-remove-ultimo-cuadro");

        vm.RemoveCuadroCommand.Execute(null);

        Assert.Null(vm.SelectedCuadro);
        Assert.Empty(vm.Circuitos);
    }

    [Fact]
    public void TiposConductorYSeccionesConductor_ExponenElCatalogoCompleto()
    {
        var vm = CreateWithProject("csc-catalogos-conductor");

        Assert.Contains("H07V-U", vm.TiposConductor);
        Assert.Contains("4mm2", vm.SeccionesConductor);
    }
}

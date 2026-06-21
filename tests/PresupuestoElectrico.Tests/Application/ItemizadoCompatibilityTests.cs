using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class ItemizadoCompatibilityTests
{
    [Fact]
    public void Save_and_reload_preserves_itemizado_order_and_fields()
    {
        var session = new BudgetProjectSession();
        session.NewProject("compat", "Tester");
        session.Itemizado.Add(new ItemizadoRow { Id = "1.0", Item = "1,0", Descripcion = "Capítulo", EsTitulo = true });
        session.Itemizado.Add(new ItemizadoRow { Id = "1.0.00001", Item = "1.1", Descripcion = "Partida A", Unidad = "UN", Cantidad = 2m });
        session.Itemizado.Add(new ItemizadoRow { Id = "1.0.00002", Item = "1.2", Descripcion = "Partida B", Unidad = "ML", Cantidad = 10.5m });

        string path = Path.Combine(Path.GetTempPath(), $"itemizado-compat-{Guid.NewGuid():N}.pepro");
        try
        {
            var services = new AppServicesBuilder().Build();
            var workspace = new ProjectWorkspaceService(session, services.ProjectRepository, services.Validation);
            workspace.SaveAsAsync(path).GetAwaiter().GetResult();

            var session2 = new BudgetProjectSession();
            var workspace2 = new ProjectWorkspaceService(session2, services.ProjectRepository, services.Validation);
            workspace2.OpenAsync(path).GetAwaiter().GetResult();

            Assert.Equal(3, session2.Itemizado.Count);
            Assert.Equal("1,0", session2.Itemizado[0].Item);
            Assert.Equal("Partida A", session2.Itemizado[1].Descripcion);
            Assert.Equal("ML", session2.Itemizado[2].Unidad);
            Assert.Equal(10.5m, session2.Itemizado[2].Cantidad);
        }
        finally
        {
            if (File.Exists(path))
            {
                try { File.Delete(path); }
                catch (IOException) { }
            }
        }
    }
}

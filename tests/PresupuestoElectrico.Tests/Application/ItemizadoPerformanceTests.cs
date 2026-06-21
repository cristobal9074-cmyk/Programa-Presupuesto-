using System.Diagnostics;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class ItemizadoPerformanceTests
{
    [Fact]
    public void BuildPageState_handles_three_thousand_rows_under_two_seconds()
    {
        var session = new BudgetProjectSession();
        session.NewProject("perf", "Tester");
        session.Itemizado.Add(new ItemizadoRow { Id = "1.0", Item = "1,0", Descripcion = "Capítulo", EsTitulo = true });

        for (int i = 1; i <= 3000; i++)
        {
            session.Itemizado.Add(new ItemizadoRow
            {
                Id = $"1.0.{i:00000}",
                Item = $"1.{i}",
                Descripcion = $"Partida {i}",
                Unidad = "UN",
                Cantidad = 1m
            });
        }

        var presenter = ItemizadoPresenterFactory.CreatePresenter(new AppServicesBuilder().Build(), session);
        var workspace = new ItemizadoWorkspaceService();
        var sw = Stopwatch.StartNew();
        var state = workspace.BuildPageState(presenter, session);
        sw.Stop();

        Assert.Equal(3001, state.Rows.Count);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"Tardó {sw.ElapsedMilliseconds} ms");
    }
}

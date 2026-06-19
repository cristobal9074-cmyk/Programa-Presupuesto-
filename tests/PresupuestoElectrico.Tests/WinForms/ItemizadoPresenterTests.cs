using System.Collections.Generic;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class ItemizadoPresenterTests
{
    private static ItemizadoPresenter CreatePresenter(BudgetProjectSession session)
        => new(
            AppServices.CreateDefault(),
            session,
            new ImportarItemizadoUseCase(),
            new PegarItemizadoUseCase());

    [Fact]
    public void CommitReplace_clears_cubicacion_and_qty_headers()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");
        session.Itemizado.Add(new ItemizadoRow { Id = "1.1", Item = "1.1", Descripcion = "Vieja" });
        session.Cubicacion.Add(new CubicacionRow { ItemId = "1.1", Codigo = "MAT" });
        session.QtyHeadersByItem["1.1"] = new[] { "A", "B", "C" };

        var presenter = CreatePresenter(session);
        presenter.CommitReplace(new[]
        {
            new ItemizadoRow { Id = "2.1", Item = "2.1", Descripcion = "Nueva" }
        });

        Assert.Single(session.Itemizado);
        Assert.Equal("Nueva", session.Itemizado[0].Descripcion);
        Assert.Empty(session.Cubicacion);
        Assert.Empty(session.QtyHeadersByItem);
    }

    [Fact]
    public void ValidateCubicacionNavigation_rejects_title_rows()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");
        session.Itemizado.Add(new ItemizadoRow { Id = "1.0", Item = "1", Descripcion = "Capítulo", EsTitulo = true });

        var presenter = CreatePresenter(session);
        Assert.NotNull(presenter.ValidateCubicacionNavigation("1.0"));
        Assert.Null(presenter.TryBuildCubicacionNavigation("1.0"));
    }

    [Fact]
    public void TryBuildImportPlanFromTable_returns_error_for_invalid_headers()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");
        var presenter = CreatePresenter(session);

        var (plan, error) = presenter.TryBuildImportPlanFromTable(new List<IReadOnlyList<string>>
        {
            new[] { "FOO", "BAR" }
        });

        Assert.Null(plan);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void BuildGridState_uses_partida_completion_service()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");
        session.Itemizado.Add(new ItemizadoRow { Id = "1.1", Item = "1.1", Descripcion = "Partida" });
        session.Cubicacion.Add(new CubicacionRow { ItemId = "1.1", Codigo = "X", Cantidad = 1m });

        var presenter = CreatePresenter(session);
        var state = presenter.BuildGridState();

        Assert.Single(state.Rows);
        Assert.Equal(1, state.Completion.TotalPartidas);
    }
}

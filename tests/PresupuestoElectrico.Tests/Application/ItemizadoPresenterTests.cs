using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class ItemizadoPresenterTests
{
    private static ItemizadoPresenter CreatePresenter(BudgetProjectSession session)
        => ItemizadoPresenterFactory.CreatePresenter(new AppServicesBuilder().Build(), session);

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

    [Fact]
    public void DuplicateAt_creates_copy_below_source()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");
        session.Itemizado.Add(new ItemizadoRow { Id = "1.0", Item = "1,0", Descripcion = "Cap", EsTitulo = true });
        session.Itemizado.Add(new ItemizadoRow { Id = "1.0.00001", Item = "1.1", Descripcion = "Partida", Unidad = "UN", Cantidad = 2m });

        var presenter = CreatePresenter(session);
        var result = presenter.DuplicateAt(1);

        Assert.Equal(3, session.Itemizado.Count);
        Assert.Equal(2, result.SelectedIndex);
        Assert.Contains("(copia)", session.Itemizado[2].Descripcion);
    }
}

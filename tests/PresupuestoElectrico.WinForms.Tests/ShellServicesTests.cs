using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Composition;

public sealed class ShellServicesTests
{
    [Fact]
    public void From_maps_project_and_budget_services()
    {
        var customRepo = new ProjectRepository();
        var services = new AppServicesBuilder().WithProjectRepository(customRepo).Build();
        var shell = ShellServices.From(services);

        Assert.Same(customRepo, shell.Project.Repository);
        Assert.Same(services.BudgetCalculation, shell.Budget.Calculation);
        Assert.Same(services.Itemizado, shell.Itemizado.Itemizado);
    }

    [Fact]
    public void Presenter_services_share_instances_with_shell()
    {
        var services = new AppServicesBuilder().Build();
        var shell = ShellServices.From(services);
        var budget = BudgetPresenterServices.From(services);
        var dashboard = DashboardPresenterServiceFactory.From(services);

        Assert.Same(shell.Budget.Calculation, budget.BudgetCalculation);
        Assert.Same(shell.FinalReview.FinalReview, dashboard.FinalReview);
    }
}

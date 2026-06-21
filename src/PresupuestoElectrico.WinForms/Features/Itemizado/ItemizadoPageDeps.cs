namespace PresupuestoElectrico;

public sealed record ItemizadoPageDeps(
    BudgetProjectSession Session,
    ItemizadoPageServices Services,
    ItemizadoPresenter Presenter,
    IAppNavigationService Navigation,
    IItemizadoPageHost Host);

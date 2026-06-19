namespace PresupuestoElectrico;

public sealed record PreferenciasPageDeps(
    UserPreferencesController Preferences,
    BudgetProjectSession Session,
    IAppNavigationService Navigation,
    IPreferenciasPageHost Host);

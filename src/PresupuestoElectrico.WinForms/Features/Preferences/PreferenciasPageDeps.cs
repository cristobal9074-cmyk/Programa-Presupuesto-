namespace PresupuestoElectrico;

public sealed record PreferenciasPageDeps(
    UserPreferencesController Preferences,
    BudgetProjectSession Session,
    IPreferenciasPageHost Host);

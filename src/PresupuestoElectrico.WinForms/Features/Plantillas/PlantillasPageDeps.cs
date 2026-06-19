using System;

namespace PresupuestoElectrico;

public sealed record PlantillasPageDeps(
    BudgetProjectSession Session,
    AppServices Services,
    Action<string> OnTemplateChanged,
    IPlantillasPageHost Host);

using System;

namespace PresupuestoElectrico;

public sealed record PlantillasPageDeps(
    BudgetProjectSession Session,
    PlantillasPageServices Services,
    Action<string> OnTemplateChanged,
    IPlantillasPageHost Host);

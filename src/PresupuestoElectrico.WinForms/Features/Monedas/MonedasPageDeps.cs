using System;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed record MonedasPageDeps(
    BudgetProjectSession Session,
    ICurrencyConversionService CurrencyConversion,
    Func<CostBreakdown> GetCostBreakdown,
    Func<bool, Task> FetchIndicatorsAsync,
    IMonedasPageHost Host);

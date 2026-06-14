namespace PresupuestoElectrico;

/// <summary>
/// Contexto base para reglas de precio. Permite crear reglas futuras sin poner lógica en MainForm.
/// </summary>
public sealed record PricingRuleContext(
    ProjectInfoRow Project,
    IReadOnlyList<ItemizadoRow> Itemizado,
    IReadOnlyList<CubicacionRow> Cubicacion,
    IReadOnlyList<ApuRow> Apus,
    BudgetSettings Settings);

using System.Collections.Generic;

namespace PresupuestoElectrico;

public sealed class ApuPresenter
{
    private readonly ApuPresenterServices services;
    private readonly BudgetProjectSession? session;

    public ApuPresenter(ApuPresenterServices services) : this(services, null)
    {
    }

    public ApuPresenter(ApuPresenterServices services, BudgetProjectSession? session)
    {
        this.services = services;
        this.session = session;
    }

    public ApuRow CreateFromItem(ItemizadoRow item) => services.Apu.CrearDesdeItem(item);
    public IReadOnlyList<string> Validate(ApuRow apu) => services.Apu.Validar(apu);

    public ApuRow CreateAndAttach(ItemizadoRow item)
    {
        var apu = CreateFromItem(item);
        session?.Apus.Add(apu);
        session?.MarkDirty("apu");
        return apu;
    }

    public CostBreakdown CalculateWithBudgetEngine(ProjectFileData data)
    {
        data ??= new ProjectFileData();
        return services.BudgetCalculation.CalculateBudget(
            data.Cubicacion,
            BudgetSettings.FromProject(data.Proyecto),
            data.Apus,
            data.Itemizado,
            data.OrdenesCambio);
    }
}

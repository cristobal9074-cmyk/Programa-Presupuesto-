namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowAnalisisPro()
    {
        ClearWorkspaceControls();

        var fullCost = GetFullCostBreakdown();
        var vm = BuildProyectoViewModel();
        var page = new AnalisisProPage(
            fullCost,
            vm.LineasCubicadas,
            gastosGeneralesPct,
            utilidadPct,
            Cubicacion,
            Itemizado,
            GetMaterialCategoryTotals(),
            GetSCurveData(),
            GetMaterialTotals(),
            FormatMoneyFromUf,
            FormatMoneyFromUfCompact,
            services.BudgetCalculation);
        page.Dock = DockStyle.Fill;
        workspace.Controls.Add(page);
    }
}

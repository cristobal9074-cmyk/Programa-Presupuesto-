namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private BudgetStatusHistoryService budgetStatusHistory = null!;

    private void InitializeBudgetStatusHistory() => budgetStatusHistory = new BudgetStatusHistoryService(this);

    private void EnsureBudgetStatusHistoryInitialized() => budgetStatusHistory.EnsureBudgetStatusHistoryInitialized();

    private void ChangeBudgetStatusWithDialog(string requestedStatus) => budgetStatusHistory.ChangeBudgetStatusWithDialog(requestedStatus);

    private void ShowBudgetStatusHistoryDialog() => budgetStatusHistory.ShowBudgetStatusHistoryDialog();
}

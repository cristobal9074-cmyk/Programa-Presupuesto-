namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private WorkflowUiService workflowUi = null!;

    private void InitializeWorkflowUi() => workflowUi = new WorkflowUiService(this);
}

using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private WorkflowUiService workflowUi = null!;

    private void InitializeWorkflowUi() => workflowUi = new WorkflowUiService(this);

    private Control BuildPersistentAlertPanel(FinalReviewSummary summary, IEnumerable<BudgetInconsistencia>? motorErrors = null)
        => workflowUi.BuildPersistentAlertPanel(summary, motorErrors);
}

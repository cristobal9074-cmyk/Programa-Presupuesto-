using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class DashboardPageServices : IDashboardServices
{
    private readonly BudgetProjectSession session;
    private readonly DashboardPresenter presenter;
    private readonly WorkflowUiService workflowUi;
    private readonly FinalReviewNavigationService finalReviewNavigation;

    public DashboardPageServices(
        BudgetProjectSession session,
        DashboardPresenter presenter,
        WorkflowUiService workflowUi,
        FinalReviewNavigationService finalReviewNavigation)
    {
        this.session = session;
        this.presenter = presenter;
        this.workflowUi = workflowUi;
        this.finalReviewNavigation = finalReviewNavigation;
    }

    public DashboardPageState BuildPageState()
        => presenter.BuildPageState(session.Data, session.IsDirty, session.StateVersion);

    public Control BuildAlertPanel(FinalReviewSummary review, IEnumerable<BudgetInconsistencia>? inconsistencias)
        => workflowUi.BuildPersistentAlertPanel(review, inconsistencias);

    public void CorrectIssue(FinalReviewIssue issue)
        => finalReviewNavigation.CorrectFinalReviewIssue(issue);
}

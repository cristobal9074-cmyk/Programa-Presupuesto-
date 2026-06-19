using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class MainFormDashboardServices : IDashboardServices
{
    private readonly BudgetProjectSession session;
    private readonly DashboardPresenter presenter;
    private readonly System.Func<FinalReviewSummary, System.Collections.Generic.IEnumerable<BudgetInconsistencia>?, Control> buildAlertPanel;
    private readonly System.Action<string, IReadOnlyList<decimal>, Color> showMetricHistory;
    private readonly System.Action<FinalReviewIssue> correctIssue;

    public MainFormDashboardServices(
        BudgetProjectSession session,
        DashboardPresenter presenter,
        System.Func<FinalReviewSummary, System.Collections.Generic.IEnumerable<BudgetInconsistencia>?, Control> buildAlertPanel,
        System.Action<string, IReadOnlyList<decimal>, Color> showMetricHistory,
        System.Action<FinalReviewIssue> correctIssue)
    {
        this.session = session;
        this.presenter = presenter;
        this.buildAlertPanel = buildAlertPanel;
        this.showMetricHistory = showMetricHistory;
        this.correctIssue = correctIssue;
    }

    public DashboardPageState BuildPageState()
        => presenter.BuildPageState(session.Data, session.IsDirty, session.StateVersion);

    public Control BuildAlertPanel(FinalReviewSummary review, System.Collections.Generic.IEnumerable<BudgetInconsistencia>? inconsistencias)
        => buildAlertPanel(review, inconsistencias);

    public void ShowMetricHistory(string title, IReadOnlyList<decimal> values, Color accent)
        => showMetricHistory(title, values, accent);

    public void CorrectIssue(FinalReviewIssue issue)
        => correctIssue(issue);
}

using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class MainFormDashboardServices : IDashboardServices
{
    private readonly IShellHost host;
    private readonly DashboardPresenter presenter;
    private readonly System.Func<FinalReviewSummary, System.Collections.Generic.IEnumerable<BudgetInconsistencia>?, Control> buildAlertPanel;
    private readonly System.Func<Control> buildVarianceCard;
    private readonly System.Action<string, IReadOnlyList<decimal>, Color> showMetricHistory;
    private readonly System.Action<FinalReviewIssue> correctIssue;

    public MainFormDashboardServices(
        IShellHost host,
        DashboardPresenter presenter,
        System.Func<FinalReviewSummary, System.Collections.Generic.IEnumerable<BudgetInconsistencia>?, Control> buildAlertPanel,
        System.Func<Control> buildVarianceCard,
        System.Action<string, IReadOnlyList<decimal>, Color> showMetricHistory,
        System.Action<FinalReviewIssue> correctIssue)
    {
        this.host = host;
        this.presenter = presenter;
        this.buildAlertPanel = buildAlertPanel;
        this.buildVarianceCard = buildVarianceCard;
        this.showMetricHistory = showMetricHistory;
        this.correctIssue = correctIssue;
    }

    public DashboardPageState BuildPageState()
        => presenter.BuildPageState(host.ProjectSession.Data, host.ProjectSession.IsDirty, host.ProjectSession.StateVersion);

    public Control BuildAlertPanel(FinalReviewSummary review, System.Collections.Generic.IEnumerable<BudgetInconsistencia>? inconsistencias)
        => buildAlertPanel(review, inconsistencias);

    public Control BuildVarianceCard()
        => buildVarianceCard();

    public void ShowMetricHistory(string title, IReadOnlyList<decimal> values, Color accent)
        => showMetricHistory(title, values, accent);

    public void CorrectIssue(FinalReviewIssue issue)
        => correctIssue(issue);
}

using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IDashboardServices
{
    DashboardPageState BuildPageState();
    Control BuildAlertPanel(FinalReviewSummary review, IEnumerable<BudgetInconsistencia>? inconsistencias);
    Control BuildVarianceCard();
    void ShowMetricHistory(string title, IReadOnlyList<decimal> values, Color accent);
    void CorrectIssue(FinalReviewIssue issue);
}

using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IDashboardServices
{
    DashboardPageState BuildPageState();
    Control BuildAlertPanel(FinalReviewSummary review, IEnumerable<BudgetInconsistencia>? inconsistencias);
    void CorrectIssue(FinalReviewIssue issue);
}

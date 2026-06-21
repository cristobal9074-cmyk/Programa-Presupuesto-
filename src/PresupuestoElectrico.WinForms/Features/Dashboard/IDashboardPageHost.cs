using System;

namespace PresupuestoElectrico;

public interface IDashboardPageHost
{
    void ReportError(Exception ex, string context, bool showUser = true);
    void NavigateTo(NavigationPage page);
}

using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IRevisionPageHost
{
    Form OwnerForm { get; }
    void PushUndoPoint(string description);
    void SetStatus(string text);
    void Navigate(NavigationPage page);
    void ReportError(Exception ex, string context, bool showUser = true);
}

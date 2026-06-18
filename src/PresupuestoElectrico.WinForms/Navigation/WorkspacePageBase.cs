using System.Windows.Forms;

namespace PresupuestoElectrico;

public abstract class WorkspacePageBase : UserControl, IWorkspacePage
{
    public abstract NavigationPage Page { get; }

    public Control View => this;

    public virtual void OnNavigatedTo()
    {
    }

    public virtual void OnNavigatedFrom()
    {
    }
}

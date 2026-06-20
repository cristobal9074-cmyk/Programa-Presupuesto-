using System.Windows.Forms;

namespace PresupuestoElectrico;

internal interface IProjectHubShell
{
    Form ShellForm { get; }
    MainForm.ShellPresentationAccessor ShellPresentation { get; }
    MainForm.ShellNavigationAccessor ShellNavigation { get; }
    MainForm.ShellLayoutAccessor ShellLayout { get; }
    MainForm.ShellOperationsAccessor ShellOps { get; }
    MainForm.ShellPersistenceAccessor ShellPersistence { get; }
    MainForm.ShellProjectStateAccessor ShellState { get; }
}

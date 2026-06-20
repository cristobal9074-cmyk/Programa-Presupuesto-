using System.Windows.Forms;

namespace PresupuestoElectrico;

internal interface IProjectLifecycleShell
{
    Form ShellForm { get; }
    UserPreferences Preferences { get; }
    GlobalSearchService ShellGlobalSearch { get; }

    MainForm.ShellPresentationAccessor ShellPresentation { get; }
    MainForm.ShellNavigationAccessor ShellNavigation { get; }
    MainForm.ShellLayoutAccessor ShellLayout { get; }
    MainForm.ShellOperationsAccessor ShellOps { get; }
    MainForm.ShellPersistenceAccessor ShellPersistence { get; }
    MainForm.ShellProjectStateAccessor ShellState { get; }
}

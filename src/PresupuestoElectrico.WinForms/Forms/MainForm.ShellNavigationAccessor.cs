using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    internal ShellNavigationAccessor ShellNavigation { get; }

    internal sealed class ShellNavigationAccessor
    {
        private readonly MainForm _form;

        internal ShellNavigationAccessor(MainForm form) => _form = form;

        internal void Navigate(NavigationPage page) => _form.Navigate(page);
        internal void Navigate(string page) => _form.Navigate(page);
        internal void NavigationNavigateTo(NavigationPage target) => _form.navigationPresenter.NavigateTo(target);
        internal void NavigationNavigateTo(string target) => _form.navigationPresenter.NavigateTo(target);
        internal void NavigateAfterProjectLoad() => _form.NavigateAfterProjectLoad();
        internal void ClearWorkspaceControls() => _form.ClearWorkspaceControls();
        internal void RenderPage(NavigationPage page)
        {
            if (!_form.TryRenderWorkspacePage(page))
                throw new InvalidOperationException($"No hay página workspace registrada para {page}.");
        }
        internal void BuildPageHeader() => _form.BuildPageHeader();
        internal void BuildSidebar() => _form.BuildSidebar();
        internal void BuildShell() => _form.BuildShell();
        internal void UpdateSidebarSelection() => _form.UpdateSidebarSelection();
        internal void CancelDashboardLoad() => _form.dashboardLoadCts?.Cancel();
        internal void CloseNotificationsFlyout(bool animated) => _form.CloseNotificationsFlyout(animated);
        internal Bitmap? CaptureWorkspaceTransitionSnapshot() => _form.CaptureWorkspaceTransitionSnapshot();
        internal void StartWorkspacePageFadeTransition(Bitmap? snapshot) => _form.StartWorkspacePageFadeTransition(snapshot);
        internal void ResetCubicacionPaging() => _form.cubicacionPage.ResetCubicacionPaging();
        internal void RebuildCurrentPageAfterHistory() => _form.RebuildCurrentPageAfterHistory();

        internal void EnsureProjectWorkspaceShell()
        {
            if (_form.main == null || _form.main.IsDisposed || _form.workspace == null || _form.workspace.IsDisposed
                || _form.sidebar == null || _form.sidebar.IsDisposed)
                _form.BuildShell();
        }

        internal string PageTitle(NavigationPage page) => NavigationService.Title(page);
        internal string PageTitle(string page)
            => NavigationService.TryFromKey(page, out NavigationPage target)
                ? NavigationService.Title(target)
                : page;
        internal void ShowGlobalCommandPalette() => _form.ShowGlobalCommandPalette();
        internal void ShowSecondaryToolsMenu() => _form.ShowSecondaryToolsMenu();
        internal bool HandleProfessionalGlobalShortcuts(KeyEventArgs e) => _form.HandleProfessionalGlobalShortcuts(e);
        internal bool HandleCubicacionItemNavigationShortcut(KeyEventArgs e)
            => _form.cubicacionPage.HandleCubicacionItemNavigationShortcut(e);
        internal void ToggleActiveGridFullScreen() => _form.ToggleActiveGridFullScreen();
        internal CubicacionWorkspacePage CubicacionPage => _form.cubicacionPage;
    }
}

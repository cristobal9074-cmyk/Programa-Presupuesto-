using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class PageNavigator
{
    private readonly Func<Panel> _workspaceProvider;
    private readonly IWorkspacePageFactory _pageFactory;
    private IWorkspacePage? _activePage;

    public event EventHandler<NavigationPage>? PageChanged;

    public IWorkspacePage? ActivePage => _activePage;

    public PageNavigator(Func<Panel> workspaceProvider, IWorkspacePageFactory pageFactory)
    {
        _workspaceProvider = workspaceProvider ?? throw new ArgumentNullException(nameof(workspaceProvider));
        _pageFactory = pageFactory ?? throw new ArgumentNullException(nameof(pageFactory));
    }

    public void Navigate(NavigationPage target, NavigationContext? context = null)
    {
        Panel workspace = GetWorkspace();

        if (_activePage?.Page == target)
        {
            AttachView(workspace, _activePage.View);
            if (_activePage is INavigationAware aware)
            {
                aware.OnNavigatedTo(context);
            }
            _activePage.OnNavigatedTo();
            return;
        }

        var previous = _activePage;
        previous?.OnNavigatedFrom();

        var nextPage = _pageFactory.Create(target);
        AttachView(workspace, nextPage.View);

        previous?.Dispose();
        _activePage = nextPage;
        if (_activePage is INavigationAware nextAware)
        {
            nextAware.OnNavigatedTo(context);
        }
        _activePage.OnNavigatedTo();

        PageChanged?.Invoke(this, target);
    }

    public void DisposeCurrentPage()
    {
        if (_activePage != null)
        {
            _activePage.OnNavigatedFrom();
            _activePage.View.Hide();
            _activePage.Dispose();
            _activePage = null;
        }
    }

    public void ReleaseWorkspaceReference()
    {
        _activePage = null;
    }

    public void Clear()
    {
        DisposeCurrentPage();
        GetWorkspace().Controls.Clear();
    }

    private Panel GetWorkspace()
    {
        var workspace = _workspaceProvider();
        if (workspace == null || workspace.IsDisposed)
            throw new InvalidOperationException("El panel workspace no está disponible.");
        return workspace;
    }

    private static void AttachView(Panel workspace, Control view)
    {
        view.Dock = DockStyle.Fill;
        view.Visible = true;

        if (view.Parent != workspace)
        {
            workspace.Controls.Clear();
            workspace.Controls.Add(view);
        }

        view.BringToFront();
        workspace.Visible = true;
    }
}

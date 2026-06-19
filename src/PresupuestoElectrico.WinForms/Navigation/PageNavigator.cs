using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class PageNavigator
{
    private readonly Panel _workspace;
    private readonly IWorkspacePageFactory _pageFactory;
    private IWorkspacePage? _activePage;

    public event EventHandler<NavigationPage>? PageChanged;

    public IWorkspacePage? ActivePage => _activePage;

    public PageNavigator(Panel workspace, IWorkspacePageFactory pageFactory)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _pageFactory = pageFactory ?? throw new ArgumentNullException(nameof(pageFactory));
    }

    public void Navigate(NavigationPage target)
    {
        if (_activePage?.Page == target)
        {
            _activePage.OnNavigatedTo();
            return;
        }

        var previous = _activePage;
        previous?.OnNavigatedFrom();

        var nextPage = _pageFactory.Create(target);

        nextPage.View.Dock = DockStyle.Fill;
        nextPage.View.Show();

        _workspace.Controls.Clear();
        _workspace.Controls.Add(nextPage.View);

        previous?.Dispose();
        _activePage = nextPage;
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

    public void Clear()
    {
        DisposeCurrentPage();
        _workspace.Controls.Clear();
    }
}

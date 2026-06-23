using System.Collections.Generic;
using System.Windows.Forms;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class WorkspaceNavigationCoordinatorTests
{
    [Fact]
    public void Coordinator_Pasa_ContextoTipado_A_LaPaginaActiva()
    {
        var page = new ContextAwareWorkspacePage();
        var factory = new SinglePageFactory(page);
        var navigator = new PageNavigator(() => new Panel(), factory);
        var navigation = new AppNavigationService();

        using var coordinator = new WorkspaceNavigationCoordinator(navigation, navigator);

        var context = new CubicacionNavigationContext("2.1.14");
        navigation.NavigateTo(AppRoute.Cubicacion, context, addToHistory: false);

        Assert.Equal(context, page.ReceivedContext);
        Assert.Equal(1, page.OnNavigatedToCount);
        Assert.Equal(NavigationPage.Cubicacion, page.Page);
    }

    private sealed class ContextAwareWorkspacePage : IWorkspacePage, INavigationAware
    {
        private readonly Control _view = new Panel();

        public NavigationContext? ReceivedContext { get; private set; }
        public int OnNavigatedToCount { get; private set; }
        public NavigationPage Page => NavigationPage.Cubicacion;
        public Control View => _view;

        public void OnNavigatedTo()
        {
            OnNavigatedToCount++;
        }

        public void OnNavigatedFrom()
        {
        }

        void INavigationAware.OnNavigatedTo(NavigationContext? context)
        {
            ReceivedContext = context;
        }

        public void Dispose()
        {
            _view.Dispose();
        }
    }

    private sealed class SinglePageFactory : IWorkspacePageFactory
    {
        private readonly IWorkspacePage _page;

        public SinglePageFactory(IWorkspacePage page) => _page = page;

        public void Register(NavigationPage page, Func<IWorkspacePage> factory)
        {
        }

        public bool IsRegistered(NavigationPage page) => page == _page.Page;

        public IWorkspacePage Create(NavigationPage page)
        {
            if (!IsRegistered(page))
            {
                throw new KeyNotFoundException(page.ToString());
            }

            return _page;
        }
    }
}

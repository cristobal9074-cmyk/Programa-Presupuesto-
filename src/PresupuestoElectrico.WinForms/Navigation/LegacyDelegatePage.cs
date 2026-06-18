using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

[Obsolete("Eliminar después de migrar todas las páginas a IWorkspacePage")]
public sealed class LegacyDelegatePage : IWorkspacePage
{
    private readonly Action _showMethod;

    public LegacyDelegatePage(NavigationPage page, Action showMethod)
    {
        Page = page;
        _showMethod = showMethod ?? throw new ArgumentNullException(nameof(showMethod));
    }

    public NavigationPage Page { get; }

    public Control View { get; } = new Panel();

    public void OnNavigatedTo()
    {
        _showMethod();
    }

    public void OnNavigatedFrom()
    {
    }

    public void Dispose()
    {
    }
}

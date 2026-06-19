using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class InicioWorkspacePage : WorkspacePageBase
{
    private readonly Action<Control> _populateProjectCenter;

    public override NavigationPage Page => NavigationPage.Inicio;

    public InicioWorkspacePage(Action<Control> populateProjectCenter)
    {
        _populateProjectCenter = populateProjectCenter ?? throw new ArgumentNullException(nameof(populateProjectCenter));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
    }

    public override void OnNavigatedTo() => _populateProjectCenter(this);
}

using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class PreferenciasWorkspacePage : WorkspacePageBase
{
    private readonly Action<Control> _showPreferences;

    public override NavigationPage Page => NavigationPage.Preferencias;

    public PreferenciasWorkspacePage(Action<Control> showPreferences)
    {
        _showPreferences = showPreferences ?? throw new ArgumentNullException(nameof(showPreferences));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
    }

    public override void OnNavigatedTo()
    {
        Controls.Clear();
        _showPreferences(this);
    }
}

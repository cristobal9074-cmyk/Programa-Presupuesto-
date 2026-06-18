using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class WorkspaceHost : Panel
{
    public WorkspaceHost()
    {
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
    }

    public void ShowPage(Control pageView)
    {
        if (pageView == null) throw new ArgumentNullException(nameof(pageView));

        Controls.Clear();
        pageView.Dock = DockStyle.Fill;
        Controls.Add(pageView);
    }

    public void ClearContent()
    {
        Controls.Clear();
    }
}

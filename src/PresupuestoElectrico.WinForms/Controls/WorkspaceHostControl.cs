using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class WorkspaceHostControl : Panel
{
    private Control? _currentPage;

    public WorkspaceHostControl()
    {
        Dock = DockStyle.Fill;
    }

    public void ShowPage(Control page)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (ReferenceEquals(_currentPage, page))
        {
            return;
        }

        SuspendLayout();
        try
        {
            if (_currentPage is not null)
            {
                Controls.Remove(_currentPage);
            }

            _currentPage = page;
            _currentPage.Dock = DockStyle.Fill;
            Controls.Add(_currentPage);
            _currentPage.BringToFront();
        }
        finally
        {
            ResumeLayout(performLayout: true);
        }
    }
}

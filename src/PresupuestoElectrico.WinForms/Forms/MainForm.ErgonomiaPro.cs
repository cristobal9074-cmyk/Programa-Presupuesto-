using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProfessionalErgonomicsService professionalErgonomics = null!;

    private void InitializeProfessionalErgonomics()
        => professionalErgonomics = new ProfessionalErgonomicsService(this);

    private bool HandleProfessionalGlobalShortcuts(KeyEventArgs e)
        => professionalErgonomics.HandleGlobalShortcuts(e);

    private void ToggleActiveGridFullScreen()
        => professionalErgonomics.ToggleActiveGridFullScreen();

    internal DataGridView ShellGridPartidas => gridPartidas;
    internal GlobalSearchService ShellGlobalSearch => globalSearch;
    internal AppToastHost? ShellToastHost => toastHost;
    internal void ShellDrawBottomLine(Control c, Graphics g) => DrawBottomLine(c, g);
}

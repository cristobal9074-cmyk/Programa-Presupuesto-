using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private Panel CleanCard(string title, string subtitle = "")
        => shellUi.CleanCard(title, subtitle);

    private Panel Card(string title, string subtitle = "")
        => shellUi.Card(title, subtitle);

    private DataGridView MakeGrid()
        => shellUi.MakeGrid();

    private DataGridView MakeCubicacionGrid(bool gray = false)
        => shellUi.MakeCubicacionGrid(gray);

    private int ScDpi(int px)
        => shellUi.ScDpi(px);

    private void UpdateGridEmptyState(
        DataGridView grid,
        string key,
        string title,
        string message,
        string ctaText = "",
        Action? ctaAction = null,
        bool forceVisible = false)
        => shellUi.UpdateGridEmptyState(grid, key, title, message, ctaText, ctaAction, forceVisible);

    private void AlignCubicacionGridLayout()
        => shellUi.AlignCubicacionGridLayout();
}

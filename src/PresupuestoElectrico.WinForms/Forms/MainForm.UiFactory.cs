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

    internal static Color BudgetSurface => BudgetUi.Surface;
    internal static Color BudgetCard => BudgetUi.Card;
    internal static Color BudgetCardSoft => BudgetUi.CardSoft;
    internal static Color BudgetLine => BudgetUi.Line;
    internal static Color BudgetInk => BudgetUi.Ink;
    internal static Color BudgetMuted => BudgetUi.Muted;
    internal static Color BudgetBlue => BudgetUi.Blue;

    private TableLayoutPanel BudgetPageShell(int rows, Padding? padding = null)
        => shellUi.BudgetPageShell(rows, padding);

    private Panel BudgetPanel(string title, string subtitle = "")
        => shellUi.BudgetPanel(title, subtitle);

    private Control BudgetPageHeader(string section, string title, string subtitle, params Button[] buttons)
        => shellUi.BudgetPageHeader(section, title, subtitle, buttons);

    private Control BudgetKpi(string title, string value, string subtitle, Color accent)
        => shellUi.BudgetKpi(title, value, subtitle, accent);

    private Control BudgetInfoPair(string label, string value)
        => shellUi.BudgetInfoPair(label, value);

    private Button BudgetQuickButton(string text, Action action, bool primary = false, int width = 128)
        => shellUi.BudgetQuickButton(text, action, primary, width);

    private void DrawBudgetPanel(Control control, Graphics graphics)
        => ShellUiService.DrawBudgetPanel(control, graphics);

    private void DrawBudgetSoftBox(Control control, Graphics graphics)
        => ShellUiService.DrawBudgetSoftBox(control, graphics);
}

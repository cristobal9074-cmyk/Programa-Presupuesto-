using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProfessionalErgonomicsService
{
    private readonly IProjectLifecycleShell _shell;

    private Panel? fullGridOverlay;
    private Control? fullGridControl;
    private Control? fullGridOriginalParent;
    private int fullGridOriginalIndex;
    private DockStyle fullGridOriginalDock;
    private AnchorStyles fullGridOriginalAnchor;
    private Rectangle fullGridOriginalBounds;

    internal ProfessionalErgonomicsService(IProjectLifecycleShell shell) => _shell = shell;

    internal bool HandleGlobalShortcuts(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            if (CloseProfessionalTransientUi())
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                return true;
            }
        }

        if (e.KeyCode == Keys.F11)
        {
            ToggleActiveGridFullScreen();
            e.SuppressKeyPress = true;
            e.Handled = true;
            return true;
        }

        if (e.Alt && !e.Control && !e.Shift)
        {
            NavigationPage? page = e.KeyCode switch
            {
                Keys.D1 or Keys.NumPad1 => NavigationPage.Proyecto,
                Keys.D2 or Keys.NumPad2 => NavigationPage.Itemizado,
                Keys.D3 or Keys.NumPad3 => NavigationPage.Cubicacion,
                Keys.D4 or Keys.NumPad4 => NavigationPage.HojaCosto,
                Keys.D5 or Keys.NumPad5 => NavigationPage.RevisionFinal,
                Keys.D6 or Keys.NumPad6 => NavigationPage.Exportar,
                Keys.D7 or Keys.NumPad7 => NavigationPage.Buscador,
                Keys.D8 or Keys.NumPad8 => NavigationPage.Plantillas,
                Keys.D9 or Keys.NumPad9 => NavigationPage.Dashboard,
                _ => null
            };

            if (page.HasValue)
            {
                _shell.ShellNavigation.Navigate(page.Value);
                _shell.ShellPresentation.ShowToast("Navegación rápida", $"Módulo abierto: {NavigationPageCatalog.Title(page.Value)}", ToastKind.Info, 1800);
                e.SuppressKeyPress = true;
                e.Handled = true;
                return true;
            }
        }

        if (e.Control && e.KeyCode == Keys.Tab && string.Equals(_shell.ShellState.CurrentPage, "Cubicacion", StringComparison.OrdinalIgnoreCase))
        {
            CycleCubicacionGridFocus(e.Shift ? -1 : 1);
            e.SuppressKeyPress = true;
            e.Handled = true;
            return true;
        }

        return false;
    }

    private bool CloseProfessionalTransientUi()
    {
        bool closed = false;

        if (fullGridOverlay != null && !fullGridOverlay.IsDisposed)
        {
            RestoreFullScreenGrid();
            closed = true;
        }

        var cubicacionPage = _shell.ShellNavigation.CubicacionPage;
        if (cubicacionPage.InlineMaterialSuggestVisible)
        {
            cubicacionPage.HideInlineMaterialSuggest();
            closed = true;
        }

        var globalSearch = _shell.ShellGlobalSearch;
        if (globalSearch.IsAlertsFlyoutVisible())
        {
            globalSearch.CloseNotificationsFlyout(animated: true);
            closed = true;
        }

        if (_shell.ShellLayout.ToastHost != null)
        {
            _shell.ShellPresentation.CloseAllToasts();
            closed = true;
        }

        return closed;
    }

    private static bool ContainsFocusSafe(Control? control) => control != null && !control.IsDisposed && control.ContainsFocus;

    private void CycleCubicacionGridFocus(int direction)
    {
        var cubicacionPage = _shell.ShellNavigation.CubicacionPage;
        var grids = new[] { cubicacionPage.GridFixed, cubicacionPage.GridPartidas }
            .Where(g => g != null && !g.IsDisposed && g.Visible && g.Rows.Count > 0 && g.Columns.Count > 0)
            .ToList();
        if (grids.Count == 0) return;

        int current = grids.FindIndex(g => ContainsFocusSafe(g));
        if (current < 0) current = 0;
        int next = (current + direction + grids.Count) % grids.Count;
        var target = grids[next];
        target.Focus();
        if (target.CurrentCell == null)
            target.CurrentCell = target.Rows[0].Cells[0];
        _shell.ShellPresentation.ShowToast("Foco de grilla", $"Ahora estás en: {target.Name}", ToastKind.Info, 1400);
    }

    internal void ToggleActiveGridFullScreen()
    {
        if (fullGridOverlay != null && !fullGridOverlay.IsDisposed)
        {
            RestoreFullScreenGrid();
            return;
        }

        var gridFixed = _shell.ShellNavigation.CubicacionPage.GridFixed;
        var activeGrid = _shell.ShellForm.ActiveControl as DataGridView
            ?? (gridFixed != null && !gridFixed.IsDisposed && ContainsFocusSafe(gridFixed) ? gridFixed : null);

        if (activeGrid == null || activeGrid.IsDisposed)
        {
            _shell.ShellPresentation.ShowToast("Modo pantalla completa", "Selecciona primero una grilla y presiona F11.", ToastKind.Warning);
            return;
        }

        fullGridControl = activeGrid;
        fullGridOriginalParent = activeGrid.Parent;
        if (fullGridOriginalParent == null) return;

        fullGridOriginalIndex = fullGridOriginalParent.Controls.GetChildIndex(activeGrid);
        fullGridOriginalDock = activeGrid.Dock;
        fullGridOriginalAnchor = activeGrid.Anchor;
        fullGridOriginalBounds = activeGrid.Bounds;

        fullGridOverlay = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(14),
            Name = "fullGridOverlay"
        };

        var top = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(12, 6, 8, 6)
        };
        top.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 0, top.Height - 1, top.Width, top.Height - 1);
        };
        var title = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Vista de grilla completa · F11 o Esc para volver",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        var close = _shell.ShellPresentation.ActionButton("Salir F11", AppTheme.Panel, AppTheme.Navy, 96);
        close.Dock = DockStyle.Right;
        close.Click += (_, _) => RestoreFullScreenGrid();
        top.Controls.Add(title);
        top.Controls.Add(close);

        fullGridOriginalParent.Controls.Remove(activeGrid);
        activeGrid.Dock = DockStyle.Fill;
        activeGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        fullGridOverlay.Controls.Add(activeGrid);
        fullGridOverlay.Controls.Add(top);
        _shell.ShellLayout.Workspace.Controls.Add(fullGridOverlay);
        fullGridOverlay.BringToFront();
        activeGrid.Focus();
        _shell.ShellPresentation.ShowToast("Grilla completa", "Más espacio para trabajar. Presiona F11 para volver.", ToastKind.Success, 2200);
    }

    private void RestoreFullScreenGrid()
    {
        try
        {
            if (fullGridControl == null || fullGridOriginalParent == null) return;
            var grid = fullGridControl;
            if (!grid.IsDisposed)
            {
                fullGridOverlay?.Controls.Remove(grid);
                grid.Dock = fullGridOriginalDock;
                grid.Anchor = fullGridOriginalAnchor;
                grid.Bounds = fullGridOriginalBounds;
                fullGridOriginalParent.Controls.Add(grid);
                fullGridOriginalParent.Controls.SetChildIndex(grid, Math.Min(fullGridOriginalIndex, fullGridOriginalParent.Controls.Count - 1));
                grid.Focus();
            }

            if (fullGridOverlay != null && !fullGridOverlay.IsDisposed)
            {
                _shell.ShellLayout.Workspace.Controls.Remove(fullGridOverlay);
                fullGridOverlay.Dispose();
            }
        }
        finally
        {
            fullGridOverlay = null;
            fullGridControl = null;
            fullGridOriginalParent = null;
        }
    }
}

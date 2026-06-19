using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class MainFormNavigationService
{
    private const int HeavyProjectRowThreshold = 1500;
    private const int VeryHeavyProjectRowThreshold = 3000;
    private const int NavigationSlowWarningMs = 180;

    private readonly MainForm _shell;

    internal MainFormNavigationService(MainForm shell) => _shell = shell;

    internal void Navigate(NavigationPage page) => Navigate(NavigationService.ToKey(page));

    internal void Navigate(string page)
    {
        string? previousBuscadorTab = _shell.ShellState.Session.PendingBuscadorTab;
        page = NormalizeNavigationRequest(page);
        _shell.ShellNavigation.CancelDashboardLoad();
        if (!NavigationService.TryFromKey(page, out NavigationPage targetPage))
        {
            Debug.WriteLine($"[Navigation] Ruta desconocida rechazada: '{page}'");
            return;
        }

        page = NavigationService.ToKey(targetPage);
        if (_shell.ShellState.InternalNavigation || _shell.ShellState.IsNavigatingPage) return;
        if (_shell.ShellState.CurrentPage == page && _shell.ShellLayout.WorkspaceControlCount > 0)
        {
            if (targetPage == NavigationPage.Buscador
                && !string.IsNullOrWhiteSpace(_shell.ShellState.Session.PendingBuscadorTab)
                && !string.Equals(previousBuscadorTab, _shell.ShellState.Session.PendingBuscadorTab, StringComparison.OrdinalIgnoreCase))
            {
                _shell.ShellNavigation.BuildPageHeader();
                _shell.ShellNavigation.ClearWorkspaceControls();
                _shell.ShellNavigation.RenderPage(NavigationPage.Buscador);
            }
            else if (targetPage == NavigationPage.Dashboard)
            {
                _shell.ShellNavigation.BuildPageHeader();
                _shell.ShellNavigation.ClearWorkspaceControls();
                _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);
            }

            UpdateSidebarSelection();
            return;
        }

        _shell.ShellState.IsNavigatingPage = true;

        Bitmap? transitionSnapshot = null;
        var navigationWatch = Stopwatch.StartNew();
        bool showSkeleton = ShouldShowNavigationSkeleton(targetPage);
        bool useTransition = ShouldUsePageTransition(targetPage);

        try
        {
            Cursor previousCursor = Cursor.Current ?? Cursors.Default;
            Cursor.Current = showSkeleton ? Cursors.WaitCursor : Cursors.Default;

            _shell.ShellLayout.SaveCurrentUiStateSafe();
            _shell.ShellNavigation.CubicacionPage.HideInlineMaterialSuggest();
            _shell.ShellNavigation.CloseNotificationsFlyout(animated: false);
            _shell.ShellNavigation.EnsureProjectWorkspaceShell();
            if (useTransition)
                transitionSnapshot = _shell.ShellNavigation.CaptureWorkspaceTransitionSnapshot();

            _shell.ShellLayout.BeginSmoothUpdate(_shell.ShellLayout.Main);
            _shell.ShellLayout.BeginSmoothUpdate(_shell.ShellLayout.Sidebar);
            _shell.ShellLayout.BeginSmoothUpdate(_shell.ShellLayout.Workspace);

            try
            {
                _shell.ShellNavigation.NavigationNavigateTo(page);
                UpdateSidebarSelection();
                _shell.ShellNavigation.BuildPageHeader();

                if (showSkeleton)
                {
                    ShowNavigationSkeleton(page);
                    _shell.ShellLayout.Workspace.Refresh();
                }

                _shell.ShellNavigation.ClearWorkspaceControls();
                _shell.ShellNavigation.RenderPage(targetPage);
                ApplyNavigationVisualPass(targetPage);
                _shell.ShellPresentation.UpdateAlertIndicators();
                if (useTransition)
                {
                    _shell.ShellNavigation.StartWorkspacePageFadeTransition(transitionSnapshot);
                    transitionSnapshot = null;
                }

                navigationWatch.Stop();
                TrackNavigationPerformance(targetPage, navigationWatch.ElapsedMilliseconds);
                _shell.ShellPresentation.UpdateModernStatusBar(
                    "Listo",
                    $"Módulo {_shell.ShellNavigation.PageTitle(page)} · Moneda {_shell.ShellOps.ProjectCurrencyLabel()}");
            }
            finally
            {
                _shell.ShellLayout.EndSmoothUpdate(_shell.ShellLayout.Workspace);
                _shell.ShellLayout.EndSmoothUpdate(_shell.ShellLayout.Sidebar);
                _shell.ShellLayout.EndSmoothUpdate(_shell.ShellLayout.Main);
                Cursor.Current = previousCursor;
            }
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, $"Cambio de pestaña a {page}", showUser: true);
        }
        finally
        {
            transitionSnapshot?.Dispose();
            _shell.ShellState.IsNavigatingPage = false;
        }
    }

    internal string NormalizeNavigationRequest(string? page)
    {
        string clean = string.IsNullOrWhiteSpace(page) ? "Dashboard" : page.Trim();

        if (clean.Equals("ListaCompra", StringComparison.OrdinalIgnoreCase))
        {
            _shell.ShellState.Session.PendingBuscadorTab = "Compra";
            return "Buscador";
        }

        if (clean.Equals("AuditoriaPrecios", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("AuditoríaPrecios", StringComparison.OrdinalIgnoreCase))
        {
            _shell.ShellState.Session.PendingBuscadorTab = "Auditoria";
            return "Buscador";
        }

        if (clean.Equals("Buscador", StringComparison.OrdinalIgnoreCase) ||
            clean.Equals("Materiales", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(_shell.ShellState.Session.PendingBuscadorTab))
                _shell.ShellState.Session.PendingBuscadorTab = "Catalogo";

            return "Buscador";
        }

        if (clean.Equals("Dashboard", StringComparison.OrdinalIgnoreCase))
            return "Dashboard";

        if (clean.Equals("Inicio", StringComparison.OrdinalIgnoreCase))
            return "Inicio";

        if (clean.Equals("Monedas", StringComparison.OrdinalIgnoreCase))
            return "Proyecto";

        return clean;
    }

    internal void ShowSecondaryToolsMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        void Add(string text, Action action)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        bool experimental = _shell._prefs?.ExperimentalFeaturesEnabled ?? false;

        Add("Centro de proyectos", () => Navigate("Inicio"));
        Add("Cubicación S.C.", () => Navigate("CubicacionSC"));
        Add("Plantillas de cubicación", () => Navigate("Plantillas"));
        menu.Items.Add(new ToolStripSeparator());
        Add("Configuración", () => Navigate("Preferencias"));

        if (experimental)
        {
            menu.Items.Add(new ToolStripSeparator());
            var expHeader = new ToolStripMenuItem("Funciones experimentales");
            expHeader.Enabled = false;
            expHeader.ForeColor = AppTheme.Muted;
            menu.Items.Add(expHeader);

            Add("  Resumen / Dashboard", () => Navigate("Dashboard"));
            Add("  Lista de compra", () => Navigate("ListaCompra"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripSeparator());
            Add("  Auditoría de precios", () => Navigate("AuditoriaPrecios"));
            Add("  Monedas (pantalla separada)", () => Navigate("Monedas"));
            menu.Items.Add(new ToolStripSeparator());
            Add("  Preferencias", () => Navigate("Preferencias"));
        }

        Point location;
        try
        {
            location = _shell.PointToClient(Cursor.Position);
        }
        catch
        {
            location = new Point(_shell.Width / 2, AppTheme.Metrics.TitleBarHeight + AppTheme.Metrics.PageHeaderHeight);
        }

        menu.Show(_shell, location);
    }

    private void ShowNavigationSkeleton(string page)
    {
        var workspace = _shell.ShellLayout.Workspace;
        if (workspace == null || workspace.IsDisposed) return;
        _shell.ShellNavigation.ClearWorkspaceControls();
        workspace.Controls.Add(new LoadingSkeletonPanel { Caption = $"Cargando {_shell.ShellNavigation.PageTitle(page)}" });
    }

    internal void UpdateSidebarSelection()
    {
        _shell.ShellLayout.AppNavigationBar?.SetActivePage(_shell.ShellState.CurrentPage);
    }

    private bool ShouldShowNavigationSkeleton(NavigationPage targetPage)
    {
        return false;

#pragma warning disable CS0162
        if (_shell._prefs.QuietNavigationLoading)
        {
            if (targetPage is not (NavigationPage.Cubicacion or NavigationPage.Buscador or NavigationPage.RevisionFinal or NavigationPage.Exportar))
                return false;
        }

        int rows = TotalProjectWorkloadRows();
        return targetPage switch
        {
            NavigationPage.Cubicacion => _shell.ShellState.Cubicacion.Count >= HeavyProjectRowThreshold,
            NavigationPage.Buscador => _shell.ShellState.MaterialesCount >= HeavyProjectRowThreshold,
            NavigationPage.RevisionFinal => rows >= HeavyProjectRowThreshold,
            NavigationPage.Exportar => rows >= VeryHeavyProjectRowThreshold,
            _ => false
        };
#pragma warning restore CS0162
    }

    private bool ShouldUsePageTransition(NavigationPage targetPage)
    {
        return false;

#pragma warning disable CS0162
        if (_shell._prefs.ReduceMotion) return false;
        var workspace = _shell.ShellLayout.Workspace;
        if (workspace == null || workspace.IsDisposed) return false;
        if (TotalProjectWorkloadRows() >= HeavyProjectRowThreshold) return false;
        if (targetPage is NavigationPage.Cubicacion or NavigationPage.Buscador) return false;
        return CountVisualControls(workspace, limit: 260) < 260;
#pragma warning restore CS0162
    }

    private void ApplyNavigationVisualPass(NavigationPage targetPage)
    {
        try
        {
            var workspace = _shell.ShellLayout.Workspace;
            if (workspace != null && !workspace.IsDisposed)
            {
                if (AppTheme.IsDarkMode && targetPage != NavigationPage.Cubicacion)
                    _shell.ShellPresentation.ApplyCurrentVisualTheme(workspace);
            }

            var header = _shell.ShellLayout.Header;
            if (header != null && !header.IsDisposed)
                _shell.ShellPresentation.ApplyCurrentVisualTheme(header);

            if (targetPage == NavigationPage.Cubicacion)
                _shell.ShellPresentation.ApplyCubicacionReadableLayout();
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Ajuste visual post navegación", showUser: false);
        }
    }

    private void TrackNavigationPerformance(NavigationPage targetPage, long elapsedMs)
    {
        if (elapsedMs < NavigationSlowWarningMs) return;

        ErrorReporter.Info(
            "Navegación",
            $"Página {NavigationService.ToKey(targetPage)} reconstruida en {elapsedMs:N0} ms. Filas: itemizado={_shell.ShellState.ItemizadoCount:N0}, cubicación={_shell.ShellState.Cubicacion.Count:N0}, materiales={_shell.ShellState.MaterialesCount:N0}, apu={_shell.ShellState.ApuCount:N0}."
        );
    }

    private int TotalProjectWorkloadRows()
    {
        return _shell.ShellState.ItemizadoCount
            + _shell.ShellState.Cubicacion.Count
            + _shell.ShellState.MaterialesCount
            + _shell.ShellState.ApuCount
            + _shell.ShellState.PlantillasCount;
    }

    private static int CountVisualControls(Control root, int limit)
    {
        if (root == null || root.IsDisposed) return 0;
        int count = 0;
        CountVisualControlsRecursive(root, limit, ref count);
        return count;
    }

    private static void CountVisualControlsRecursive(Control control, int limit, ref int count)
    {
        if (count >= limit) return;
        count++;
        foreach (Control child in control.Controls)
        {
            if (count >= limit) return;
            CountVisualControlsRecursive(child, limit, ref count);
        }
    }
}

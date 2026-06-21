using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ShellCompositionService
{
    private readonly IProjectLifecycleShell _shell;

    internal ShellCompositionService(IProjectLifecycleShell shell) => _shell = shell;

    internal void BuildShell()
    {
        _shell.ShellLayout.DisposeRootControls();

        var layout = new ShellLayoutBuilder().Build();
        _shell.ShellLayout.AssignMain(layout.Main);
        _shell.ShellLayout.AssignSidebar(layout.Sidebar);

        var titleBar = new AppTitleBar
        {
            Dock = DockStyle.Top,
            Height = AppTheme.Metrics.TitleBarHeight
        };
        titleBar.LogoControl = _shell.ShellLayout.BuildCorporateTitleBarLogoControl();
        titleBar.CloseClicked += (_, _) => _shell.ShellLayout.CloseForm();
        titleBar.MinimizeClicked += (_, _) => _shell.ShellLayout.WindowState = FormWindowState.Minimized;
        titleBar.MaximizeRestoreClicked += (_, _) => ToggleCustomWindowState();
        titleBar.SaveClicked += (_, _) => _shell.ShellOps.SaveProjectWithDialog(false);
        titleBar.UndoClicked += (_, _) => _shell.ShellOps.UndoLastAction();
        titleBar.RedoClicked += (_, _) => _shell.ShellOps.RedoLastAction();
        titleBar.ExportClicked += (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.Exportar);
        titleBar.MoreClicked += (_, _) => ShowTitleBarMoreMenu(titleBar);
        _shell.ShellLayout.AssignAppTitleBar(titleBar);

        _shell.ShellLayout.Controls.Add(layout.Body);
        _shell.ShellLayout.Controls.Add(titleBar);

        UpdateCustomTitleBarState();
        BuildSidebar();
        BuildMain();
    }

    internal void ToggleCustomWindowState()
    {
        ApplyCustomMaximizedBounds();
        _shell.ShellLayout.WindowState = _shell.ShellLayout.WindowState == FormWindowState.Maximized
            ? FormWindowState.Normal
            : FormWindowState.Maximized;

        UpdateCustomTitleBarState();
        _shell.ShellPresentation.SafeBeginInvoke(ApplyNativeRoundedCorners);
    }

    internal void ApplyCustomMaximizedBounds()
    {
        try
        {
            _shell.ShellLayout.MaximizedBounds = Screen.FromControl(_shell.ShellForm).WorkingArea;
        }
        catch
        {
            // Si Windows no entrega la pantalla activa, se usa el comportamiento normal de WinForms.
        }
    }

    internal void ApplyNativeRoundedCorners()
    {
        // Hist. FIX ACCESSVIOLATION:
        // Se desactiva dwmapi.dll. En algunos equipos/SDK el uso de DwmSetWindowAttribute
        // puede provocar System.AccessViolationException al abrir o redimensionar la ventana.
        // El diseño sigue siendo moderno porque los paneles internos conservan esquinas redondeadas.
    }

    private void ShowTitleBarMoreMenu(Control anchor)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Buscar / Ctrl+K", null, (_, _) => _shell.ShellNavigation.ShowGlobalCommandPalette());
        menu.Items.Add("Nuevo proyecto", null, (_, _) => _shell.ShellOps.StartNewProjectWizardFromCenter());
        menu.Items.Add("Abrir proyecto", null, (_, _) => _shell.ShellOps.LoadProjectWithDialog());
        menu.Items.Add("Proyectos recientes", null, (_, _) => _shell.ShellOps.ShowProjectSwitcherFlyout());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Configuración", null, (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.Preferencias));
        menu.Items.Add("Alertas", null, (_, _) => _shell.ShellPresentation.ShowAlertsPanel());
        menu.Show(anchor, new Point(anchor.Width - 96, anchor.Height));
    }

    internal void UpdateCustomTitleBarState()
    {
        var titleBar = _shell.ShellLayout.AppTitleBar;
        if (titleBar != null && !titleBar.IsDisposed)
        {
            bool useCustomChrome = _shell.ShellLayout.FormBorderStyle == FormBorderStyle.None;
            titleBar.UpdateChromeVisibility(useCustomChrome, useCustomChrome ? AppTheme.Metrics.TitleBarHeight : 0);
            titleBar.UpdateWindowState(_shell.ShellLayout.WindowState == FormWindowState.Maximized);

            string client = string.IsNullOrWhiteSpace(_shell.ShellState.CurrentClientName)
                ? "Cliente sin nombre"
                : _shell.ShellState.CurrentClientName.Trim();
            titleBar.ProjectText = $"{_shell.ShellOps.ProjectTitle()}  ·  {client}";
        }
    }

    internal void BuildSidebar()
    {
        var navHost = _shell.ShellLayout.Sidebar;
        navHost.SuspendLayout();
        navHost.Controls.Clear();
        navHost.BackColor = AppTheme.Panel;
        _shell.ShellPresentation.InstallConnectivityStatusUpdates();

        if (navHost.Dock == DockStyle.Top)
        {
            BuildNavigationBar();
            _shell.ShellNavigation.UpdateSidebarSelection();
            _shell.ShellPresentation.UpdateAlertIndicators();
            navHost.ResumeLayout(true);
        }
    }

    internal void BuildNavigationBar()
    {
        var navHost = _shell.ShellLayout.Sidebar;
        navHost.BackColor = AppTheme.Panel;
        navHost.Height = AppNavigationBar.TotalHeight;

        var navBar = new AppNavigationBar();
        navBar.NavigationRequested += (_, page) =>
        {
            if (NavigationPageCatalog.TryFromKey(page, out NavigationPage target))
            {
                _shell.ShellNavigation.Navigate(target);
            }
        };
        navBar.SaveRequested += (_, _) => _shell.ShellOps.SaveProjectWithDialog(false);
        navBar.NewProjectRequested += (_, _) => _shell.ShellOps.StartNewProjectWizardFromCenter();
        navBar.OpenProjectRequested += (_, _) => _shell.ShellOps.LoadProjectWithDialog();
        navBar.RecentProjectsRequested += (_, _) => _shell.ShellOps.ShowProjectSwitcherFlyout();
        navBar.ExportRequested += (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.Exportar);
        navBar.RecalculateRequested += (_, _) => _shell.ShellOps.RecalculateBudgetNow();
        navBar.SearchRequested += (sender, _) => _shell.ShellNavigation.ShowGlobalCommandPalette(sender as Control);
        navBar.SettingsRequested += (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.Preferencias);
        navBar.AutoSaveToggleRequested += (_, _) => _shell.ShellPersistence.ToggleAutoSaveEnabled();
        navBar.UndoRequested += (_, _) => _shell.ShellOps.UndoLastAction();
        navBar.RedoRequested += (_, _) => _shell.ShellOps.RedoLastAction();
        navBar.ReviewClicked += (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.RevisionFinal);
        navBar.NotificationsClicked += (_, _) => _shell.ShellPresentation.ShowAlertsPanel();
        navBar.MoreClicked += (_, _) => ShowUserMenu(navBar);
        _shell.ShellPresentation.UpdateNavBarData();
        _shell.ShellLayout.AssignAppNavigationBar(navBar);
        navHost.Controls.Add(navBar);
    }

    private void ShowUserMenu(Control anchor)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Mi perfil", null, null).Enabled = false;
        menu.Items.Add("Preferencias", null, (_, _) => _shell.ShellNavigation.Navigate(NavigationPage.Preferencias));
        menu.Items.Add("Alertas", null, (_, _) => _shell.ShellPresentation.ShowAlertsPanel());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Buscar / Ctrl+K", null, (_, _) => _shell.ShellNavigation.ShowGlobalCommandPalette(anchor));
        menu.Show(anchor, new Point(anchor.Width - 96, anchor.Height));
    }

    internal void BuildMain()
    {
        var main = _shell.ShellLayout.Main;
        WorkspaceControlLifecycle.ClearAndDispose(main);

        var shellBuilder = new ShellLayoutBuilder();
        var headerPanel = shellBuilder.BuildHeader();
        _shell.ShellLayout.AssignHeader(headerPanel);
        // Hist.: toolbar físico eliminado. El panel queda solo por compatibilidad
        // con partials antiguos, pero no se agrega al árbol visual.
        _shell.ShellLayout.AssignToolbar(shellBuilder.BuildHiddenToolbarCompatibilityPanel());
        _shell.ShellLayout.AssignWorkspace(shellBuilder.BuildWorkspace());
        _shell.ShellLayout.RebindWorkspacePageNavigator();
        main.Controls.Add(headerPanel);
        main.Controls.Add(_shell.ShellLayout.Workspace);

        // Registra AppToast para que cualquier capa de la app pueda disparar notificaciones
        // sin depender de WinForms. Info/Success/Warning van al toast; Error sigue como diálogo.
        AppToast.Register((msg, kind) =>
        {
            if (main == null || main.IsDisposed || !main.IsHandleCreated) return;
            var toastKind = kind switch
            {
                AppToastKind.Success => AppToastHostKind.Success,
                AppToastKind.Warning => AppToastHostKind.Warning,
                AppToastKind.Error => AppToastHostKind.Error,
                _ => AppToastHostKind.Info
            };
            void Show() => _shell.ShellLayout.ToastHost!.Show(msg, kind: toastKind);
            if (main.InvokeRequired) main.BeginInvoke(Show);
            else Show();
        });

        var toastHost = new AppToastHost(main);
        _shell.ShellLayout.AssignToastHost(toastHost);
        main.Resize += (_, _) => _shell.ShellLayout.ToastHost?.Layout();

        _shell.ShellNavigation.BuildPageHeader();
        _shell.ShellPresentation.ApplyCurrentVisualTheme(main);
        _shell.ShellPresentation.UpdateModernStatusBar("Listo", "Sistema preparado");
    }

    internal Button ActionButton(string text, Color bg, Color fg, int width)
    {
        bool isGhost = bg == AppTheme.Panel || (bg.A > 0 && bg.R > 245 && bg.G > 245 && bg.B > 245);
        bool isDanger = fg.ToArgb() == AppTheme.Red.ToArgb() || text.Contains("Eliminar", StringComparison.OrdinalIgnoreCase) || text.Contains("Cerrar", StringComparison.OrdinalIgnoreCase);

        Color solid = isDanger ? AppTheme.Red : (bg.ToArgb() == AppTheme.Green.ToArgb() ? AppTheme.Green : AppTheme.Blue);
        Color solidHover = isDanger
            ? AppTheme.Darken(AppTheme.Red, 0.12F)
            : (bg.ToArgb() == AppTheme.Green.ToArgb() ? AppTheme.Darken(AppTheme.Green, 0.15F) : AppTheme.Darken(AppTheme.Blue, 0.12F));
        Color solidPressed = isDanger
            ? AppTheme.Darken(AppTheme.Red, 0.25F)
            : (bg.ToArgb() == AppTheme.Green.ToArgb() ? AppTheme.Darken(AppTheme.Green, 0.28F) : AppTheme.Darken(AppTheme.Blue, 0.28F));

        Color ghostText = isDanger ? AppTheme.Red : AppTheme.Navy;
        Color ghostBorder = isDanger ? AppTheme.State.Error.Border : AppTheme.Border;
        Color ghostHoverBack = isDanger ? AppTheme.ErrorSoft : AppTheme.InfoSoft;
        Color ghostHoverBorder = isDanger ? AppTheme.Red : AppTheme.Blue;

        var b = new ModernActionButton
        {
            Text = text,
            Width = width,
            Height = AppTheme.Metrics.ButtonHeight,
            MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight),
            Margin = AppTheme.Pad(3, 1, 6, 1),
            CornerRadius = AppTheme.Radius.Sm,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            AutoEllipsis = true
        };

        // Hist. UI: el ancho pedido es solo un mínimo. Si el texto no cabe, el botón
        // crece para no recortarse ("Deshacer", "Rehacer", "Mas", pestañas de Proyecto, etc.).
        // El alto fijo se conserva; AutoEllipsis queda como red de seguridad.
        int textWidth = AppTheme.Controls.PreferredButtonWidth(text, b.Font, minWidth: width, maxWidth: 420, horizontalPadding: 15, dpiOwner: b);
        b.Width = textWidth;
        b.MinimumSize = new Size(textWidth, AppTheme.Metrics.ButtonHeight);

        if (isGhost)
        {
            b.Configure(
                bg,
                ghostText,
                ghostBorder,
                ghostHoverBack,
                ghostHoverBorder,
                AppTheme.State.Info.Background,
                ghost: true);
        }
        else
        {
            b.Configure(
                solid,
                AppTheme.OnPrimary,
                solid,
                solidHover,
                solidHover,
                solidPressed,
                ghost: false);
        }

        return b;
    }

    internal ModernActionButton ActionButtonWithIcon(string text, string iconGlyph, Color bg, Color fg, int width)
    {
        var b = (ModernActionButton)ActionButton(text, bg, fg, width);
        b.IconGlyph = iconGlyph;
        int minW = AppTheme.Controls.PreferredButtonWidth(text, b.Font, minWidth: width, maxWidth: 420, horizontalPadding: 15, iconGlyph: iconGlyph, dpiOwner: b);
        b.Width = minW;
        b.MinimumSize = new Size(minW, AppTheme.Metrics.ButtonHeight);
        return b;
    }

    internal BudgetVarianceSummary AnalyzeVariance()
    {
        var session = _shell.ShellState.Session;
        decimal threshold = ProactiveAlertDefaults.GetThreshold(
            session.ProactiveAlertRules,
            "VariacionPct",
            ProactiveAlertDefaults.DefaultVariancePct);
        return _shell.ShellState.Shell.Budget.Variance.Analyze(
            session.Itemizado,
            _shell.ShellState.Session.Cubicacion,
            _shell.ShellState.Session.Versiones,
            session.RealCosts,
            threshold);
    }

    internal static Color VarianceColor(decimal pct, decimal threshold)
    {
        threshold = threshold <= 0m ? 8m : threshold;
        if (Math.Abs(pct) >= threshold) return AppTheme.Red;
        if (Math.Abs(pct) >= threshold * 0.55m) return AppTheme.Orange;
        return AppTheme.Green;
    }
}

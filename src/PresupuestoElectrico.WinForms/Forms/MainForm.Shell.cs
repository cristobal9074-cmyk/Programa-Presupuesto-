using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private const string WorkflowDraft = "Borrador";
    private const string WorkflowReview = "En revisión";
    private const string WorkflowApproved = "Aprobado";

    private void BuildShell()
    {
        DisposeRootControls();

        var shell = new ShellLayoutBuilder().Build(SidebarWidth());
        main = shell.Main;
        sidebar = shell.Sidebar;

        appTitleBar = new AppTitleBar();
        appTitleBar.LogoControl = BuildCorporateTitleBarLogoControl();
        appTitleBar.CloseClicked += (_, _) => Close();
        appTitleBar.MinimizeClicked += (_, _) => WindowState = FormWindowState.Minimized;
        appTitleBar.MaximizeRestoreClicked += (_, _) => ToggleCustomWindowState();
        appTitleBar.NotificationsClicked += (_, _) => ShowNotificationsFlyout();

        Controls.Add(shell.Body);
        Controls.Add(appTitleBar);

        UpdateCustomTitleBarState();
        BuildSidebar();
        BuildMain();
    }

    private void ToggleCustomWindowState()
    {
        ApplyCustomMaximizedBounds();
        WindowState = WindowState == FormWindowState.Maximized
            ? FormWindowState.Normal
            : FormWindowState.Maximized;

        UpdateCustomTitleBarState();
        SafeBeginInvoke(ApplyNativeRoundedCorners);
    }

    private void ApplyCustomMaximizedBounds()
    {
        try
        {
            MaximizedBounds = Screen.FromControl(this).WorkingArea;
        }
        catch
        {
            // Si Windows no entrega la pantalla activa, se usa el comportamiento normal de WinForms.
        }
    }

    private void ApplyNativeRoundedCorners()
    {
        // Hist. FIX ACCESSVIOLATION:
        // Se desactiva dwmapi.dll. En algunos equipos/SDK el uso de DwmSetWindowAttribute
        // puede provocar System.AccessViolationException al abrir o redimensionar la ventana.
        // El diseño sigue siendo moderno porque los paneles internos conservan esquinas redondeadas.
    }

    private void UpdateCustomTitleBarState()
    {
        if (appTitleBar != null && !appTitleBar.IsDisposed)
        {
            bool useCustomChrome = FormBorderStyle == FormBorderStyle.None;
            appTitleBar.UpdateChromeVisibility(useCustomChrome, useCustomChrome ? AppTheme.Metrics.TitleBarHeight : 0);
            appTitleBar.UpdateWindowState(WindowState == FormWindowState.Maximized);

            string client = string.IsNullOrWhiteSpace(currentClientName) ? "Cliente sin nombre" : currentClientName.Trim();
            appTitleBar.ProjectText = $"{ProjectTitle()}  |  {client}  |  Moneda {ProjectCurrencyLabel()}";
        }
    }

    private void BuildSidebar()
    {
        sidebar.SuspendLayout();
        sidebar.Controls.Clear();
        sidebar.BackColor = AppTheme.SidebarDark;
        InstallConnectivityStatusUpdates();

        if (sidebar.Dock == DockStyle.Top)
        {
            BuildNavigationBar();
            ApplySidebarCompactMode();
            UpdateSidebarSelection();
            UpdateAlertIndicators();
            sidebar.ResumeLayout(true);
            return;
        }

    }

    private void BuildNavigationBar()
    {
        sidebar.BackColor = AppTheme.Panel;
        sidebar.Height = 174;

        appNavigationBar = new AppNavigationBar();
        appNavigationBar.NavigationRequested   += (_, page) => Navigate(page);
        appNavigationBar.SaveRequested         += (_, _) => SaveProjectWithDialog(false);
        appNavigationBar.NewProjectRequested   += (_, _) => StartNewProjectWizardFromCenter();
        appNavigationBar.OpenProjectRequested  += (_, _) => LoadProjectWithDialog();
        appNavigationBar.RecentProjectsRequested += (_, _) => ShowProjectSwitcherFlyout();
        appNavigationBar.ExportRequested       += (_, _) => Navigate("Exportar");
        appNavigationBar.RecalculateRequested  += (_, _) => RecalculateBudgetNow();
        appNavigationBar.SearchRequested       += (_, _) => ShowGlobalCommandPalette();
        appNavigationBar.SettingsRequested     += (_, _) => Navigate("Preferencias");
        appNavigationBar.UndoRequested         += (_, _) => UndoLastAction();
        appNavigationBar.RedoRequested         += (_, _) => RedoLastAction();
        appNavigationBar.AlertsClicked         += (_, _) => ShowAlertsPanel();
        appNavigationBar.KpiEditRequested      += HandleNavBarKpiEdit;
        appNavigationBar.SetWorkflowBar(BuildWorkflowBar());

        UpdateNavBarData();
        sidebar.Controls.Add(appNavigationBar);
    }

    private void BuildMain()
    {
        WorkspaceControlLifecycle.ClearAndDispose(main);

        var shellBuilder = new ShellLayoutBuilder();
        header = shellBuilder.BuildHeader();
        // Hist.: toolbar físico eliminado. El panel queda solo por compatibilidad
        // con partials antiguos, pero no se agrega al árbol visual.
        toolbar = shellBuilder.BuildHiddenToolbarCompatibilityPanel();
        workspace = shellBuilder.BuildWorkspace();
        modernStatusBar = BuildModernStatusBar();

        main.Controls.Add(workspace);
        main.Controls.Add(modernStatusBar);
        main.Controls.Add(header);

        // Registra AppToast para que cualquier capa de la app pueda disparar notificaciones
        // sin depender de WinForms. Info/Success/Warning van al toast; Error sigue como diálogo.
        AppToast.Register((msg, kind) =>
        {
            if (main == null || main.IsDisposed || !main.IsHandleCreated) return;
            var toastKind = kind switch
            {
                AppToastKind.Success => AppToastHostKind.Success,
                AppToastKind.Warning => AppToastHostKind.Warning,
                AppToastKind.Error   => AppToastHostKind.Error,
                _                    => AppToastHostKind.Info
            };
            void Show() => toastHost.Show(msg, kind: toastKind);
            if (main.InvokeRequired) main.BeginInvoke(Show);
            else Show();
        });

        toastHost = new AppToastHost(main);
        main.Resize += (_, _) => toastHost?.Layout();

        BuildPageHeader();
        ApplyCurrentVisualTheme(main);
        UpdateModernStatusBar("Listo", "Sistema preparado");
    }

    private AppStatusBar BuildModernStatusBar()
    {
        modernStatusBar = new AppStatusBar();
        modernStatusBar.AlertsClicked += (_, _) => ShowAlertsPanel();
        modernStatusBar.BudgetStatusClicked += (_, _) => ShowBudgetStatusMenu(modernStatusBar);

        return modernStatusBar;
    }

    private Button ActionButton(string text, Color bg, Color fg, int width)
    {
        bool isGhost = bg.ToArgb() == Color.White.ToArgb() || bg.ToArgb() == AppTheme.Panel.ToArgb() || bg.A > 0 && bg.R > 245 && bg.G > 245 && bg.B > 245;
        bool isDanger = fg.ToArgb() == AppTheme.Red.ToArgb() || text.Contains("Eliminar", StringComparison.OrdinalIgnoreCase) || text.Contains("Cerrar", StringComparison.OrdinalIgnoreCase);

        Color solid = isDanger ? AppTheme.Red : (bg.ToArgb() == AppTheme.Green.ToArgb() ? AppTheme.Green : AppTheme.Blue);
        Color solidHover = isDanger
            ? Color.FromArgb(166, 35, 24)
            : (bg.ToArgb() == AppTheme.Green.ToArgb() ? Color.FromArgb(8, 105, 55) : Color.FromArgb(0, 96, 190));
        Color solidPressed = isDanger
            ? Color.FromArgb(126, 27, 20)
            : (bg.ToArgb() == AppTheme.Green.ToArgb() ? Color.FromArgb(5, 78, 42) : Color.FromArgb(0, 65, 135));

        Color ghostText = isDanger ? AppTheme.Red : AppTheme.Navy;
        Color ghostBorder = isDanger ? Color.FromArgb(220, 120, 120) : AppTheme.Border;
        Color ghostHoverBack = isDanger
            ? (AppTheme.IsDarkMode ? Color.FromArgb(54, 34, 42) : Color.FromArgb(255, 245, 245))
            : (AppTheme.IsDarkMode ? Color.FromArgb(42, 47, 64) : Color.FromArgb(239, 246, 255));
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
        int textWidth = TextRenderer.MeasureText(text, b.Font).Width + 30;
        b.Width = Math.Max(width, textWidth);
        b.MinimumSize = new Size(textWidth, AppTheme.Metrics.ButtonHeight);

        if (isGhost)
        {
            b.Configure(
                bg,
                ghostText,
                ghostBorder,
                ghostHoverBack,
                ghostHoverBorder,
                Color.FromArgb(226, 238, 252),
                ghost: true);
        }
        else
        {
            b.Configure(
                solid,
                Color.White,
                solid,
                solidHover,
                solidHover,
                solidPressed,
                ghost: false);
        }

        return b;
    }

    // Variante con icono Segoe MDL2 Assets dibujado a la izquierda del texto.
    private ModernActionButton ActionButtonWithIcon(string text, string iconGlyph, Color bg, Color fg, int width)
    {
        var b = (ModernActionButton)ActionButton(text, bg, fg, width);
        b.IconGlyph = iconGlyph;
        // Reservar espacio para el icono: 22px + 9px de padding interno.
        int minW = TextRenderer.MeasureText(text, b.Font).Width + 31 + 22 + 9;
        b.Width = Math.Max(width, minW);
        b.MinimumSize = new Size(b.Width, AppTheme.Metrics.ButtonHeight);
        return b;
    }

    private BudgetVarianceSummary AnalyzeVariance()
    {
        decimal threshold = _prefs.BudgetVarianceAlertThresholdPct <= 0m ? 8m : _prefs.BudgetVarianceAlertThresholdPct;
        return services.BudgetVariance.Analyze(Itemizado, Cubicacion, BudgetVersions, RealCosts, threshold);
    }

    private static Color VarianceColor(decimal pct, decimal threshold)
    {
        threshold = threshold <= 0m ? 8m : threshold;
        if (Math.Abs(pct) >= threshold) return AppTheme.Red;
        if (Math.Abs(pct) >= threshold * 0.55m) return AppTheme.Orange;
        return AppTheme.Green;
    }


}

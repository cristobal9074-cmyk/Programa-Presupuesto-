using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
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

        UpdateSidebarProjectCard();
    }

    private void BuildSidebar()
    {
        sidebar.SuspendLayout();
        sidebar.Controls.Clear();
        navButtons.Clear();
        navGroups.Clear();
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
        sidebarProjectCard = null;
        lblSidebarFooter = null;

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

    private void HandleNavBarKpiEdit(object? sender, AppNavKpiEditArgs args)
    {
        switch (args.Field)
        {
            case "Estado":
                ShowBudgetStatusMenu(args.Anchor);
                break;
            case "ValorUf":
                InlineEditDecimal(args.Anchor, args.Title, valorUfClp, v => valorUfClp = v);
                break;
            case "GG":
                InlineEditDecimal(args.Anchor, args.Title, gastosGeneralesPct, v => gastosGeneralesPct = v);
                break;
            case "Utilidad":
                InlineEditDecimal(args.Anchor, args.Title, utilidadPct, v => utilidadPct = v);
                break;
        }
    }

    private void UpdateNavBarData()
    {
        if (appNavigationBar == null) return;
        try
        {
            var cost = GetCachedBudgetCostBreakdown();
            appNavigationBar.UpdateKpis(cost.TotalVentaUf, cost.CostoDirectoUf, cost.MargenRealPct);
        }
        catch { appNavigationBar.UpdateKpis(0, 0, 0); }
        appNavigationBar.UpdateProjectParams(
            currentBudgetStatus,
            valorUfClp,
            gastosGeneralesPct,
            utilidadPct,
            ActiveVersionLabel());
    }

    private string ActiveVersionLabel()
    {
        try
        {
            var v = BudgetVersions.FirstOrDefault(x => string.Equals(x.Id, activeBudgetVersionId, StringComparison.OrdinalIgnoreCase));
            if (v != null) return string.IsNullOrWhiteSpace(v.Codigo) ? v.Nombre : v.Codigo;
            return BudgetVersions.Count > 0 ? "Base" : "Única";
        }
        catch { return "Única"; }
    }

    // Editor inline de un valor decimal anclado al chip que se hizo clic.
    private void InlineEditDecimal(Control anchor, string title, decimal current, Action<decimal> apply)
    {
        using var pop = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedToolWindow,
            StartPosition = FormStartPosition.Manual,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(224, 86),
            BackColor = Color.White,
            Font = AppTheme.Fonts.Body()
        };
        var lbl = new Label { Left = 12, Top = 8, Width = 200, Height = 16, Text = title, Font = AppTheme.Fonts.Caption(FontStyle.Bold), ForeColor = AppTheme.Muted };
        var tb = new TextBox { Left = 12, Top = 28, Width = 142, Font = AppTheme.Fonts.Body(), Text = current.ToString("0.######", CultureInfo.CurrentCulture) };
        var ok = ActionButton("OK", AppTheme.Navy, Color.White, 56);
        ok.SetBounds(158, 27, 54, 26);
        ok.DialogResult = DialogResult.OK;
        pop.Controls.AddRange(new Control[] { lbl, tb, ok });
        pop.AcceptButton = ok;
        try { pop.Location = anchor.PointToScreen(new Point(0, anchor.Height + 2)); } catch { }
        tb.SelectAll();
        if (pop.ShowDialog(this) != DialogResult.OK) return;

        decimal v = ParseDecimal(tb.Text);
        if (v < 0) v = 0;
        apply(v);
        projectModifiedAt = DateTime.Now;
        MarkProjectDirty();
        InvalidateBudgetCalculationCache("parámetros barra superior");
        RefreshChrome();
        UpdateModernStatusBar("Parámetro actualizado", title);
    }

    private void RecalculateBudgetNow()
    {
        InvalidateBudgetCalculationCache("recálculo manual");
        try { _ = GetCachedBudgetCostBreakdown(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Shell: recálculo manual de presupuesto: {ex.Message}"); }
        RefreshChrome();
        UpdateModernStatusBar("Recalculado", "Presupuesto actualizado");
    }

    private void UpdateSidebarProjectCard()
    {
        try
        {
            if (sidebarProjectCard == null || sidebarProjectCard.IsDisposed) return;
            sidebarProjectCard.Configure(
                ProjectTitle(),
                currentClientName,
                ProjectCurrencyLabel(),
                currentBudgetStatus,
                BuildWorkflowProgressPercent());
        }
        catch
        {
            // El panel de contexto nunca debe bloquear la navegación.
        }
    }

    private decimal BuildWorkflowProgressPercent()
    {
        try
        {
            var completion = cubicacionPresenter.GetCompletion(Itemizado, Cubicacion);
            if (completion.TotalPartidas <= 0) return 0m;
            return Math.Round(completion.CompletedPartidas * 100m / completion.TotalPartidas, 0);
        }
        catch
        {
            return 0m;
        }
    }

    private string BuildSidebarFooterText()
    {
        return ShellLayoutPolicy.SidebarFooterBrandText;
    }

    private void UpdateSidebarFooterStatus()
    {
        if (lblSidebarFooter == null || lblSidebarFooter.IsDisposed) return;
        lblSidebarFooter.Text = BuildSidebarFooterText();
    }

    private void InstallConnectivityStatusUpdates()
    {
        if (sidebarConnectivityEventsInstalled) return;
        sidebarConnectivityEventsInstalled = true;

        NetworkChange.NetworkAvailabilityChanged += (_, _) =>
            SafeBeginInvoke(() =>
            {
                UpdateSidebarFooterStatus();
                UpdateConnectivityStatusBar();
            });
    }

    private static string GetConnectivityStatusLabel()
    {
        try
        {
            return NetworkInterface.GetIsNetworkAvailable() ? "Red conectada" : "Sin red";
        }
        catch
        {
            return "Red no disponible";
        }
    }

    private static string GetProductVersionLabel()
    {
        return ProductVersionInfo.ProductVersionLabel;
    }

    private string GetLocalStorageStatusLabel()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(currentSQLiteDatabasePath) && File.Exists(currentSQLiteDatabasePath))
                return "Base local activa";

            string dir = SQLiteDirectory();
            if (!Directory.Exists(dir))
                return "Base local pendiente";

            bool hasProjectDatabase = Directory.EnumerateFiles(dir, "*.pepro.db").Any();
            return hasProjectDatabase ? "Base local disponible" : "Base local preparada";
        }
        catch
        {
            return "Base local no disponible";
        }
    }

    private SidebarNavButton CreateTopHomeNav()
    {
        var btn = new SidebarNavButton(
            "Dashboard",
            "\uE9D2",
            "Dashboard",
            AppTheme.SidebarDark,
            AppTheme.SidebarHover,
            AppTheme.SidebarActive,
            AppTheme.SidebarText,
            Color.White,
            AppTheme.SidebarAccent,
            Navigate);

        btn.Height = 50;
        btn.SetActive(currentPage == "Dashboard");
        navButtons["Dashboard"] = btn;
        return btn;
    }



    private void AddNav(string title, string icon, string page)
    {
        var btn = new SidebarNavButton(
            title,
            icon,
            page,
            AppTheme.SidebarDark,
            AppTheme.SidebarHover,
            AppTheme.SidebarActive,
            AppTheme.SidebarText,
            Color.White,
            AppTheme.SidebarAccent,
            Navigate);

        btn.SetActive(currentPage == page);
        navButtons[page] = btn;
        sidebar.Controls.Add(btn);
        btn.BringToFront();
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

    private void DrawStatusCapsule(Control c, Graphics g, Color fill, Color border)
    {
        if (c.Width <= 3 || c.Height <= 3) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, c.Width - 1, c.Height - 1);
        using var path = RoundedRect(rect, 15);
        using var brush = new SolidBrush(fill);
        using var pen = new Pen(Color.FromArgb(170, border), 1F);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }

    private void UpdateConnectivityStatusBar()
    {
        try
        {
            if (modernStatusBar != null)
            {
                modernStatusBar.UpdateConnectivity(GetConnectivityStatusLabel(), AppTheme.Green);
                modernStatusBar.UpdateVersion(GetProductVersionLabel());
            }
        }
        catch
        {
        }
    }

    private void UpdateModernStatusBar(string state, string detail = "", Color? dotColor = null)
    {
        try
        {
            if (modernStatusBar != null)
            {
                string project = ProjectTitle();
                modernStatusBar.UpdateStatusText(string.IsNullOrWhiteSpace(detail)
                    ? $"{state} · {project}"
                    : $"{state} · {detail} · {project}");

                if (dotColor.HasValue)
                    modernStatusBar.UpdateStatusColor(dotColor.Value);
                else
                    modernStatusBar.UpdateStatusColor(AppTheme.Green);
            }

            UpdateBudgetStatusBar();
            UpdateAutoSaveStatusBar();
            UpdateAlertIndicators();
            UpdateConnectivityStatusBar();
        }
        catch
        {
            // La barra de estado no debe bloquear el funcionamiento principal.
        }
    }

    private void UpdateAutoSaveStatusBar()
    {
        try
        {
            if (modernStatusBar == null) return;

            if (hasUnsavedChanges)
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    "Sin guardar",
                    Color.FromArgb(255, 248, 225),
                    AppTheme.Orange,
                    Color.FromArgb(115, 82, 0),
                    animatePulse: true);
                return;
            }

            // Usa el más reciente entre guardado JSON y guardado SQLite.
            DateTime bestSaved = lastSQLiteSaveAt > lastAutoSaveAt ? lastSQLiteSaveAt : lastAutoSaveAt;

            if (bestSaved == DateTime.MinValue)
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    "Preparado",
                    Color.FromArgb(241, 245, 249),
                    Color.FromArgb(160, 174, 192),
                    Color.FromArgb(71, 85, 105));
            }
            else
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    $"Guardado hace {FormatSavedAgo(bestSaved)}",
                    Color.FromArgb(230, 247, 237),
                    AppTheme.Green,
                    Color.FromArgb(19, 115, 51));
            }
        }
        catch
        {
        }
    }

    private static string FormatSavedAgo(DateTime savedAt)
    {
        var elapsed = DateTime.Now - savedAt;
        if (elapsed.TotalSeconds < 10) return "ahora";
        if (elapsed.TotalSeconds < 60) return $"{(int)elapsed.TotalSeconds}s";
        if (elapsed.TotalMinutes < 60) return $"{(int)elapsed.TotalMinutes} min";
        return savedAt.ToString("HH:mm");
    }

    private void ShowBudgetStatusMenu(Control anchor)
    {
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false
        };

        foreach (string label in FormalBudgetStatuses())
        {
            var item = new ToolStripMenuItem(label);
            item.Font = AppTheme.Fonts.Body(string.Equals(NormalizeBudgetStatus(label), currentBudgetStatus, StringComparison.OrdinalIgnoreCase) ? FontStyle.Bold : FontStyle.Regular);
            item.Click += (_, _) => ChangeBudgetStatusWithDialog(label);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());
        var history = new ToolStripMenuItem("Ver historial de estados...");
        history.Click += (_, _) => ShowBudgetStatusHistoryDialog();
        menu.Items.Add(history);

        menu.Show(anchor, new Point(0, anchor.Height));
    }

    private static string[] FormalBudgetStatuses()
    {
        return BudgetWorkflowStatusService.Statuses.ToArray();
    }

    private string NormalizeBudgetStatus(string status)
    {
        return BudgetWorkflowStatusService.Normalize(status);
    }

    private string RemoveAccents(string text)
    {
        string normalized = text.Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray();

        return new string(chars).Normalize(System.Text.NormalizationForm.FormC);
    }

    private void SetBudgetWorkflowStatus(string status, bool markDirty)
    {
        SetBudgetWorkflowStatus(status, markDirty, addHistory: false, note: "");
    }

    private void SetBudgetWorkflowStatus(string status, bool markDirty, bool addHistory, string note)
    {
        var transition = BudgetWorkflowStatusService.TryApplyTransition(
            ProjectInfo,
            status,
            UserDisplayName(),
            note,
            addHistory,
            enforceTransitions: addHistory);

        if (!transition.Ok)
        {
            if (this.status != null && !this.status.IsDisposed) this.status.Text = transition.Message;
            MessageBox.Show(transition.Message, "Estado del presupuesto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        currentBudgetStatus = transition.NextStatus;

        if (pillBudgetStatus != null && !pillBudgetStatus.IsDisposed)
            pillBudgetStatus.SetStatus(currentBudgetStatus);

        if (markDirty)
            MarkProjectDirty("project_info");

        UpdateBudgetStatusBar();
        if (this.status != null && !this.status.IsDisposed) this.status.Text = $"{transition.Message} · {ProjectTitle()}";
    }


    private void UpdateBudgetStatusBar()
    {
        try
        {
            if (modernStatusBar != null)
            {
                modernStatusBar.UpdateBudgetStatus(currentBudgetStatus);
                string savedState = hasUnsavedChanges ? "sin guardar" : "guardado";
                var totals = GetProjectTotals();
                modernStatusBar.UpdateBudgetLabel($"Total {totals.Total:N3} UF · {savedState}");
            }

            UpdateAutoSaveStatusBar();
        }
        catch
        {
        }
    }


    private void BuildPageHeader()
    {
        header.Controls.Clear();
        // Hist.: la franja de página (breadcrumb + título + caja de proyecto + acciones
        // contextuales + Ctrl+K) se elimina de la UI. La información ya vive en la barra
        // superior y cada página trae sus propias acciones; el workspace gana esa altura.
        header.Height = 0;
        header.Visible = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = AppTheme.Pad(AppTheme.SpaceMD, 6, AppTheme.SpaceMD, 6),
            BackColor = AppTheme.Panel
        };
        // Hist.: header único responsivo. Título, proyecto, acciones contextuales
        // y acciones globales comparten una sola barra de 52px.
        ShellLayoutPolicy.ConfigureHeaderColumns(layout);
        header.Controls.Add(layout);
        header.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = AppTheme.Border });

        var titlePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        titlePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        titlePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        headerBreadcrumbFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0),
            Margin = AppTheme.Pad(0)
        };
        RebuildHeaderBreadcrumbLinks();

        var title = new Label
        {
            Text = PageTitle(currentPage),
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = AppTheme.Panel
        };

        titlePanel.Controls.Add(headerBreadcrumbFlow, 0, 0);
        titlePanel.Controls.Add(title, 0, 1);
        layout.Controls.Add(titlePanel, 0, 0);

        var projectBox = new Label
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(220, 0),
            Text = BuildHeaderProjectContextText(),
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.PanelSoft,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Padding = AppTheme.Pad(AppTheme.SpaceMD, 0, AppTheme.SpaceSM, 0),
            Margin = AppTheme.Pad(AppTheme.SpaceSM, 4, AppTheme.SpaceMD, 4),
            Cursor = Cursors.Hand
        };
        projectBox.Paint += (_, e) => DrawBorder(projectBox, e.Graphics);
        projectBox.Click += (_, _) => EditProjectSettings();
        SetContextualToolTip(projectBox, "Proyecto actual. Haz clic para editar datos del proyecto.");
        layout.Controls.Add(projectBox, 1, 0);

        var contextualActions = CreateToolbarFlow(FlowDirection.LeftToRight);
        contextualActions.Padding = AppTheme.Pad(0, 8, 0, 6);
        contextualActions.Margin = AppTheme.Pad(0);
        AddContextualPageActions(contextualActions, currentPage);
        layout.Controls.Add(contextualActions, 2, 0);

        var globalActions = CreateToolbarFlow(FlowDirection.RightToLeft);
        globalActions.MinimumSize = new Size(178, 0);
        globalActions.Padding = AppTheme.Pad(0, 8, 0, 6);
        globalActions.Margin = AppTheme.Pad(0);
        AddToolbarButton(globalActions, "Ctrl+K", 78, () => ShowGlobalCommandPalette(), primary: false);
        layout.Controls.Add(globalActions, 3, 0);
    }

    private string BuildHeaderProjectContextText()
    {
        string project = ShortLabel(ProjectTitle(), 34);
        string client = string.IsNullOrWhiteSpace(currentClientName)
            ? "Cliente sin nombre"
            : ShortLabel(currentClientName.Trim(), 24);
        string statusText = string.IsNullOrWhiteSpace(currentBudgetStatus) ? "Borrador" : currentBudgetStatus.Trim();
        string ufText = valorUfClp > 0m ? $"UF {valorUfClp:N0}" : ProjectCurrencyLabel();
        return $"{project}  |  {client}  |  {ufText}  |  {statusText}";
    }

    private sealed record BreadcrumbSegment(string Text, string PageKey, bool IsCurrent);

    private IReadOnlyList<BreadcrumbSegment> BuildBreadcrumbSegments()
    {
        var models = new BreadcrumbBuilder().Build(
            currentPage,
            PageTitle(currentPage),
            BuildBreadcrumbDetail(currentPage),
            BreadcrumbPageLabel);

        return models
            .Select(x => new BreadcrumbSegment(x.Text, x.PageKey, x.IsCurrent))
            .ToList();
    }

    private string BuildPageBreadcrumb()
        => string.Join(" > ", BuildBreadcrumbSegments().Select(x => x.Text));

    private void RebuildHeaderBreadcrumbLinks()
    {
        if (headerBreadcrumbFlow == null || headerBreadcrumbFlow.IsDisposed) return;
        headerBreadcrumbFlow.SuspendLayout();
        headerBreadcrumbFlow.Controls.Clear();

        var segments = BuildBreadcrumbSegments();
        for (int i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            var link = new LinkLabel
            {
                Text = segment.Text,
                AutoSize = true,
                LinkColor = segment.IsCurrent ? AppTheme.Muted : AppTheme.Blue,
                ActiveLinkColor = AppTheme.Navy,
                VisitedLinkColor = segment.IsCurrent ? AppTheme.Muted : AppTheme.Blue,
                DisabledLinkColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0, 0, 3, 0),
                LinkBehavior = LinkBehavior.HoverUnderline,
                Cursor = segment.IsCurrent ? Cursors.Default : Cursors.Hand,
                Enabled = !segment.IsCurrent
            };
            string target = segment.PageKey;
            link.LinkClicked += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(target) && !string.Equals(target, currentPage, StringComparison.OrdinalIgnoreCase))
                    Navigate(target);
            };
            headerBreadcrumbFlow.Controls.Add(link);

            if (i < segments.Count - 1)
            {
                headerBreadcrumbFlow.Controls.Add(new Label
                {
                    Text = ">",
                    AutoSize = true,
                    ForeColor = AppTheme.Muted,
                    Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                    BackColor = AppTheme.Panel,
                    Margin = AppTheme.Pad(0, 0, 3, 0)
                });
            }
        }

        headerBreadcrumbFlow.ResumeLayout(true);
    }

    private string BreadcrumbPageLabel(string page)
    {
        return page switch
        {
            "Cubicacion" => "Cubicación",
            "Buscador" => "Precios",
            "ListaCompra" => "Precios > Lista de compra",
            "AuditoriaPrecios" => "Precios > Auditoría",
            "HojaCosto" => "Precios > APU",
            "RevisionFinal" => "Revisión",
            "OrdenesCambio" => "Ordenes de cambio",
            _ => PageTitle(page)
        };
    }

    private string BuildBreadcrumbDetail(string page)
    {
        if (string.Equals(page, "Cubicacion", StringComparison.OrdinalIgnoreCase))
        {
            var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase));
            string itemNumber = item?.Item?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(itemNumber))
                return $"Partida {itemNumber}";

            if (!string.IsNullOrWhiteSpace(currentItemId))
                return $"Partida {currentItemId}";
        }

        if (string.Equals(page, "Plantillas", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(currentTemplate))
            return currentTemplate.Trim();

        if (string.Equals(page, "Buscador", StringComparison.OrdinalIgnoreCase))
        {
            return "Materiales";
        }

        return "";
    }

    private void UpdateHeaderBreadcrumbText()
    {
        RebuildHeaderBreadcrumbLinks();
    }

    private string PageTitle(string page)
        => NavigationService.Title(NavigationService.FromKey(page));


    private Label BoxLabel(string text, float size)
    {
        var l = new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(4, 4, 10, 4),
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.FromLegacySize(size, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(14, 0, 0, 0)
        };
        l.Paint += (_, e) => DrawBorder(l, e.Graphics);
        return l;
    }

    // Compatibilidad interna: algunos partials antiguos pueden seguir invocando BuildHeader().
    // La superficie real desde Hist. es BuildPageHeader().
    private void BuildHeader() => BuildPageHeader();

    // Compatibilidad interna: el toolbar físico fue eliminado.
    // Las acciones viven en BuildPageHeader(); este método queda como no-op para llamadas heredadas.
    private void BuildToolbar()
    {
        UpdateHistoryButtons();
    }

    private void ToolbarPaintBottomLine(object? sender, PaintEventArgs e)
    {
        if (sender is Control c)
            DrawBottomLine(c, e.Graphics);
    }

    private FlowLayoutPanel CreateToolbarFlow(FlowDirection direction)
        => new ToolbarBuilder().CreateFlow(direction);

    private void AddToolbarCaption(FlowLayoutPanel flow, string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            Width = 132,
            Height = 30,
            Margin = AppTheme.Pad(0, 1, AppTheme.SpaceSM, 1),
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            ForeColor = AppTheme.Muted,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        flow.Controls.Add(label);
    }

    private void AddToolbarMiniCaption(FlowLayoutPanel flow, string text)
    {
        flow.Controls.Add(new ToolbarBuilder().CreateMiniCaption(text));
    }

    private void AddToolbarGroupSeparator(FlowLayoutPanel flow)
    {
        flow.Controls.Add(new ToolbarBuilder().CreateSeparator());
    }

    private Button AddToolbarButton(FlowLayoutPanel flow, string text, int width, Action onClick, bool primary)
    {
        var button = ActionButton(text, primary ? AppTheme.Navy : AppTheme.Panel, primary ? Color.White : AppTheme.Navy, width);
        button.Height = AppTheme.Metrics.ButtonHeight;
        button.MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight);
        button.Margin = AppTheme.Pad(3, 3, 3, 3);
        button.Click += (_, _) => onClick();
        flow.Controls.Add(button);
        return button;
    }

    private void AddContextualPageActions(FlowLayoutPanel flow, string page)
    {
        switch (page)
        {
            case "Itemizado":
                AddToolbarButton(flow, "Importar", 104, ImportItemizadoFromExcel, primary: true);
                AddToolbarButton(flow, "Nueva", 92, () => { PushUndoPoint("Nueva partida desde toolbar"); services.Itemizado.AddBelow(Itemizado, -1, "NUEVA PARTIDA", "GL"); MarkProjectDirty("itemizado"); }, primary: false);
                break;

            case "Cubicacion":
                AddToolbarGroupSeparator(flow);
                // Hist.: el acceso a Circuitos (C.SC) vive solo en el menú "Mas" de la página.
                AddToolbarButton(flow, "Acarreo", 92, ShowCopyQtyZoneDialog, primary: false);
                AddToolbarButton(flow, "Reglas", 86, ShowCubicacionRowRulesDialog, primary: false);
                AddToolbarGroupSeparator(flow);
                AddToolbarButton(flow, "Buscar", 84, () => Navigate("Buscador"), primary: false);
                AddToolbarButton(flow, "Base", 76, SeedProfessionalElectricalCatalog, primary: false);
                AddToolbarGroupSeparator(flow);
                AddToolbarMiniCaption(flow, "Ver");
                AddToolbarButton(flow, "Full", 72, ToggleActiveGridFullScreen, primary: false);
                AddToolbarButton(flow, "Memoria", 94, ExportCubicacionReportPdfWithDialog, primary: false);
                break;

            case "CubicacionSC":
                break;

            case "Buscador":
                AddToolbarButton(flow, "Importar", 104, () => Navigate("Buscador"), primary: true);
                AddToolbarButton(flow, "Compra", 92, () => Navigate("ListaCompra"), primary: false);
                AddToolbarButton(flow, "Auditoría", 102, () => Navigate("AuditoriaPrecios"), primary: false);
                break;

            case "HojaCosto":
                AddToolbarButton(flow, "Revisar", 96, () => Navigate("RevisionFinal"), primary: true);
                AddToolbarButton(flow, "Materiales", 104, () => Navigate("Buscador"), primary: false);
                AddToolbarButton(flow, "Dashboard", 108, () => Navigate("Dashboard"), primary: false);
                break;

            case "RevisionFinal":
                AddToolbarButton(flow, "Actualizar", 118, () => { InvalidateFinalReviewCache(); pageRenderers.RenderOrDefault(NavigationPage.RevisionFinal); }, primary: true);
                AddToolbarButton(flow, "Exportar", 98, () => Navigate("Exportar"), primary: false);
                break;

            case "Dashboard":
                AddToolbarButton(flow, "Actualizar KPI", 126, () => { InvalidateFinalReviewCache(); ClearWorkspaceControls(); pageRenderers.RenderOrDefault(NavigationPage.Dashboard); }, primary: true);
                AddToolbarButton(flow, "Revisión", 98, () => Navigate("RevisionFinal"), primary: false);
                break;

            case "Exportar":
                AddToolbarButton(flow, "Excel final", 105, () => RequestExportThroughFinalReview("Excel"), primary: true);
                AddToolbarButton(flow, "PDF oferta", 104, () => RequestExportThroughFinalReview("PDF"), primary: false);
                AddToolbarButton(flow, "Word carta", 108, ExportPresentationLetterDocxWithDialog, primary: false);
                AddToolbarButton(flow, "Memoria PDF", 122, ExportCubicacionReportPdfWithDialog, primary: false);
                AddToolbarButton(flow, "Memoria Excel", 130, ExportCubicacionReportExcelWithDialog, primary: false);
                break;

            case "Proyecto":
            case "Monedas":
                AddToolbarButton(flow, "Editar", 92, EditProjectSettings, primary: true);
                AddToolbarButton(flow, "Prefs", 82, () => Navigate("Preferencias"), primary: false);
                break;

            default:
                AddToolbarButton(flow, "Itemizado", 106, () => Navigate("Itemizado"), primary: true);
                AddToolbarButton(flow, "Cubicar", 92, () => Navigate("Cubicacion"), primary: false);
                break;
        }
    }


    private Control ToolbarSeparator()
    {
        var sep = new Panel
        {
            Width = 9,
            Height = AppTheme.Metrics.ButtonHeight,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(2, 4, 2, 4)
        };
        sep.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderSoft);
            int x = sep.Width / 2;
            e.Graphics.DrawLine(pen, x, 4, x, sep.Height - 4);
        };
        return sep;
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

    private void Navigate(NavigationPage page) => Navigate(NavigationService.ToKey(page));

    private void Navigate(string page)
    {
        string? previousBuscadorTab = projectSession.PendingBuscadorTab;
        page = NormalizeNavigationRequest(page);
        dashboardLoadCts?.Cancel();
        NavigationPage targetPage = NavigationService.FromKey(page);
        page = NavigationService.ToKey(targetPage);
        if (internalNavigation || isNavigatingPage) return;
        if (currentPage == page && workspace.Controls.Count > 0)
        {
            if (targetPage == NavigationPage.Buscador && !string.IsNullOrWhiteSpace(projectSession.PendingBuscadorTab)
                && !string.Equals(previousBuscadorTab, projectSession.PendingBuscadorTab, StringComparison.OrdinalIgnoreCase))
            {
                BuildPageHeader();
                ClearWorkspaceControls();
                pageRenderers.RenderOrDefault(NavigationPage.Buscador);
            }
            else if (targetPage == NavigationPage.Dashboard)
            {
                BuildPageHeader();
                ClearWorkspaceControls();
                pageRenderers.RenderOrDefault(NavigationPage.Dashboard);
            }

            UpdateSidebarSelection();
            return;
        }

        isNavigatingPage = true;

        Bitmap? transitionSnapshot = null;
        var navigationWatch = System.Diagnostics.Stopwatch.StartNew();
        bool showSkeleton = ShouldShowNavigationSkeleton(targetPage);
        bool useTransition = ShouldUsePageTransition(targetPage);

        try
        {
            Cursor previousCursor = Cursor.Current ?? Cursors.Default;
            Cursor.Current = showSkeleton ? Cursors.WaitCursor : Cursors.Default;

            SaveCurrentUiStateSafe();
            HideInlineMaterialSuggest();
            CloseNotificationsFlyout(animated: false);
            EnsureProjectWorkspaceShell();
            if (useTransition)
                transitionSnapshot = CaptureWorkspaceTransitionSnapshot();

            BeginSmoothUpdate(main);
            BeginSmoothUpdate(sidebar);
            BeginSmoothUpdate(workspace);

            try
            {
                navigationPresenter.NavigateTo(targetPage);
                UpdateSidebarSelection();
                BuildPageHeader();

                if (showSkeleton)
                {
                    ShowNavigationSkeleton(page);
                    workspace.Refresh();
                }
                ClearWorkspaceControls();

                pageRenderers.RenderOrDefault(targetPage);

                ApplyNavigationVisualPass(targetPage);
                UpdateAlertIndicators();
                if (useTransition)
                {
                    StartWorkspacePageFadeTransition(transitionSnapshot);
                    transitionSnapshot = null;
                }

                navigationWatch.Stop();
                TrackNavigationPerformance(targetPage, navigationWatch.ElapsedMilliseconds);
                UpdateModernStatusBar("Listo", $"Módulo {PageTitle(page)} · Moneda {ProjectCurrencyLabel()}");
            }
            finally
            {
                EndSmoothUpdate(workspace);
                EndSmoothUpdate(sidebar);
                EndSmoothUpdate(main);
                Cursor.Current = previousCursor;
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, $"Cambio de pestaña a {page}", showUser: true);
        }
        finally
        {
            transitionSnapshot?.Dispose();
            isNavigatingPage = false;
        }
    }

    private void ShowNavigationSkeleton(string page)
    {
        if (workspace == null || workspace.IsDisposed) return;
        ClearWorkspaceControls();
        workspace.Controls.Add(new LoadingSkeletonPanel { Caption = $"Cargando {PageTitle(page)}" });
    }

    private void UpdateSidebarSelection()
    {
        foreach (var kv in navButtons)
        {
            bool selected = string.Equals(kv.Key, currentPage, StringComparison.OrdinalIgnoreCase);
            kv.Value.SetActive(selected);
        }

        appNavigationBar?.SetActivePage(currentPage);

        SidebarModuleGroup? activeGroup = null;
        foreach (var group in navGroups)
        {
            group.SetActivePage(currentPage);
            if (group.ContainsPage(currentPage))
                activeGroup = group;
        }

        if (activeGroup != null && !activeGroup.IsExpanded)
        {
            activeGroup.SetExpanded(true);
            _prefs.SidebarGroupsExpanded[activeGroup.GroupKey] = true;
            UserPreferencesStore.Save(_prefs);
        }
    }


}

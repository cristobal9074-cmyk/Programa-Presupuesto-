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
        appTitleBar = shell.TitleBar;
        main = shell.Main;
        sidebar = shell.Sidebar;

        Controls.Add(shell.Body);
        Controls.Add(appTitleBar);

        BuildCustomTitleBar();
        BuildSidebar();
        BuildMain();
    }

    private void BuildCustomTitleBar()
    {
        appTitleBar.SuspendLayout();
        appTitleBar.Controls.Clear();
        appTitleBar.BackColor = AppTheme.SidebarDark;
        appTitleBar.Height = AppTheme.Metrics.TitleBarHeight;

        var controls = new Panel
        {
            Dock = DockStyle.Right,
            Width = 226,
            BackColor = AppTheme.SidebarDark
        };

        lblTitleBarAlerts = TitleBarButton("Alertas", "Centro de notificaciones");
        lblTitleBarAlerts.Width = 76;
        lblTitleBarAlerts.Click += (_, _) => ShowNotificationsFlyout();
        SetContextualToolTip(lblTitleBarAlerts, "Centro de notificaciones: alertas, autoguardados y eventos del workflow.");

        var btnClose = TitleBarButton("\uE8BB", "Cerrar");
        btnClose.MouseEnter += (_, _) => btnClose.BackColor = Color.FromArgb(232, 17, 35);
        btnClose.MouseLeave += (_, _) => btnClose.BackColor = AppTheme.SidebarDark;
        btnClose.Click += (_, _) => Close();

        lblTitleBarMaximize = TitleBarButton(WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922", "Maximizar / restaurar");
        lblTitleBarMaximize.Click += (_, _) => ToggleCustomWindowState();

        var btnMinimize = TitleBarButton("\uE921", "Minimizar");
        btnMinimize.Click += (_, _) => WindowState = FormWindowState.Minimized;

        controls.Controls.Add(btnClose);
        controls.Controls.Add(lblTitleBarMaximize);
        controls.Controls.Add(btnMinimize);
        controls.Controls.Add(lblTitleBarAlerts);

        var titleArea = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SidebarDark
        };

        var logo = BuildCorporateTitleBarLogoControl();

        var appName = new Label
        {
            Dock = DockStyle.Left,
            Width = 232,
            Text = "Presupuesto Eléctrico PRO",
            ForeColor = Color.White,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.SidebarDark
        };

        lblTitleBarProject = new Label
        {
            Dock = DockStyle.Fill,
            Text = "",
            ForeColor = AppTheme.SidebarText,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.SidebarDark,
            Padding = AppTheme.Pad(10, 0, 0, 0)
        };

        titleArea.Controls.Add(lblTitleBarProject);
        titleArea.Controls.Add(appName);
        titleArea.Controls.Add(logo);

        AttachTitleBarDrag(appTitleBar);
        AttachTitleBarDrag(titleArea);
        AttachTitleBarDrag(logo);
        AttachTitleBarDrag(appName);
        AttachTitleBarDrag(lblTitleBarProject);

        appTitleBar.Controls.Add(titleArea);
        appTitleBar.Controls.Add(controls);
        appTitleBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(40, AppTheme.SidebarAccent));
            e.Graphics.DrawLine(pen, 0, appTitleBar.Height - 1, appTitleBar.Width, appTitleBar.Height - 1);
        };

        appTitleBar.ResumeLayout(true);
        UpdateCustomTitleBarState();
    }

    private Label TitleBarButton(string glyph, string accessibleName)
    {
        var btn = new Label
        {
            Dock = DockStyle.Right,
            Width = 48,
            Text = glyph,
            ForeColor = Color.White,
            Font = glyph.Length > 2 ? AppTheme.Fonts.Table(FontStyle.Bold) : AppTheme.Fonts.Icon(10.5F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = AppTheme.SidebarDark,
            Cursor = Cursors.Hand,
            AccessibleName = accessibleName
        };

        btn.MouseEnter += (_, _) =>
        {
            if (accessibleName != "Cerrar")
                btn.BackColor = AppTheme.SidebarHover;
        };
        btn.MouseLeave += (_, _) =>
        {
            if (accessibleName != "Cerrar")
                btn.BackColor = AppTheme.SidebarDark;
        };

        return btn;
    }

    private void AttachTitleBarDrag(Control control)
    {
        control.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || appTitleBar == null || !appTitleBar.Visible) return;
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        };

        control.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                ToggleCustomWindowState();
        };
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
        // Hist.: si algún host devuelve la barra nativa de Windows, la barra custom
        // deja de ocupar espacio. En el modo normal de la app (FormBorderStyle.None)
        // se mantiene una titlebar compacta de 34px.
        if (appTitleBar != null && !appTitleBar.IsDisposed)
        {
            bool useCustomChrome = FormBorderStyle == FormBorderStyle.None;
            appTitleBar.Visible = useCustomChrome;
            appTitleBar.Height = useCustomChrome ? AppTheme.Metrics.TitleBarHeight : 0;
        }

        if (lblTitleBarMaximize != null)
            lblTitleBarMaximize.Text = WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922";

        if (lblTitleBarProject != null)
        {
            string client = string.IsNullOrWhiteSpace(currentClientName) ? "Cliente sin nombre" : currentClientName.Trim();
            lblTitleBarProject.Text = $"{ProjectTitle()}  |  {client}  |  Moneda {ProjectCurrencyLabel()}";
        }

        UpdateSidebarProjectCard();
    }

    private void BuildSidebar()
    {
        sidebar.SuspendLayout();
        sidebar.Controls.Clear();
        navButtons.Clear();
        topNavTabs.Clear();
        topNavBadgeDots.Clear();
        navGroups.Clear();
        sidebar.BackColor = AppTheme.SidebarDark;
        InstallConnectivityStatusUpdates();

        if (sidebar.Dock == DockStyle.Top)
        {
            BuildTopNavigationBar();
            ApplySidebarCompactMode();
            UpdateSidebarSelection();
            UpdateAlertIndicators();
            sidebar.ResumeLayout(true);
            return;
        }

    }

    private void BuildTopNavigationBar()
    {
        sidebar.BackColor = AppTheme.Panel;
        sidebar.Height = 174;
        sidebarProjectCard = null;
        lblSidebarFooter = null;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.Controls.Add(root);

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Padding = AppTheme.Pad(20, 10, 16, 8),
            Margin = AppTheme.Pad(0)
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 296));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 432));
        root.Controls.Add(top, 0, 0);

        top.Controls.Add(BuildTopNavigationBrand(), 0, 0);
        top.Controls.Add(BuildTopProjectStrip(), 1, 0);
        top.Controls.Add(BuildTopNavigationActions(), 2, 0);

        var tabs = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(20, 9, 20, 7),
            Margin = AppTheme.Pad(0)
        };
        tabs.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Border);
            e.Graphics.DrawLine(pen, 0, 0, tabs.Width, 0);
            e.Graphics.DrawLine(pen, 0, tabs.Height - 1, tabs.Width, tabs.Height - 1);
        };

        AddTopNavigationTab(tabs, "Proyecto",   "", "Proyecto",      120);
        AddTopNavigationTab(tabs, "Itemizado",  "", "Itemizado",     130);
        AddTopNavigationTab(tabs, "Cubicación", "", "Cubicacion",    148);
        AddTopNavigationTab(tabs, "Costos",     "", "HojaCosto",     112);
        AddTopNavigationTab(tabs, "Revisión",   "", "RevisionFinal", 120);
        AddTopNavigationTab(tabs, "Exportar",   "", "Exportar",      120);
        root.Controls.Add(tabs, 0, 1);

        root.Controls.Add(BuildWorkflowBar(), 0, 2);
    }

    private Control BuildTopNavigationBrand()
    {
        var brand = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };

        var logoBox = new Panel
        {
            Dock = DockStyle.Left,
            Width = 50,
            BackColor = Color.Transparent
        };
        logoBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 3, 40, 40);
            using var path = AppTheme.RoundedRect(rect, 13);
            using var brush = new LinearGradientBrush(rect, Color.FromArgb(15, 111, 214), Color.FromArgb(11, 36, 66), 135F);
            e.Graphics.FillPath(brush, path);
            TextRenderer.DrawText(e.Graphics, "PE", AppTheme.Fonts.Body(FontStyle.Bold), rect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        var title = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        title.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        title.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        title.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Presupuesto Eléctrico PRO",
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        }, 0, 0);
        title.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Software profesional de presupuestos",
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            UseMnemonic = false
        }, 0, 1);

        brand.Controls.Add(title);
        brand.Controls.Add(logoBox);
        return brand;
    }

    private Control BuildTopProjectStrip()
    {
        var strip = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 251, 255),
            Padding = AppTheme.Pad(8, 4, 8, 4),
            Margin = AppTheme.Pad(4, 0, 10, 0)
        };
        strip.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, strip.Width - 1, strip.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 14);
            using var fill = new SolidBrush(strip.BackColor);
            using var border = new Pen(Color.FromArgb(216, 226, 239));
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        // KPIs en vivo (solo lectura).
        CostBreakdown? cost = null;
        try { cost = GetCachedBudgetCostBreakdown(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Shell: cálculo de KPIs de cabecera: {ex.Message}"); }
        string Uf(decimal v) => v.ToString("#,0", CultureInfo.CurrentCulture) + " UF";
        flow.Controls.Add(TopChip("Total venta", cost != null ? Uf(cost.TotalVentaUf) : "—", AppTheme.Blue, null));
        flow.Controls.Add(TopChip("Costo directo", cost != null ? Uf(cost.CostoDirectoUf) : "—", Color.FromArgb(30, 41, 59), null));
        flow.Controls.Add(TopChip("Margen", cost != null ? cost.MargenRealPct.ToString("0.#", CultureInfo.CurrentCulture) + "%" : "—", AppTheme.Green, null));

        flow.Controls.Add(TopStripDivider());

        // Parámetros editables inline (clic en el dato).
        flow.Controls.Add(TopChip("Estado", currentBudgetStatus, AppTheme.Green, c => ShowBudgetStatusMenu(c)));
        flow.Controls.Add(TopChip("Valor UF", valorUfClp > 0 ? valorUfClp.ToString("#,0", CultureInfo.CurrentCulture) : "Configurar", Color.FromArgb(30, 41, 59),
            c => InlineEditDecimal(c, "Valor UF (CLP)", valorUfClp, v => valorUfClp = v)));
        flow.Controls.Add(TopChip("GG %", gastosGeneralesPct.ToString("0.#", CultureInfo.CurrentCulture) + "%", Color.FromArgb(30, 41, 59),
            c => InlineEditDecimal(c, "Gastos generales %", gastosGeneralesPct, v => gastosGeneralesPct = v)));
        flow.Controls.Add(TopChip("Utilidad %", utilidadPct.ToString("0.#", CultureInfo.CurrentCulture) + "%", Color.FromArgb(30, 41, 59),
            c => InlineEditDecimal(c, "Utilidad %", utilidadPct, v => utilidadPct = v)));

        flow.Controls.Add(TopStripDivider());

        // Selector de versión.
        flow.Controls.Add(TopChip("Versión", ActiveVersionLabel(), AppTheme.Navy, _ => Navigate("Versiones")));

        strip.Controls.Add(flow);
        return strip;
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

    // Chip de la barra superior: etiqueta arriba, valor abajo. Si onClick != null es editable.
    private Control TopChip(string label, string value, Color valueColor, Action<Control>? onClick)
    {
        var labelFont = AppTheme.Fonts.Micro(FontStyle.Bold);
        var valueFont = AppTheme.Fonts.Caption(FontStyle.Bold);
        bool clickable = onClick != null;
        int textW = Math.Max(TextRenderer.MeasureText(label, labelFont).Width, TextRenderer.MeasureText(value, valueFont).Width);
        int w = Math.Max(58, textW + (clickable ? 26 : 16));
        bool hover = false;

        var chip = new SmoothPanel
        {
            Width = w,
            Height = 44,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0, 1, 5, 1),
            Cursor = clickable ? Cursors.Hand : Cursors.Default
        };
        chip.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, chip.Width - 1, chip.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 9);
            Color bg = !clickable ? Color.FromArgb(243, 247, 252) : (hover ? AppTheme.InfoSoft : Color.White);
            using var fill = new SolidBrush(bg);
            using var border = new Pen(clickable ? Color.FromArgb(206, 219, 236) : Color.FromArgb(224, 232, 243));
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);
            TextRenderer.DrawText(e.Graphics, label, labelFont, new Rectangle(8, 5, chip.Width - 14, 13), Color.FromArgb(110, 124, 145), TextFormatFlags.Left);
            TextRenderer.DrawText(e.Graphics, value, valueFont, new Rectangle(8, 20, chip.Width - (clickable ? 22 : 14), 18), valueColor, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (clickable)
                TextRenderer.DrawText(e.Graphics, "", AppTheme.Fonts.Icon(7F, FontStyle.Regular), new Rectangle(chip.Width - 16, 0, 13, chip.Height), Color.FromArgb(150, 162, 180), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        if (clickable)
        {
            chip.Click += (_, _) => onClick!(chip);
            chip.MouseEnter += (_, _) => { hover = true; chip.Invalidate(); };
            chip.MouseLeave += (_, _) => { hover = false; chip.Invalidate(); };
        }
        return chip;
    }

    private Control TopStripDivider()
    {
        var d = new Panel { Width = 9, Height = 44, BackColor = Color.Transparent, Margin = AppTheme.Pad(2, 0, 2, 0) };
        d.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(214, 224, 238));
            int x = d.Width / 2;
            e.Graphics.DrawLine(pen, x, 8, x, d.Height - 8);
        };
        return d;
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

    private Control TopMetaBlock(string label, string value)
    {
        var block = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        block.RowStyles.Add(new RowStyle(SizeType.Absolute, 16));
        block.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        block.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = label,
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        }, 0, 0);
        block.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = string.IsNullOrWhiteSpace(value) ? "-" : value,
            ForeColor = string.Equals(label, "Estado", StringComparison.OrdinalIgnoreCase) ? AppTheme.Green : Color.FromArgb(15, 23, 42),
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        }, 0, 1);
        return block;
    }

    private Control BuildTopNavigationActions()
    {
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 3, 0, 0),
            Margin = AppTheme.Pad(0)
        };

        lblSidebarAlertBadge = new Label
        {
            Width = 42,
            Height = 34,
            Text = "0",
            Visible = false,
            BackColor = AppTheme.Red,
            ForeColor = Color.White,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(6, 0, 0, 0)
        };
        lblSidebarAlertBadge.Click += (_, _) => ShowAlertsPanel();
        SetContextualToolTip(lblSidebarAlertBadge, "Alertas activas del presupuesto. Haz clic para revisar.");

        // Ribbon de comandos (flujo derecha→izquierda: el primero agregado queda más a la derecha).
        actions.Controls.Add(lblSidebarAlertBadge);
        actions.Controls.Add(TopRibbonButton("", "Configuración y preferencias", () => Navigate("Preferencias")));
        actions.Controls.Add(TopRibbonButton("", "Buscar / ir a (Ctrl+K)", ShowGlobalCommandPalette));
        actions.Controls.Add(TopRibbonSeparator());
        actions.Controls.Add(TopRibbonButton("", "Exportar (Excel / PDF / Word)", () => Navigate("Exportar")));
        actions.Controls.Add(TopRibbonButton("", "Recalcular presupuesto", RecalculateBudgetNow));
        actions.Controls.Add(TopRibbonSeparator());
        actions.Controls.Add(TopRibbonButton("", "Proyectos recientes", ShowProjectSwitcherFlyout));
        actions.Controls.Add(TopRibbonButton("", "Abrir proyecto", () => LoadProjectWithDialog()));
        actions.Controls.Add(TopRibbonButton("", "Nuevo proyecto", () => StartNewProjectWizardFromCenter()));
        actions.Controls.Add(TopRibbonButton("", "Rehacer (Ctrl+Y)", RedoLastAction));
        actions.Controls.Add(TopRibbonButton("", "Deshacer (Ctrl+Z)", UndoLastAction));
        actions.Controls.Add(TopRibbonPrimary("", "Guardar", "Guardar proyecto (Ctrl+S)", () => SaveProjectWithDialog(false)));
        return actions;
    }

    // Botón de comando ico-only del ribbon superior.
    private static string RibbonGlyphFor(string tip)
    {
        string t = (tip ?? "").ToLowerInvariant();
        if (t.StartsWith("config")) return "";       // Settings
        if (t.StartsWith("buscar")) return "";       // Search
        if (t.StartsWith("exportar")) return "";     // Export/Share
        if (t.StartsWith("recalcular")) return "";   // Refresh
        if (t.StartsWith("proyectos")) return "";   // Recent
        if (t.StartsWith("abrir")) return "";        // OpenFile
        if (t.StartsWith("nuevo")) return "";        // Add
        if (t.StartsWith("rehacer")) return "";      // Redo
        if (t.StartsWith("deshacer")) return "";     // Undo
        if (t.StartsWith("guardar")) return "";      // Save
        return "";
    }

    private Control TopRibbonButton(string glyph, string tip, Action onClick)
    {
        bool hover = false;
        string g = RibbonGlyphFor(tip);
        var b = new SmoothPanel
        {
            Width = 36,
            Height = 34,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(2, 3, 0, 0),
            Cursor = Cursors.Hand
        };
        b.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 9);
            if (hover)
            {
                using var f = new SolidBrush(AppTheme.InfoSoft);
                e.Graphics.FillPath(f, path);
            }
            TextRenderer.DrawText(e.Graphics, g, AppTheme.Fonts.Icon(11F, FontStyle.Regular), rect, Color.FromArgb(40, 52, 70), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        b.Click += (_, _) => onClick();
        b.MouseEnter += (_, _) => { hover = true; b.Invalidate(); };
        b.MouseLeave += (_, _) => { hover = false; b.Invalidate(); };
        SetContextualToolTip(b, tip);
        return b;
    }

    // Botón primario (Guardar) con texto, en navy.
    private Control TopRibbonPrimary(string glyph, string text, string tip, Action onClick)
    {
        bool hover = false;
        var b = new SmoothPanel
        {
            Width = 96,
            Height = 34,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(2, 3, 4, 0),
            Cursor = Cursors.Hand
        };
        b.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, b.Width - 1, b.Height - 1);
            using var path = AppTheme.RoundedRect(rect, 9);
            using var f = new SolidBrush(hover ? AppTheme.Blue : AppTheme.Navy);
            e.Graphics.FillPath(f, path);
            TextRenderer.DrawText(e.Graphics, RibbonGlyphFor("guardar"), AppTheme.Fonts.Icon(11F, FontStyle.Regular), new Rectangle(10, 0, 18, b.Height), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, text, AppTheme.Fonts.Caption(FontStyle.Bold), new Rectangle(30, 0, b.Width - 34, b.Height), Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };
        b.Click += (_, _) => onClick();
        b.MouseEnter += (_, _) => { hover = true; b.Invalidate(); };
        b.MouseLeave += (_, _) => { hover = false; b.Invalidate(); };
        SetContextualToolTip(b, tip);
        return b;
    }

    private Control TopRibbonSeparator()
    {
        var s = new Panel { Width = 9, Height = 34, BackColor = Color.Transparent, Margin = AppTheme.Pad(3, 3, 0, 0) };
        s.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(210, 221, 236));
            int x = s.Width / 2;
            e.Graphics.DrawLine(pen, x, 7, x, s.Height - 7);
        };
        return s;
    }

    private void AddTopNavigationTab(FlowLayoutPanel host, string title, string icon, string page, int width)
    {
        var tab = new SmoothPanel
        {
            Width = width,
            Height = 38,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 6, 0),
            Padding = AppTheme.Pad(8, 0, 8, 0),
            Cursor = Cursors.Hand,
            Tag = page
        };
        tab.Paint += (_, e) => PaintTopNavigationTab(tab, e.Graphics);

        var iconLabel = new Label
        {
            Dock = DockStyle.Left,
            Width = 22,
            Text = icon,
            ForeColor = Color.FromArgb(51, 65, 85),
            Font = AppTheme.Fonts.Icon(12F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand
        };
        var titleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            Cursor = Cursors.Hand,
            UseMnemonic = false
        };
        void ClickTab(object? _, EventArgs __) => Navigate(page);
        tab.Click += ClickTab;
        iconLabel.Click += ClickTab;
        titleLabel.Click += ClickTab;
        tab.MouseEnter += (_, _) =>
        {
            if (!IsTopNavigationTabActive(tab))
            {
                tab.BackColor = AppTheme.InfoSoft;
                tab.Invalidate();
            }
        };
        tab.MouseLeave += (_, _) =>
        {
            if (!IsTopNavigationTabActive(tab))
            {
                tab.BackColor = AppTheme.Panel;
                tab.Invalidate();
            }
        };
        var badgeDot = new Label
        {
            AutoSize = false,
            Width = 8,
            Height = 8,
            BackColor = AppTheme.Orange,
            Visible = false,
            Cursor = Cursors.Hand
        };
        badgeDot.Click += ClickTab;
        tab.Controls.Add(titleLabel);
        tab.Controls.Add(iconLabel);
        tab.Controls.Add(badgeDot);
        badgeDot.BringToFront();
        tab.Paint += (_, e) =>
        {
            if (badgeDot.Visible)
                badgeDot.Location = new System.Drawing.Point(tab.Width - 10, 6);
        };
        topNavTabs[page] = tab;
        topNavBadgeDots[page] = badgeDot;
        host.Controls.Add(tab);
    }

    private bool IsTopNavigationTabActive(Control tab)
        => tab.Tag is string page && string.Equals(page, currentPage, StringComparison.OrdinalIgnoreCase);

    private void PaintTopNavigationTab(Control tab, Graphics graphics)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        bool active = IsTopNavigationTabActive(tab);
        // Hist.: colores theme-aware. Antes este Paint forzaba el texto a un navy fijo
        // (#0F172A) en cada repintado, lo que dejaba las pestañas ilegibles en modo oscuro.
        Color fill = active ? AppTheme.InfoSoft : tab.BackColor;
        Color borderColor = active ? AppTheme.Blue : Color.Transparent;
        var rect = new Rectangle(0, 0, tab.Width - 1, tab.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 12);
        using var fillBrush = new SolidBrush(fill);
        graphics.FillPath(fillBrush, path);
        if (active)
        {
            using var border = new Pen(borderColor);
            graphics.DrawPath(border, path);
            using var underline = new SolidBrush(AppTheme.Blue);
            graphics.FillRectangle(underline, 10, tab.Height - 3, tab.Width - 20, 3);
        }

        foreach (Control child in tab.Controls)
        {
            child.ForeColor = active ? AppTheme.Blue : AppTheme.TextDark;
        }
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
        main.Resize += (_, _) => LayoutToastCards();

        // Registra AppToast para que cualquier capa de la app pueda disparar notificaciones
        // sin depender de WinForms. Info/Success/Warning van al toast; Error sigue como diálogo.
        AppToast.Register((msg, kind) =>
        {
            if (main == null || main.IsDisposed || !main.IsHandleCreated) return;
            var toastKind = kind switch
            {
                AppToastKind.Success => ToastKind.Success,
                AppToastKind.Warning => ToastKind.Warning,
                AppToastKind.Error   => ToastKind.Error,
                _                    => ToastKind.Info
            };
            void Show() => ShowToast(msg, kind: toastKind);
            if (main.InvokeRequired) main.BeginInvoke(Show);
            else Show();
        });

        BuildPageHeader();
        ApplyCurrentVisualTheme(main);
        UpdateModernStatusBar("Listo", "Sistema preparado");
    }

    private Panel BuildModernStatusBar()
    {
        var bar = new SmoothPanel
        {
            Dock = DockStyle.Bottom,
            // Hist.: altura oficial de barra de estado. La de 32px recortaba los pills
            // (conexión, versión, autoguardado) en pantallas con escalado (125%+).
            Height = AppTheme.Metrics.StatusBarHeight,
            MinimumSize = new Size(0, AppTheme.Metrics.StatusBarHeight),
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(12, 3, 12, 3)
        };
        bar.Paint += (_, e) =>
        {
            e.Graphics.Clear(AppTheme.Panel);
            using var pen = new Pen(AppTheme.Border);
            e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0);
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };

        // Hist.: columnas responsivas, sin anchos absolutos que corten el presupuesto
        // en ventanas pequeñas.
        ShellLayoutPolicy.ConfigureStatusBarColumns(layout);

        // Hist.: la única fila debe LLENAR la altura de la barra. Sin RowStyle quedaba en
        // AutoSize y crecía hasta la altura preferida del pill más alto, desbordando la barra
        // (las pastillas quedaban recortadas por abajo).
        layout.RowStyles.Clear();
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var statusCapsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0),
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 0, AppTheme.SpaceMD, 0)
        };
        statusCapsule.Paint += (_, e) => DrawStatusCapsule(statusCapsule, e.Graphics, AppTheme.Panel, AppTheme.Border);

        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        lblStatusDot = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(18, 0),
            Text = "",
            ForeColor = AppTheme.Green,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = AppTheme.Panel
        };

        status = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "Listo"
        };
        statusLayout.Controls.Add(lblStatusDot, 0, 0);
        statusLayout.Controls.Add(status, 1, 0);
        statusCapsule.Controls.Add(statusLayout);

        var budgetCapsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(3, 0, 6, 0),
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 0, AppTheme.SpaceSM, 0)
        };
        budgetCapsule.Paint += (_, e) => DrawStatusCapsule(budgetCapsule, e.Graphics, AppTheme.Panel, AppTheme.Border);

        var budgetLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        budgetLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        budgetLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        pillBudgetStatus = new StatusPill
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(96, 0),
            Margin = AppTheme.Pad(0, 1, AppTheme.SpaceSM, 1),
            BackColor = AppTheme.Panel
        };
        pillBudgetStatus.SetStatus(currentBudgetStatus);
        pillBudgetStatus.Click += (_, _) => ShowBudgetStatusMenu(pillBudgetStatus);

        lblStatusBudget = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "Total 0,000 UF · guardado"
        };
        budgetLayout.Controls.Add(pillBudgetStatus, 0, 0);
        budgetLayout.Controls.Add(lblStatusBudget, 1, 0);
        budgetCapsule.Controls.Add(budgetLayout);

        var notificationCapsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(3, 0, 6, 0),
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 0, AppTheme.SpaceSM, 0)
        };
        notificationCapsule.Paint += (_, e) => DrawStatusCapsule(notificationCapsule, e.Graphics, AppTheme.Panel, AppTheme.Blue);

        var notificationLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        notificationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        notificationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var bell = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(24, 0),
            Text = "",
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            ForeColor = AppTheme.Blue,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.MiddleCenter
        };

        btnStatusAlerts = new Button
        {
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            Text = "Alertas 0",
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Blue,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(0, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        btnStatusAlerts.FlatAppearance.BorderSize = 0;
        btnStatusAlerts.FlatAppearance.MouseOverBackColor = AppTheme.LightBlue;
        btnStatusAlerts.Click += (_, _) => ShowAlertsPanel();
        notificationLayout.Controls.Add(bell, 0, 0);
        notificationLayout.Controls.Add(btnStatusAlerts, 1, 0);
        notificationCapsule.Controls.Add(notificationLayout);

        var systemCapsule = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            MinimumSize = new Size(148, 0),
            Margin = AppTheme.Pad(3, 0, 0, 0),
            Padding = AppTheme.Pad(AppTheme.SpaceSM, 0, AppTheme.SpaceMD, 0)
        };
        systemCapsule.Paint += (_, e) => DrawStatusCapsule(systemCapsule, e.Graphics, AppTheme.Panel, AppTheme.Border);

        var systemLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        systemLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        systemLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        lblStatusConnectivity = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomRight,
            AutoEllipsis = true,
            Text = GetConnectivityStatusLabel()
        };

        lblStatusVersion = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(),
            TextAlign = ContentAlignment.TopRight,
            AutoEllipsis = true,
            Text = GetProductVersionLabel()
        };
        systemLayout.Controls.Add(lblStatusConnectivity, 0, 0);
        systemLayout.Controls.Add(lblStatusVersion, 0, 1);
        systemCapsule.Controls.Add(systemLayout);

        layout.Controls.Add(statusCapsule, 0, 0);
        layout.Controls.Add(budgetCapsule, 1, 0);
        layout.Controls.Add(notificationCapsule, 2, 0);
        layout.Controls.Add(systemCapsule, 3, 0);

        bar.Controls.Add(layout);
        return bar;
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
            if (lblStatusConnectivity != null && !lblStatusConnectivity.IsDisposed)
            {
                string text = GetConnectivityStatusLabel();
                lblStatusConnectivity.Text = text;
                lblStatusConnectivity.ForeColor = text.StartsWith("Red conectada", StringComparison.OrdinalIgnoreCase) ? AppTheme.Green : AppTheme.Orange;
            }

            if (lblStatusVersion != null && !lblStatusVersion.IsDisposed)
                lblStatusVersion.Text = GetProductVersionLabel();
        }
        catch
        {
        }
    }

    private void UpdateModernStatusBar(string state, string detail = "", Color? dotColor = null)
    {
        try
        {
            if (status != null && !status.IsDisposed)
            {
                string project = ProjectTitle();
                status.Text = string.IsNullOrWhiteSpace(detail)
                    ? $"{state} · {project}"
                    : $"{state} · {detail} · {project}";
            }

            if (lblStatusDot != null && !lblStatusDot.IsDisposed)
                lblStatusDot.ForeColor = dotColor ?? AppTheme.Green;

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
            if (lblStatusAutosave == null || lblStatusAutosave.IsDisposed) return;

            if (hasUnsavedChanges)
            {
                lblStatusAutosave.SetState(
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
                lblStatusAutosave.SetState(
                    "Preparado",
                    Color.FromArgb(241, 245, 249),
                    Color.FromArgb(160, 174, 192),
                    Color.FromArgb(71, 85, 105));
            }
            else
            {
                lblStatusAutosave.SetState(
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
            if (pillBudgetStatus != null && !pillBudgetStatus.IsDisposed)
                pillBudgetStatus.SetStatus(currentBudgetStatus);

            if (lblStatusBudget == null || lblStatusBudget.IsDisposed) return;

            string savedState = hasUnsavedChanges ? "sin guardar" : "guardado";
            var totals = GetProjectTotals();
            lblStatusBudget.Text = $"Total {totals.Total:N3} UF · {savedState}";

            if (lblStatusDot != null && !lblStatusDot.IsDisposed)
                lblStatusDot.ForeColor = hasUnsavedChanges ? AppTheme.Orange : AppTheme.Green;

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
            "Buscador" => "Materiales",
            "ListaCompra" => "Materiales > Lista de compra",
            "AuditoriaPrecios" => "Materiales > Auditoria",
            "HojaCosto" => "APU",
            "RevisionFinal" => "Revisión",
            "OrdenesCambio" => "Ordenes de cambio",
            "AnalisisPro" => "Resumen > Análisis",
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
            string tab = MaterialesTabTitle(materialesActiveTab);
            if (!string.IsNullOrWhiteSpace(materialGridFilter) && string.Equals(materialesActiveTab, "Catalogo", StringComparison.OrdinalIgnoreCase))
                return $"{tab} · Búsqueda: {materialGridFilter.Trim()}";

            return tab;
        }

        if (string.Equals(page, "Dashboard", StringComparison.OrdinalIgnoreCase) && string.Equals(dashboardActivePanel, "Sensibilidad", StringComparison.OrdinalIgnoreCase))
            return "Sensibilidad";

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
                AddToolbarButton(flow, "Nueva", 92, () => { PushUndoPoint("Nueva partida desde toolbar"); AddItemizadoBelow("NUEVA PARTIDA", "GL"); }, primary: false);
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
                AddToolbarButton(flow, "Enviar a presupuesto", 168, SendCubicacionSCToBudget, primary: true);
                AddToolbarButton(flow, "Cubicación", 104, () => Navigate("Cubicacion"), primary: false);
                break;

            case "Buscador":
                AddToolbarButton(flow, "Importar", 104, ImportMaterialesFromExcel, primary: true);
                AddToolbarButton(flow, "Base", 86, SeedProfessionalElectricalCatalog, primary: false);
                AddToolbarButton(flow, "Actualizar", 112, () => LoadMaterialesGrid(materialGridFilter), primary: false);
                AddToolbarButton(flow, "Compra", 92, () => Navigate("ListaCompra"), primary: false);
                AddToolbarButton(flow, "Auditoría", 102, () => Navigate("AuditoriaPrecios"), primary: false);
                break;

            case "HojaCosto":
                AddToolbarButton(flow, "Revisar", 96, () => Navigate("RevisionFinal"), primary: true);
                AddToolbarButton(flow, "Materiales", 104, () => Navigate("Buscador"), primary: false);
                AddToolbarButton(flow, "Dashboard", 108, () => Navigate("Dashboard"), primary: false);
                break;

            case "RevisionFinal":
                AddToolbarButton(flow, "Actualizar", 118, () => { InvalidateFinalReviewCache(); ShowRevisionFinal(); }, primary: true);
                AddToolbarButton(flow, "Exportar", 98, () => Navigate("Exportar"), primary: false);
                break;

            case "Dashboard":
                AddToolbarButton(flow, "Actualizar KPI", 126, () => { InvalidateFinalReviewCache(); ClearWorkspaceControls(); ShowDashboard(); }, primary: true);
                if (string.Equals(dashboardActivePanel, "Sensibilidad", StringComparison.OrdinalIgnoreCase))
                    AddToolbarButton(flow, "Resumen", 102, () => Navigate("Dashboard"), primary: false);
                else
                    AddToolbarButton(flow, "Sensibilidad", 120, () => Navigate("Sensibilidad"), primary: false);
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
        string previousMaterialesTab = materialesActiveTab;
        page = NormalizeNavigationRequest(page);
        dashboardLoadCts?.Cancel();
        NavigationPage targetPage = NavigationService.FromKey(page);
        page = NavigationService.ToKey(targetPage);
        if (internalNavigation || isNavigatingPage) return;
        if (currentPage == page && workspace.Controls.Count > 0)
        {
            if (targetPage == NavigationPage.Buscador && !string.Equals(previousMaterialesTab, materialesActiveTab, StringComparison.OrdinalIgnoreCase))
            {
                BuildPageHeader();
                ClearWorkspaceControls();
                ShowBuscador();
            }
            else if (targetPage == NavigationPage.Dashboard)
            {
                BuildPageHeader();
                ClearWorkspaceControls();
                ShowDashboard();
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

        foreach (var kv in topNavTabs)
        {
            bool selected = string.Equals(kv.Key, currentPage, StringComparison.OrdinalIgnoreCase);
            kv.Value.BackColor = selected ? AppTheme.InfoSoft : AppTheme.Panel;
            kv.Value.ForeColor = AppTheme.TextDark;
            kv.Value.Invalidate(true);
        }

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

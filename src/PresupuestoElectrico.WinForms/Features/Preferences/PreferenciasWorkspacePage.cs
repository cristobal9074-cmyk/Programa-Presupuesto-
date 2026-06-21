using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class PreferenciasWorkspacePage : WorkspacePageBase
{
    private readonly PreferenciasPageDeps _deps;
    private UserPreferences Prefs => _deps.Preferences.Current;

    public override NavigationPage Page => NavigationPage.Preferencias;

    public PreferenciasWorkspacePage(PreferenciasPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
    }

    public override void OnNavigatedTo()
    {
        Controls.Clear();
        BuildContent();
    }

    private void BuildContent()
    {
        var host = _deps.Host;
        var card = BuildCard("PREFERENCIAS GLOBALES", "Apariencia, zoom, tema y comportamiento de la aplicación (no del presupuesto)");

        var zoomPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };
        var btnZoomOut = MakeDialogBtn("A−", 44);
        var lblZoomVal = new Label
        {
            Width = 58,
            TextAlign = ContentAlignment.MiddleCenter,
            Text = $"{host.CurrentFontSize:N1} pt",
            Font = AppTheme.Fonts.Body(),
            ForeColor = AppTheme.TextDark,
        };
        var btnZoomIn = MakeDialogBtn("A+", 44);
        var btnZoomDef = MakeDialogBtn("Reset", 58);
        btnZoomOut.Click += (_, _) => { host.ZoomOut(); lblZoomVal.Text = $"{host.CurrentFontSize:N1} pt"; };
        btnZoomIn.Click += (_, _) => { host.ZoomIn(); lblZoomVal.Text = $"{host.CurrentFontSize:N1} pt"; };
        btnZoomDef.Click += (_, _) => { host.ZoomReset(); lblZoomVal.Text = $"{host.CurrentFontSize:N1} pt"; };
        zoomPanel.Controls.AddRange(new Control[] { btnZoomOut, lblZoomVal, btnZoomIn, btnZoomDef });

        var cboPage = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var opt in new[] { 50, 100, 250, 500, 1000 })
            cboPage.Items.Add(opt.ToString());
        cboPage.SelectedItem = host.MaterialGridPageSize.ToString();
        if (cboPage.SelectedIndex < 0) cboPage.SelectedIndex = 2;

        var cboPage2 = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboPage2.Items.AddRange(new object[] { "Proyecto", "Itemizado", "Cubicacion", "HojaCosto", "RevisionFinal", "Exportar", "Buscador", "Plantillas", "Dashboard" });
        cboPage2.SelectedItem = Prefs.LastPage;
        if (cboPage2.SelectedIndex < 0) cboPage2.SelectedIndex = 0;

        var cboTheme = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboTheme.Items.Add("Default (azul marino)");
        cboTheme.Items.Add("Dark (modo oscuro completo)");
        cboTheme.Items.Add("Corporativo personalizable");
        cboTheme.SelectedIndex = Prefs.DarkMode || string.Equals(Prefs.ThemeName, "Dark", StringComparison.OrdinalIgnoreCase)
            ? 1
            : (Prefs.CorporateTheme?.Enabled == true || string.Equals(Prefs.ThemeName, "Corporate", StringComparison.OrdinalIgnoreCase) ? 2 : 0);
        var lblThemeNote = new Label
        {
            Text = "Tema global guardado en preferencias de usuario; el corporativo aplica colores/logo en UI y exportaciones.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Italic),
            Dock = DockStyle.Bottom,
            Height = 16,
        };
        var themePanel = new Panel { Dock = DockStyle.Fill };
        themePanel.Controls.Add(cboTheme);
        themePanel.Controls.Add(lblThemeNote);
        cboTheme.Dock = DockStyle.Top;

        var corporatePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var btnCorporateTheme = MakeDialogBtn("Editar colores / logo", 175);
        var btnReportDesigner = MakeDialogBtn("Diseñador informe", 155);
        btnCorporateTheme.Click += (_, _) => host.ShowCorporateThemeDialog();
        btnReportDesigner.Click += (_, _) => host.ShowReportDesignerDialog();
        corporatePanel.Controls.Add(btnCorporateTheme);
        corporatePanel.Controls.Add(btnReportDesigner);

        var btnLetterhead = MakeDialogBtn("Editar membrete PDF / Excel", 210);
        btnLetterhead.Click += (_, _) => ShowLetterheadDialog();

        var txtFeedUrls = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Text = string.Join(Environment.NewLine, Prefs.PriceFeedUrls ?? new()),
            Font = AppTheme.Fonts.Micro(),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            Height = 72,
        };

        var chkCompactSidebar = new CheckBox
        {
            Dock = DockStyle.Fill,
            Text = "Modo compacto: sólo íconos (56 px)",
            Checked = host.SidebarCompactMode,
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var chkExperimental = new CheckBox
        {
            Dock = DockStyle.Fill,
            Text = "Habilitar funciones experimentales (menú secundario)",
            Checked = Prefs.ExperimentalFeaturesEnabled,
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        var projectNote = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Umbrales de costo, desviación y APU se guardan en el proyecto activo, no en preferencias globales.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Italic),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        var btnProjectAlerts = MakeDialogBtn("Configurar alertas del proyecto", 220);
        btnProjectAlerts.Click += (_, _) => host.ShowProjectAlertRules();

        var btnPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel,
            WrapContents = false,
            Margin = Padding.Empty
        };
        var btnOk = ActionButton("Guardar", AppTheme.Panel, AppTheme.Navy, 100);
        var btnCancel = MakeDialogBtn("Cancelar", 90);
        btnPanel.Controls.AddRange(new Control[] { btnOk, btnCancel });

        btnCancel.Click += (_, _) => _deps.Navigation.Navigate(NavigationPage.Dashboard);
        btnOk.Click += (_, _) =>
        {
            if (int.TryParse(cboPage.SelectedItem?.ToString(), out int ps) && ps > 0)
            {
                host.MaterialGridPageSize = ps;
                Prefs.MaterialsPageSize = ps;
            }
            if (cboPage2.SelectedItem is string pg)
                Prefs.LastPage = pg;

            bool dark = cboTheme.SelectedIndex == 1;
            bool corporate = cboTheme.SelectedIndex == 2;
            Prefs.DarkMode = dark;
            Prefs.ThemeName = dark ? "Dark" : (corporate ? "Corporate" : "Default");
            Prefs.CorporateTheme ??= new CorporateThemePreferences();
            Prefs.CorporateTheme.Enabled = corporate;
            host.SidebarCompactMode = chkCompactSidebar.Checked;
            Prefs.SidebarCompactMode = host.SidebarCompactMode;
            Prefs.ExperimentalFeaturesEnabled = chkExperimental.Checked;
            host.ApplyThemeFromPreferences();
            host.ApplySidebarCompactMode();

            Prefs.FontSize = host.CurrentFontSize;
            Prefs.PriceFeedUrls = txtFeedUrls.Lines
                .Select(l => l.Trim())
                .Where(l => l.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            UserPreferencesStore.Save(Prefs);

            host.SetStatus($"Preferencias guardadas · Fuente {host.CurrentFontSize:N1} pt");
            _deps.Navigation.Navigate(NavigationPage.Dashboard);
        };

        var builder = new FormRowBuilder(220, boldLabels: true)
            .Row("Tamaño de fuente (zoom)", zoomPanel)
            .Row("Filas por página (materiales)", cboPage)
            .Row("Abrir siempre en", cboPage2)
            .Multiline("Tema", themePanel, height: 56)
            .Row("Tema corporativo", corporatePanel)
            .Row("Membrete exportaciones", btnLetterhead)
            .Row("Navegación superior", chkCompactSidebar)
            .Row("Funciones experimentales", chkExperimental)
            .Multiline("URLs de precios (una por línea)", txtFeedUrls, height: 80)
            .Row("Alertas económicas", btnProjectAlerts)
            .Multiline("", projectNote, height: 36);
        builder.FullWidth(btnPanel, height: 44);

        var table = builder.Build();
        table.BackColor = AppTheme.Panel;
        card.Controls.Add(table);
        table.BringToFront();
        Controls.Add(card);
    }

    private static Panel BuildCard(string title, string subtitle)
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(16, 56, 16, 16)
        };
        panel.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
            AppTheme.DrawElevatedCard(e.Graphics, rect, AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, panel.Width - 14), 48);
        };

        var lbl = new Label
        {
            Text = title,
            Location = new Point(18, 14),
            AutoSize = false,
            Size = new Size(520, 22),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            AutoEllipsis = true
        };
        panel.Controls.Add(lbl);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle,
                Location = new Point(18, 36),
                AutoSize = false,
                Size = new Size(520, 18),
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted,
                AutoEllipsis = true
            };
            panel.Controls.Add(sub);
            panel.Resize += (_, _) =>
            {
                lbl.Width = Math.Max(80, panel.ClientSize.Width - 36);
                sub.Width = Math.Max(80, panel.ClientSize.Width - 36);
            };
        }
        else
        {
            panel.Resize += (_, _) => lbl.Width = Math.Max(80, panel.ClientSize.Width - 36);
        }
        return panel;
    }

    private static Button MakeDialogBtn(string text, int width) => new()
    {
        Text = text,
        Width = width,
        Height = 30,
        FlatStyle = FlatStyle.Flat,
        BackColor = AppTheme.LightBlue,
        ForeColor = AppTheme.Navy,
        Font = AppTheme.Fonts.BodySmall(),
        Cursor = Cursors.Hand,
    };

    private static Button ActionButton(string text, Color back, Color fore, int width) => new()
    {
        Text = text,
        Width = width,
        Height = 32,
        FlatStyle = FlatStyle.Flat,
        BackColor = back,
        ForeColor = fore,
        Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
        Cursor = Cursors.Hand,
    };
}

using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowCorporateThemeDialog()
    {
        _prefs.CorporateTheme ??= new CorporateThemePreferences();
        var theme = _prefs.CorporateTheme;

        using var dlg = new Form
        {
            Text = "Tema corporativo",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(620, 430),
            MinimumSize = new Size(580, 390),
            BackColor = AppTheme.Panel,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 8,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        for (int i = 0; i < 7; i++) root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dlg.Controls.Add(root);

        Label L(string text) => new() { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel };
        TextBox T(string text) => new() { Dock = DockStyle.Fill, Text = text ?? "", Font = AppTheme.Fonts.Body(), BackColor = AppTheme.PanelSoft, ForeColor = AppTheme.TextDark, BorderStyle = BorderStyle.FixedSingle };

        var chkEnabled = new CheckBox { Dock = DockStyle.Fill, Text = "Usar tema corporativo", Checked = theme.Enabled, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel };
        root.Controls.Add(L("Activo"), 0, 0);
        root.Controls.Add(chkEnabled, 1, 0);
        root.SetColumnSpan(chkEnabled, 2);

        var txtName = T(theme.Name);
        var txtCompany = T(theme.CompanyName);
        var txtLogo = T(theme.LogoPath);
        var txtPrimary = T(theme.PrimaryHex);
        var txtAccent = T(theme.AccentHex);
        var txtBackground = T(theme.BackgroundHex);

        root.Controls.Add(L("Nombre tema"), 0, 1); root.Controls.Add(txtName, 1, 1); root.SetColumnSpan(txtName, 2);
        root.Controls.Add(L("Empresa"), 0, 2); root.Controls.Add(txtCompany, 1, 2); root.SetColumnSpan(txtCompany, 2);
        root.Controls.Add(L("Logo"), 0, 3); root.Controls.Add(txtLogo, 1, 3);
        var btnLogo = ActionButton("Buscar", AppTheme.Panel, AppTheme.Navy, 80);
        btnLogo.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Filter = "Imagen|*.png;*.jpg;*.jpeg;*.bmp|Todos|*.*", Title = "Seleccionar logo" };
            if (ofd.ShowDialog(dlg) == DialogResult.OK) txtLogo.Text = ofd.FileName;
        };
        root.Controls.Add(btnLogo, 2, 3);

        AddColorRow(root, 4, "Primario", txtPrimary);
        AddColorRow(root, 5, "Acento", txtAccent);
        AddColorRow(root, 6, "Fondo", txtBackground);

        var preview = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(AppTheme.SpaceMD) };
        preview.Paint += (_, e) => DrawCorporatePreview(e.Graphics, preview.ClientRectangle, txtPrimary.Text, txtAccent.Text, txtBackground.Text, txtCompany.Text);
        root.Controls.Add(preview, 0, 7);
        root.SetColumnSpan(preview, 3);
        foreach (var txt in new[] { txtPrimary, txtAccent, txtBackground, txtCompany }) txt.TextChanged += (_, _) => preview.Invalidate();

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = AppTheme.Pad(0, 6, AppTheme.SpaceMD, 6), BackColor = AppTheme.Panel };
        var ok = ActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
        dlg.Controls.Add(buttons);
        buttons.BringToFront();

        cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        ok.Click += (_, _) =>
        {
            theme.Enabled = chkEnabled.Checked;
            theme.Name = string.IsNullOrWhiteSpace(txtName.Text) ? "Corporativo" : txtName.Text.Trim();
            theme.CompanyName = string.IsNullOrWhiteSpace(txtCompany.Text) ? _prefs.LetterheadCompanyName : txtCompany.Text.Trim();
            theme.LogoPath = txtLogo.Text.Trim();
            theme.PrimaryHex = NormalizeThemeHex(txtPrimary.Text, "#0C3B5E");
            theme.AccentHex = NormalizeThemeHex(txtAccent.Text, "#0F6CBD");
            theme.BackgroundHex = NormalizeThemeHex(txtBackground.Text, "#F7F9FC");
            _prefs.ThemeName = theme.Enabled ? "Corporate" : (_prefs.DarkMode ? "Dark" : "Default");
            UserPreferencesStore.Save(_prefs);
            ApplyThemeFromPreferences();
            RefreshChrome();
            RebuildCurrentPageAfterHistory();
            status.Text = theme.Enabled ? "Tema corporativo aplicado." : "Tema corporativo desactivado.";
            dlg.DialogResult = DialogResult.OK;
        };

        dlg.ShowDialog(this);
    }

    private void AddColorRow(TableLayoutPanel root, int row, string label, TextBox textBox)
    {
        root.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel }, 0, row);
        root.Controls.Add(textBox, 1, row);
        var btn = ActionButton("Color", AppTheme.Panel, AppTheme.Navy, 80);
        btn.Click += (_, _) =>
        {
            using var cd = new ColorDialog { Color = AppTheme.ParseHexColor(textBox.Text, AppTheme.Blue), FullOpen = true };
            if (cd.ShowDialog() == DialogResult.OK) textBox.Text = AppTheme.ToHex(cd.Color);
        };
        root.Controls.Add(btn, 2, row);
    }

    private static string NormalizeThemeHex(string? value, string fallback)
    {
        var color = AppTheme.ParseHexColor(value, AppTheme.ParseHexColor(fallback, Color.FromArgb(15, 42, 82)));
        return AppTheme.ToHex(color);
    }

    private void DrawCorporatePreview(Graphics g, Rectangle bounds, string primaryHex, string accentHex, string backgroundHex, string company)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Color primary = AppTheme.ParseHexColor(primaryHex, AppTheme.Navy);
        Color accent = AppTheme.ParseHexColor(accentHex, AppTheme.Blue);
        Color bg = AppTheme.ParseHexColor(backgroundHex, AppTheme.Bg);
        using var bgBrush = new SolidBrush(bg);
        using var primaryBrush = new SolidBrush(primary);
        using var accentBrush = new SolidBrush(accent);
        using var white = new SolidBrush(AppTheme.Panel);
        g.FillRectangle(bgBrush, bounds);
        var side = new Rectangle(bounds.Left + 18, bounds.Top + 20, 150, bounds.Height - 40);
        using var sidePath = AppTheme.RoundedRect(side, AppTheme.Radius.Lg);
        g.FillPath(primaryBrush, sidePath);
        g.FillEllipse(accentBrush, side.Left + 20, side.Top + 18, 42, 42);
        g.DrawString("⚡", AppTheme.Fonts.Emoji(18), white, side.Left + 27, side.Top + 23);
        g.DrawString(company, AppTheme.Fonts.Body(FontStyle.Bold), white, new RectangleF(side.Left + 18, side.Top + 72, side.Width - 28, 46));
        var card = new Rectangle(bounds.Left + 190, bounds.Top + 28, bounds.Width - 220, Math.Max(90, bounds.Height - 56));
        AppTheme.DrawElevatedCard(g, card, AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.OnPrimary, AppTheme.Border);
        g.FillRectangle(accentBrush, card.Left + 18, card.Top + 20, 5, card.Height - 40);
        TextRenderer.DrawText(g, "Vista previa presupuesto profesional", AppTheme.Fonts.Title(FontStyle.Bold), new Rectangle(card.Left + 34, card.Top + 18, card.Width - 52, 30), primary);
        TextRenderer.DrawText(g, "Paleta aplicada a sidebar, botones, grillas y exportaciones futuras.", AppTheme.Fonts.Body(), new Rectangle(card.Left + 34, card.Top + 54, card.Width - 52, 44), AppTheme.Muted, TextFormatFlags.WordBreak);
    }

    private void ShowReportDesignerDialog()
    {
        _prefs.ReportTemplate ??= new ReportTemplatePreferences();
        using var dlg = new ReportTemplateDesignerForm(_prefs.ReportTemplate, ActionButton);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _prefs.ReportTemplate = dlg.Template;
            UserPreferencesStore.Save(_prefs);
            status.Text = $"Plantilla de informe guardada: {_prefs.ReportTemplate.TemplateName}";
        }
    }
}

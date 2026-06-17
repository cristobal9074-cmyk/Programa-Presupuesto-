using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Página de configuración de moneda y tipo de cambio.
/// Extraída de MainForm.Monedas.cs — primer ejemplo del patrón IShellHost.
/// </summary>
public sealed class MonedasPage : IAppPageRenderer
{
    private readonly IShellHost host;
    private readonly Func<bool, Task> fetchIndicators;

    public NavigationPage Page => NavigationPage.Monedas;

    public MonedasPage(IShellHost host, Func<bool, Task> fetchIndicators)
    {
        this.host = host;
        this.fetchIndicators = fetchIndicators;
    }

    public void Render()
    {
        var info = host.ProjectSession.ProjectInfo;
        var conv = host.Services.CurrencyConversion;

        var card = BuildCard();
        host.Workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 330));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root);
        root.BringToFront();

        var settings = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.FromArgb(250, 252, 255),
            Margin = AppTheme.Pad(0, 0, 12, 12)
        };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AppTheme.FormLabelColumnWidth));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        settings.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        settings.Paint += (_, e) => DrawBorder(settings, e.Graphics);
        root.Controls.Add(settings, 0, 0);

        Label L(string text) => new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = false,
            UseMnemonic = false,
            Padding = AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0)
        };
        TextBox T(string text) => new MaterialTextBox { Dock = DockStyle.Fill, Text = text, BorderStyle = BorderStyle.None };

        var cbo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cbo.Items.AddRange(new object[] { "UF", "CLP", "USD" });
        string currentCurrency = conv.NormalizeCurrency(info.MonedaPresupuesto);
        cbo.SelectedItem = currentCurrency;
        if (cbo.SelectedIndex < 0) cbo.SelectedIndex = 0;

        var txtUf = T(info.ValorUfClp > 0 ? info.ValorUfClp.ToString("N0") : "");
        var txtUsd = T(info.TipoCambioUsdClp > 0 ? info.TipoCambioUsdClp.ToString("N2") : "");
        var chkAuto = new CheckBox
        {
            Dock = DockStyle.Fill,
            Text = "Actualizar automáticamente desde internet",
            Checked = info.AutoActualizarIndicadores,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body()
        };
        var lblFecha = new Label
        {
            Dock = DockStyle.Fill,
            Text = info.FechaTipoCambio == DateTime.MinValue
                ? "Sin actualización"
                : info.FechaTipoCambio.ToString("dd-MM-yyyy HH:mm"),
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(),
            TextAlign = ContentAlignment.MiddleLeft
        };

        settings.Controls.Add(L("Moneda del presupuesto"), 0, 0);
        settings.Controls.Add(cbo, 1, 0);
        settings.Controls.Add(L("Valor UF en CLP"), 0, 1);
        settings.Controls.Add(txtUf, 1, 1);
        settings.Controls.Add(L("Dólar observado CLP"), 0, 2);
        settings.Controls.Add(txtUsd, 1, 2);
        settings.Controls.Add(L("Actualización"), 0, 3);
        settings.Controls.Add(chkAuto, 1, 3);
        settings.Controls.Add(L("Fecha indicadores"), 0, 4);
        settings.Controls.Add(lblFecha, 1, 4);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.FromArgb(250, 252, 255),
            WrapContents = false,
            Padding = AppTheme.Pad(0, AppTheme.SpaceXS, 0, 0)
        };
        var btnSave = MakeButton("Guardar moneda", AppTheme.Navy, Color.White, 145);
        var btnFetch = MakeButton("Actualizar del día", AppTheme.Orange, Color.White, 150);
        buttons.Controls.Add(btnSave);
        buttons.Controls.Add(btnFetch);
        settings.Controls.Add(buttons, 0, 5);
        settings.SetColumnSpan(buttons, 2);

        var help = new Label
        {
            Dock = DockStyle.Fill,
            Text = "UF mantiene el comportamiento histórico. CLP permite ingresar y ver precios en pesos. USD convierte equipos importados usando dólar observado. Internamente se conserva una base UF para que los proyectos antiguos sigan abriendo.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            Padding = AppTheme.Pad(0, 8, 0, 0)
        };
        settings.Controls.Add(help, 0, 6);
        settings.SetColumnSpan(help, 2);

        var totals = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0, 0, 0, 12)
        };
        totals.Paint += (_, e) => DrawBorder(totals, e.Graphics);
        root.Controls.Add(totals, 1, 0);

        void RefreshPreview()
        {
            string previewCurrency = conv.NormalizeCurrency(Convert.ToString(cbo.SelectedItem));
            decimal previewUf = ParseDecimal(txtUf.Text);
            decimal previewUsd = ParseDecimal(txtUsd.Text);
            string FormatMoney(decimal uf) =>
                conv.FormatMoneyFromUf(uf, previewCurrency, previewUf, previewUsd);

            var cost = host.GetCostBreakdown();
            totals.Text =
                $"Vista previa en {previewCurrency}\n\n" +
                $"Materiales: {FormatMoney(cost.MaterialesUf)}\n" +
                $"Mano de obra: {FormatMoney(cost.ManoObraUf)}\n" +
                $"Costo directo: {FormatMoney(cost.CostoDirectoUf)}\n" +
                $"Gastos generales: {FormatMoney(cost.GastosGeneralesUf)}\n" +
                $"Utilidad: {FormatMoney(cost.UtilidadUf)}\n" +
                $"Total venta: {FormatMoney(cost.TotalVentaUf)}\n\n" +
                $"Equivalente base: {cost.TotalVentaUf:N3} UF";
        }

        RefreshPreview();
        cbo.SelectedIndexChanged += (_, _) => RefreshPreview();
        txtUf.TextChanged += (_, _) => RefreshPreview();
        txtUsd.TextChanged += (_, _) => RefreshPreview();

        btnSave.Click += (_, _) =>
        {
            string newCurrency = conv.NormalizeCurrency(Convert.ToString(cbo.SelectedItem));
            decimal newUf = ParseDecimal(txtUf.Text);
            decimal newUsd = ParseDecimal(txtUsd.Text);

            if (newCurrency == "CLP" && newUf <= 0)
            {
                MessageBox.Show("Para usar CLP debes indicar el valor UF en CLP.", "Moneda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (newCurrency == "USD" && (newUf <= 0 || newUsd <= 0))
            {
                MessageBox.Show("Para usar USD debes indicar UF en CLP y dólar observado CLP.", "Moneda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            host.PushUndoPoint("Cambiar moneda del presupuesto");
            info.MonedaPresupuesto = newCurrency;
            info.ValorUfClp = newUf;
            info.TipoCambioUsdClp = newUsd;
            info.AutoActualizarIndicadores = chkAuto.Checked;
            if (info.FechaTipoCambio == DateTime.MinValue) info.FechaTipoCambio = DateTime.Now;
            host.MarkProjectDirty();
            host.RefreshChrome();
            host.ClearWorkspace();
            Render();
            host.SetStatus($"Moneda configurada: {conv.NormalizeCurrency(info.MonedaPresupuesto)}");
        };

        btnFetch.Click += async (_, _) =>
        {
            await fetchIndicators(true);
            txtUf.Text = info.ValorUfClp > 0 ? info.ValorUfClp.ToString("N0") : "";
            txtUsd.Text = info.TipoCambioUsdClp > 0 ? info.TipoCambioUsdClp.ToString("N2") : "";
            lblFecha.Text = info.FechaTipoCambio == DateTime.MinValue
                ? "Sin actualización"
                : info.FechaTipoCambio.ToString("dd-MM-yyyy HH:mm");
            chkAuto.Checked = info.AutoActualizarIndicadores;
            RefreshPreview();
        };

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            GridColor = AppTheme.Border,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 34,
            RowTemplate = { Height = 30 }
        };
        AppTheme.ApplyDesignSystem(grid);
        grid.Columns.Add("Concepto", "CONCEPTO");
        grid.Columns.Add("UF", "UF");
        grid.Columns.Add("CLP", "CLP");
        grid.Columns.Add("USD", "USD");
        grid.Columns[0].Width = 210;
        grid.Columns[1].Width = 130;
        grid.Columns[2].Width = 150;
        grid.Columns[3].Width = 150;
        root.Controls.Add(grid, 0, 1);
        root.SetColumnSpan(grid, 2);

        var cost2 = host.GetCostBreakdown();
        AddCompareRow(grid, info, "Materiales", cost2.MaterialesUf);
        AddCompareRow(grid, info, "Mano de obra", cost2.ManoObraUf);
        AddCompareRow(grid, info, "Costo directo", cost2.CostoDirectoUf);
        AddCompareRow(grid, info, "Gastos generales", cost2.GastosGeneralesUf);
        AddCompareRow(grid, info, "Utilidad", cost2.UtilidadUf);
        AddCompareRow(grid, info, "TOTAL VENTA", cost2.TotalVentaUf);

        AppTheme.ApplyDesignSystem(card);
    }

    // ── Helpers privados ──────────────────────────────────────────────────────

    private void AddCompareRow(DataGridView grid, ProjectInfoRow info, string concept, decimal uf)
    {
        var conv = host.Services.CurrencyConversion;
        string clp = info.ValorUfClp > 0
            ? "$ " + conv.ConvertUfToClp(uf, info.ValorUfClp).ToString("N0")
            : "Sin UF";
        string usd = (info.ValorUfClp > 0 && info.TipoCambioUsdClp > 0)
            ? "US$ " + conv.ConvertUfToUsd(uf, info.ValorUfClp, info.TipoCambioUsdClp).ToString("N2")
            : "Sin dólar";
        grid.Rows.Add(concept, uf.ToString("N3") + " UF", clp, usd);
    }

    private static Panel BuildCard()
    {
        const string title = "MONEDAS Y TIPO DE CAMBIO";
        const string subtitle = "Presupuesta en UF, CLP o USD con conversión automática de UF y dólar observado";

        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };

        var lbl = new Label
        {
            Text = title,
            Location = new Point(18, 14),
            AutoSize = false,
            Size = new Size(320, 22),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            AutoEllipsis = true
        };
        p.Controls.Add(lbl);

        var sub = new Label
        {
            Text = subtitle,
            Location = new Point(18, 36),
            AutoSize = false,
            Size = new Size(320, 18),
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = AppTheme.Muted,
            BackColor = AppTheme.Panel,
            AutoEllipsis = true
        };
        p.Controls.Add(sub);

        p.Resize += (_, _) =>
        {
            lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
            sub.Width = Math.Max(80, p.ClientSize.Width - 36);
        };

        p.Paint += (_, e) =>
        {
            using var pen = new System.Drawing.Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };

        return p;
    }

    private static Button MakeButton(string text, Color bg, Color fg, int width) =>
        new ModernActionButton
        {
            Text = text,
            Width = width,
            Height = 36,
            BackColor = bg,
            ForeColor = fg,
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceXS, 0),
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Cursor = Cursors.Hand
        };

    private static void DrawBorder(Control c, System.Drawing.Graphics g)
    {
        using var p = new System.Drawing.Pen(AppTheme.Border);
        g.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
    }

    private static decimal ParseDecimal(string value)
    {
        string text = (value ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text)) return 0m;
        text = text.Replace(" ", " ");
        bool negative = text.Contains('(') && text.Contains(')');
        text = Regex.Replace(text, @"[^0-9,\.\-]", "");
        if (string.IsNullOrWhiteSpace(text) || text == "-" || text == "." || text == ",") return 0m;
        if (text.Contains('-'))
        {
            negative = true;
            text = text.Replace("-", "");
        }
        int lastComma = text.LastIndexOf(',');
        int lastDot = text.LastIndexOf('.');
        string normalized;
        if (lastComma > lastDot)
            normalized = text.Replace(".", "").Replace(",", ".");
        else
            normalized = text.Replace(",", "");
        if (!decimal.TryParse(normalized, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out decimal result)) return 0m;
        return negative ? -result : result;
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private const string CurrencyUf = "UF";
    private const string CurrencyClp = "CLP";
    private const string CurrencyUsd = "USD";

    private string NormalizeProjectCurrency(string? currency)
    {
        return services.CurrencyConversion.NormalizeCurrency(currency);
    }

    private string ProjectCurrencyLabel()
    {
        projectCurrency = NormalizeProjectCurrency(projectCurrency);
        return projectCurrency;
    }

    private string ProjectCurrencyNumberFormat()
    {
        return services.CurrencyConversion.GetNumberFormat(ProjectCurrencyLabel());
    }

    private string CurrencyInfoShort()
    {
        string uf = valorUfClp > 0 ? $"UF {valorUfClp:N0} CLP" : "UF no configurada";
        string usd = tipoCambioUsdClp > 0 ? $"USD {tipoCambioUsdClp:N2} CLP" : "USD no configurado";
        string fecha = fechaTipoCambio == DateTime.MinValue ? "sin fecha" : fechaTipoCambio.ToString("dd-MM-yyyy HH:mm");
        return $"{ProjectCurrencyLabel()} · {uf} · {usd} · {fecha}";
    }

    private decimal ConvertUfToClp(decimal uf)
    {
        return services.CurrencyConversion.ConvertUfToClp(uf, valorUfClp);
    }

    private decimal ConvertClpToUf(decimal clp)
    {
        return services.CurrencyConversion.ConvertClpToUf(clp, valorUfClp);
    }

    private decimal ConvertUfToUsd(decimal uf)
    {
        return services.CurrencyConversion.ConvertUfToUsd(uf, valorUfClp, tipoCambioUsdClp);
    }

    private decimal ConvertUsdToUf(decimal usd)
    {
        return services.CurrencyConversion.ConvertUsdToUf(usd, valorUfClp, tipoCambioUsdClp);
    }

    private decimal ConvertUfToProjectCurrency(decimal uf)
    {
        return services.CurrencyConversion.ConvertUfToCurrency(uf, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }

    private decimal ConvertProjectCurrencyToUf(decimal value)
    {
        return services.CurrencyConversion.ConvertCurrencyToUf(value, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }

    private string FormatMoneyFromUf(decimal uf)
    {
        return services.CurrencyConversion.FormatMoneyFromUf(uf, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }

    private string FormatMoneyFromUfCompact(decimal uf)
    {
        return services.CurrencyConversion.FormatMoneyFromUfCompact(uf, ProjectCurrencyLabel(), valorUfClp, tipoCambioUsdClp);
    }


    private bool ColumnLooksUsd(List<string> headers, int column)
    {
        if (headers == null || column < 0 || column >= headers.Count) return false;
        string h = HeaderKey(headers[column]);
        if (string.IsNullOrWhiteSpace(h)) return false;
        return h.Contains("USD") || h.Contains("DOLAR") || h.Contains("DÓLAR") || h.Contains("US");
    }

    private bool EnsureUsdValueConfigured()
    {
        if (tipoCambioUsdClp > 0 && valorUfClp > 0) return true;

        if (valorUfClp <= 0 && !EnsureUfValueConfigured()) return false;

        decimal value = PromptDecimal("Dólar observado", "Ingresa el valor de 1 USD en CLP para convertir precios USD a UF:", "");
        if (value <= 0)
        {
            MessageBox.Show("Para convertir USD a UF debes ingresar un dólar observado válido.", "USD → UF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        tipoCambioUsdClp = value;
        fechaTipoCambio = DateTime.Now;
        return true;
    }

    private void ShowMonedas()
    {
        var card = CleanCard("MONEDAS Y TIPO DE CAMBIO", "Presupuesta en UF, CLP o USD con conversión automática de UF y dólar observado");
        workspace.Controls.Add(card);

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

        Label L(string text) => new Label { Dock = DockStyle.Fill, Text = text, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = false, UseMnemonic = false, Padding = AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0) };
        TextBox T(string text) => new MaterialTextBox { Dock = DockStyle.Fill, Text = text, BorderStyle = BorderStyle.None };

        var cbo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cbo.Items.AddRange(new object[] { "UF", "CLP", "USD" });
        cbo.SelectedItem = ProjectCurrencyLabel();
        if (cbo.SelectedIndex < 0) cbo.SelectedIndex = 0;

        var txtUf = T(valorUfClp > 0 ? valorUfClp.ToString("N0") : "");
        var txtUsd = T(tipoCambioUsdClp > 0 ? tipoCambioUsdClp.ToString("N2") : "");
        var chkAuto = new CheckBox { Dock = DockStyle.Fill, Text = "Actualizar automáticamente desde internet", Checked = autoActualizarIndicadores, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body() };
        var lblFecha = new Label { Dock = DockStyle.Fill, Text = fechaTipoCambio == DateTime.MinValue ? "Sin actualización" : fechaTipoCambio.ToString("dd-MM-yyyy HH:mm"), ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.Body(), TextAlign = ContentAlignment.MiddleLeft };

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

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.FromArgb(250, 252, 255), WrapContents = false, Padding = AppTheme.Pad(0, AppTheme.SpaceXS, 0, 0) };
        var btnSave = ActionButton("Guardar moneda", AppTheme.Navy, Color.White, 145);
        var btnFetch = ActionButton("Actualizar del día", AppTheme.Orange, Color.White, 150);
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
            var oldCurrency = projectCurrency;
            var oldUf = valorUfClp;
            var oldUsd = tipoCambioUsdClp;
            projectCurrency = NormalizeProjectCurrency(Convert.ToString(cbo.SelectedItem));
            valorUfClp = ParseDecimal(txtUf.Text);
            tipoCambioUsdClp = ParseDecimal(txtUsd.Text);

            var projectTotals = GetProjectTotals();
            var cost = GetCostBreakdown();
            totals.Text =
                $"Vista previa en {ProjectCurrencyLabel()}\n\n" +
                $"Materiales: {FormatMoneyFromUf(projectTotals.Material)}\n" +
                $"Mano de obra: {FormatMoneyFromUf(projectTotals.ManoObra)}\n" +
                $"Costo directo: {FormatMoneyFromUf(projectTotals.Total)}\n" +
                $"Gastos generales: {FormatMoneyFromUf(cost.GastosGenerales)}\n" +
                $"Utilidad: {FormatMoneyFromUf(cost.Utilidad)}\n" +
                $"Total venta: {FormatMoneyFromUf(cost.Venta)}\n\n" +
                $"Equivalente base: {cost.Venta:N3} UF";

            projectCurrency = oldCurrency;
            valorUfClp = oldUf;
            tipoCambioUsdClp = oldUsd;
        }

        RefreshPreview();
        cbo.SelectedIndexChanged += (_, _) => RefreshPreview();
        txtUf.TextChanged += (_, _) => RefreshPreview();
        txtUsd.TextChanged += (_, _) => RefreshPreview();

        btnSave.Click += (_, _) =>
        {
            string newCurrency = NormalizeProjectCurrency(Convert.ToString(cbo.SelectedItem));
            decimal newUf = ParseDecimal(txtUf.Text);
            decimal newUsd = ParseDecimal(txtUsd.Text);

            if (newCurrency == CurrencyClp && newUf <= 0)
            {
                MessageBox.Show("Para usar CLP debes indicar el valor UF en CLP.", "Moneda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (newCurrency == CurrencyUsd && (newUf <= 0 || newUsd <= 0))
            {
                MessageBox.Show("Para usar USD debes indicar UF en CLP y dólar observado CLP.", "Moneda", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            PushUndoPoint("Cambiar moneda del presupuesto");
            projectCurrency = newCurrency;
            valorUfClp = newUf;
            tipoCambioUsdClp = newUsd;
            autoActualizarIndicadores = chkAuto.Checked;
            if (fechaTipoCambio == DateTime.MinValue) fechaTipoCambio = DateTime.Now;
            MarkProjectDirty();
            RefreshChrome();
            ClearWorkspaceControls();
            ShowMonedas();
            status.Text = $"Moneda configurada: {ProjectCurrencyLabel()}";
        };

        btnFetch.Click += async (_, _) =>
        {
            await FetchDailyIndicatorsAsync(showUser: true);
            txtUf.Text = valorUfClp > 0 ? valorUfClp.ToString("N0") : "";
            txtUsd.Text = tipoCambioUsdClp > 0 ? tipoCambioUsdClp.ToString("N2") : "";
            lblFecha.Text = fechaTipoCambio == DateTime.MinValue ? "Sin actualización" : fechaTipoCambio.ToString("dd-MM-yyyy HH:mm");
            chkAuto.Checked = autoActualizarIndicadores;
            RefreshPreview();
        };

        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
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

        var pTotals = GetProjectTotals();
        var cTotals = GetCostBreakdown();
        AddCurrencyCompareRow(grid, "Materiales", pTotals.Material);
        AddCurrencyCompareRow(grid, "Mano de obra", pTotals.ManoObra);
        AddCurrencyCompareRow(grid, "Costo directo", pTotals.Total);
        AddCurrencyCompareRow(grid, "Gastos generales", cTotals.GastosGenerales);
        AddCurrencyCompareRow(grid, "Utilidad", cTotals.Utilidad);
        AddCurrencyCompareRow(grid, "TOTAL VENTA", cTotals.Venta);

        ApplyReadableTextLayoutTo(card);
    }

    private void AddCurrencyCompareRow(DataGridView grid, string concept, decimal uf)
    {
        string clp = valorUfClp > 0 ? "$ " + ConvertUfToClp(uf).ToString("N0") : "Sin UF";
        string usd = (valorUfClp > 0 && tipoCambioUsdClp > 0) ? "US$ " + ConvertUfToUsd(uf).ToString("N2") : "Sin dólar";
        grid.Rows.Add(concept, uf.ToString("N3") + " UF", clp, usd);
    }

    private async Task RefreshIndicatorsOnStartupAsync()
    {
        if (!autoActualizarIndicadores) return;
        if (fechaTipoCambio.Date == DateTime.Now.Date && valorUfClp > 0 && tipoCambioUsdClp > 0) return;
        await FetchDailyIndicatorsAsync(showUser: false);
    }

    private async Task FetchDailyIndicatorsAsync(bool showUser)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            using var response = await client.GetAsync("https://mindicador.cl/api");
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            decimal uf = ReadIndicatorValue(root, "uf");
            decimal usd = ReadIndicatorValue(root, "dolar");

            if (uf <= 0 || usd <= 0)
                throw new InvalidOperationException("No se encontraron los indicadores UF y dólar en la respuesta.");

            valorUfClp = uf;
            tipoCambioUsdClp = usd;
            fechaTipoCambio = DateTime.Now;
            autoActualizarIndicadores = true;
            MarkProjectDirty();

            if (showUser)
            {
                MessageBox.Show(
                    $"Indicadores actualizados correctamente.\n\nUF: {valorUfClp:N2} CLP\nDólar: {tipoCambioUsdClp:N2} CLP",
                    "Monedas",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            status.Text = $"Indicadores actualizados · UF {valorUfClp:N2} CLP · USD {tipoCambioUsdClp:N2} CLP";
        }
        catch (Exception ex)
        {
            if (showUser)
            {
                MessageBox.Show(
                    "No pude actualizar los indicadores automáticamente. Puedes ingresar UF y dólar manualmente.\n\n" + ex.Message,
                    "Monedas",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            ReportHandledException(ex, "Actualizar UF y dólar observado", showUser: false);
        }
    }

    private decimal ReadIndicatorValue(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var indicator)) return 0m;
        if (!indicator.TryGetProperty("valor", out var valueElement)) return 0m;
        if (valueElement.ValueKind == JsonValueKind.Number && valueElement.TryGetDecimal(out var value)) return value;
        if (valueElement.ValueKind == JsonValueKind.String) return ParseDecimal(valueElement.GetString() ?? "0");
        return 0m;
    }
}

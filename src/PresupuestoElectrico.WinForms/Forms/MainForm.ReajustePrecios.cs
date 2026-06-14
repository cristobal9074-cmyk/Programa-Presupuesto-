using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    // ─────────────────────────────────────────────────────────────────────
    // Hist.: reajuste polinómico de precios (revisión de precios obra pública).
    // Acceso directo: sidebar "Mediciones y pagos" y paleta de comandos.
    // ─────────────────────────────────────────────────────────────────────
    private void ShowReajustePreciosDialog()
    {
        try
        {
            using var form = new ReajustePolinomicoForm();
            form.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Reajuste polinómico", showUser: true);
        }
    }
}

/// <summary>
/// Calcula el reajuste polinómico: K = parte fija + Σ(peso · Índice_t / Índice_0)
/// y el monto reajustado = monto base × K. Equivale a la revisión de precios de
/// Presto / Arquímedes para contratos a largo plazo / obra pública.
/// </summary>
public sealed class ReajustePolinomicoForm : Form
{
    private readonly NumericUpDown numMontoBase = new()
    {
        Minimum = 0, Maximum = 1_000_000_000, DecimalPlaces = 2,
        Width = 170, ThousandsSeparator = true,
        Font = AppTheme.Fonts.Table()
    };
    private readonly NumericUpDown numParteFija = new()
    {
        Minimum = 0, Maximum = 1, DecimalPlaces = 4, Increment = 0.05m, Value = 0.15m,
        Width = 90, Font = AppTheme.Fonts.Table()
    };

    private readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = true,
        AllowUserToDeleteRows = true,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        RowHeadersVisible = false,
        BackgroundColor = AppTheme.Panel,
        BorderStyle = BorderStyle.None,
        GridColor = AppTheme.BorderSoft,
        ColumnHeadersHeight = 36,
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
    };

    private readonly Panel resultPanel = new()
    {
        Dock = DockStyle.Bottom,
        Height = 68,
        BackColor = AppTheme.PanelSoft
    };

    private readonly Label lblK = new()
    {
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = AppTheme.Fonts.Display(FontStyle.Bold),
        ForeColor = AppTheme.Navy,
        BackColor = Color.Transparent
    };

    private readonly Label lblDetalle = new()
    {
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = AppTheme.Fonts.Body(),
        ForeColor = AppTheme.Muted,
        BackColor = Color.Transparent
    };

    private readonly Label lblError = new()
    {
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = AppTheme.Fonts.Body(),
        ForeColor = AppTheme.Red,
        BackColor = Color.Transparent,
        Visible = false
    };

    public ReajustePolinomicoForm()
    {
        Text = "Reajuste polinómico de precios · revisión de precios";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(900, 580);
        MinimumSize = new Size(720, 460);
        BackColor = AppTheme.Bg;
        Font = AppTheme.Fonts.Table();

        AppTheme.ApplyProfessionalGridTheme(grid);
        BuildColumns();
        SeedExample();

        // ─── Barra de configuración superior ───
        var topBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 52,
            ColumnCount = 7,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(12, 8, 12, 8)
        };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 174));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 16));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 16));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var lblMonto = MakeBarLabel("Monto base (UF):");
        var lblFija = MakeBarLabel("Parte fija (0-1):");

        var btnCalcular = new ModernActionButton
        {
            Text = "Calcular K",
            Width = 120,
            Height = AppTheme.Metrics.ButtonHeight,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Anchor = AnchorStyles.Left | AnchorStyles.Top
        };
        btnCalcular.Configure(AppTheme.Blue, Color.White, AppTheme.Blue,
            Color.FromArgb(0, 96, 190), Color.FromArgb(0, 96, 190),
            Color.FromArgb(0, 65, 135), ghost: false);

        topBar.Controls.Add(lblMonto, 0, 0);
        topBar.Controls.Add(numMontoBase, 1, 0);
        topBar.Controls.Add(new Label { BackColor = Color.Transparent }, 2, 0);
        topBar.Controls.Add(lblFija, 3, 0);
        topBar.Controls.Add(numParteFija, 4, 0);
        topBar.Controls.Add(new Label { BackColor = Color.Transparent }, 5, 0);
        topBar.Controls.Add(btnCalcular, 6, 0);

        // ─── Ayuda debajo de la barra ───
        var help = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Padding = new Padding(12, 4, 12, 0),
            ForeColor = AppTheme.Muted,
            BackColor = AppTheme.Panel,
            Font = AppTheme.Fonts.BodySmall(),
            Text = "K = parte fija + Σ(peso × Índice_t / Índice_0) · La suma parte fija + Σ pesos debe dar 1."
        };

        // ─── Panel de resultado inferior ───
        resultPanel.Padding = AppTheme.Pad(16, 8, 16, 8);
        var resLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        resLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        resLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        lblK.Dock = DockStyle.Fill;
        lblDetalle.Dock = DockStyle.Fill;
        lblError.Dock = DockStyle.Fill;

        var detailStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        detailStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        detailStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        detailStack.Controls.Add(lblDetalle, 0, 0);
        detailStack.Controls.Add(lblError, 0, 1);

        resLayout.Controls.Add(lblK, 0, 0);
        resLayout.Controls.Add(detailStack, 1, 0);
        resultPanel.Controls.Add(resLayout);

        // ─── Barra de acciones inferior ───
        var bottomBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = AppTheme.Pad(8),
            BackColor = AppTheme.Panel
        };

        var btnCerrar = new ModernActionButton
        {
            Text = "Cerrar",
            Width = 100,
            Height = AppTheme.Metrics.ButtonHeight,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(4, 2, 0, 2)
        };
        btnCerrar.Configure(AppTheme.Panel, AppTheme.Navy, AppTheme.Border,
            AppTheme.PanelSoft, AppTheme.Blue, Color.FromArgb(226, 238, 252), ghost: true);
        bottomBar.Controls.Add(btnCerrar);

        Controls.Add(grid);
        Controls.Add(resultPanel);
        Controls.Add(help);
        Controls.Add(topBar);
        Controls.Add(bottomBar);

        btnCalcular.Click += (_, _) => Calcular();
        btnCerrar.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        grid.CellEndEdit += (_, _) => Calcular();
        numMontoBase.ValueChanged += (_, _) => Calcular();
        numParteFija.ValueChanged += (_, _) => Calcular();

        Calcular();
    }

    private static Label MakeBarLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left | AnchorStyles.Top,
        Font = AppTheme.Fonts.Table(),
        ForeColor = AppTheme.TextDark,
        BackColor = Color.Transparent,
        Padding = new Padding(0, 10, 8, 0)
    };

    private void BuildColumns()
    {
        grid.Columns.Clear();
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre", HeaderText = "COMPONENTE", FillWeight = 160 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Peso", HeaderText = "PESO (0-1)", FillWeight = 70 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "IndiceBase", HeaderText = "ÍNDICE BASE (0)", FillWeight = 90 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "IndiceActual", HeaderText = "ÍNDICE ACTUAL (t)", FillWeight = 90 });
        foreach (DataGridViewColumn col in grid.Columns)
            if (col.Name is "Peso" or "IndiceBase" or "IndiceActual")
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
    }

    private void SeedExample()
    {
        grid.Rows.Add("Cobre / conductores", "0.40", "100", "118");
        grid.Rows.Add("Mano de obra", "0.30", "100", "109");
        grid.Rows.Add("Energía / transporte", "0.15", "100", "112");
    }

    private static decimal Parse(object? value)
    {
        string raw = (Convert.ToString(value) ?? "").Trim();
        if (decimal.TryParse(raw, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal v)) return v;
        if (decimal.TryParse(raw.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out v)) return v;
        return 0m;
    }

    private void Calcular()
    {
        var components = new List<PriceRevisionComponent>();
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            string nombre = Convert.ToString(row.Cells["Nombre"].Value) ?? "";
            decimal peso = Parse(row.Cells["Peso"].Value);
            decimal ib = Parse(row.Cells["IndiceBase"].Value);
            decimal ia = Parse(row.Cells["IndiceActual"].Value);
            if (string.IsNullOrWhiteSpace(nombre) && peso == 0m && ib == 0m && ia == 0m) continue;
            components.Add(new PriceRevisionComponent { Nombre = nombre, Peso = peso, IndiceBase = ib, IndiceActual = ia });
        }

        var result = PolynomialPriceRevision.Compute(numMontoBase.Value, components, numParteFija.Value);

        if (!result.Success)
        {
            lblK.Text = "K = —";
            lblDetalle.Text = "";
            lblError.Text = result.Error;
            lblError.Visible = true;
            resultPanel.BackColor = Color.FromArgb(255, 245, 245);
            return;
        }

        lblError.Visible = false;
        resultPanel.BackColor = Color.FromArgb(240, 253, 244);
        lblK.Text = $"K = {result.Coeficiente.ToString("0.0000", CultureInfo.CurrentCulture)}";
        lblK.ForeColor = result.Coeficiente >= 1m ? AppTheme.Green : AppTheme.Red;
        lblDetalle.Text =
            $"Reajuste: {result.Reajuste.ToString("N2", CultureInfo.CurrentCulture)} UF  " +
            $"· Monto reajustado: {result.MontoReajustado.ToString("N2", CultureInfo.CurrentCulture)} UF";
    }
}

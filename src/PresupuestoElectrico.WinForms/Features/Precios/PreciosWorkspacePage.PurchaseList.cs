using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class PreciosWorkspacePage
{
    private decimal listaCompraToleranciaPct = 5m;
    private DataGridView gridListaCompra = new();
    private NumericUpDown? nudListaCompraTolerancia;
    private Label? lblListaCompraSummary;

    private Panel BuildListaCompraCard()
    {
        var card = CleanCard(
            "LISTA DE COMPRA CONSOLIDADA",
            "Resumen por código de material en todo el proyecto, con cantidad neta y tolerancia configurable");

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        card.Controls.Add(root);
        root.BringToFront();

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 7,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 6)
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));

        top.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Tolerancia %",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        nudListaCompraTolerancia = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = 50,
            DecimalPlaces = 1,
            Increment = 0.5m,
            Value = Math.Min(50m, Math.Max(0m, listaCompraToleranciaPct)),
            Font = AppTheme.Fonts.Body(),
            TextAlign = HorizontalAlignment.Right
        };
        nudListaCompraTolerancia.ValueChanged += (_, _) =>
        {
            listaCompraToleranciaPct = nudListaCompraTolerancia.Value;
            LoadListaCompraGrid();
        };
        top.Controls.Add(nudListaCompraTolerancia, 1, 0);

        var btn5 = ActionButton("5%", AppTheme.Panel, AppTheme.Navy, 80);
        var btn10 = ActionButton("10%", AppTheme.Panel, AppTheme.Navy, 85);
        var btnExport = ActionButton("Exportar Excel", AppTheme.Navy, AppTheme.OnPrimary, 150);
        btn5.Click += (_, _) => SetListaCompraTolerancia(5m);
        btn10.Click += (_, _) => SetListaCompraTolerancia(10m);
        btnExport.Click += async (_, _) => await ExportListaCompraWithDialog();
        top.Controls.Add(btn5, 2, 0);
        top.Controls.Add(btn10, 3, 0);
        top.Controls.Add(btnExport, 4, 0);

        top.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Cantidad compra = cantidad neta × (1 + tolerancia)",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.MiddleLeft
        }, 5, 0);

        top.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = $"Proyecto: {ProjectTitle()}",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight
        }, 6, 0);

        root.Controls.Add(top, 0, 0);

        var info = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Consolidado por código a lo largo de todas las partidas y áreas. Excluye recursos tipo M.O., Equipo y Herramienta.",
            ForeColor = AppTheme.Muted,
            BackColor = AppTheme.InfoSoft,
            Font = AppTheme.Fonts.BodySmall(),
            Padding = AppTheme.Pad(8, 0, 8, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(info, 0, 1);

        gridListaCompra = MakeGrid();
        gridListaCompra.Dock = DockStyle.Fill;
        gridListaCompra.ReadOnly = true;
        gridListaCompra.AllowUserToAddRows = false;
        gridListaCompra.AllowUserToDeleteRows = false;
        gridListaCompra.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        EnableDoubleBuffer(gridListaCompra);
        root.Controls.Add(gridListaCompra, 0, 2);

        lblListaCompraSummary = BuildSummaryStrip();
        root.Controls.Add(lblListaCompraSummary, 0, 3);

        ConfigureListaCompraGridColumns();
        LoadListaCompraGrid();

        return card;
    }

    private void SetListaCompraTolerancia(decimal pct)
    {
        listaCompraToleranciaPct = pct;
        if (nudListaCompraTolerancia != null && !nudListaCompraTolerancia.IsDisposed)
            nudListaCompraTolerancia.Value = Math.Min(nudListaCompraTolerancia.Maximum, Math.Max(nudListaCompraTolerancia.Minimum, pct));
        else
            LoadListaCompraGrid();
    }

    private void ConfigureListaCompraGridColumns()
    {
        gridListaCompra.Columns.Clear();
        gridListaCompra.Columns.Add("Codigo", "CÓDIGO");
        gridListaCompra.Columns.Add("Descripcion", "DESCRIPCIÓN");
        gridListaCompra.Columns.Add("Unidad", "UN");
        gridListaCompra.Columns.Add("Categoria", "CATEGORÍA");
        gridListaCompra.Columns.Add("CantidadNeta", "CANT. NETA");
        gridListaCompra.Columns.Add("Tolerancia", "TOL. %");
        gridListaCompra.Columns.Add("CantidadCompra", "CANT. COMPRA");
        gridListaCompra.Columns.Add("MatUf", "PRECIO UF");
        gridListaCompra.Columns.Add("TotalNeto", "NETO UF");
        gridListaCompra.Columns.Add("TotalCompra", "COMPRA UF");
        gridListaCompra.Columns.Add("Lineas", "LÍNEAS");

        gridListaCompra.Columns[0].Width = 115;
        gridListaCompra.Columns[1].Width = 360;
        gridListaCompra.Columns[2].Width = 55;
        gridListaCompra.Columns[3].Width = 140;
        gridListaCompra.Columns[4].Width = 105;
        gridListaCompra.Columns[5].Width = 80;
        gridListaCompra.Columns[6].Width = 120;
        gridListaCompra.Columns[7].Width = 100;
        gridListaCompra.Columns[8].Width = 100;
        gridListaCompra.Columns[9].Width = 110;
        gridListaCompra.Columns[10].Width = 75;

        for (int i = 4; i <= 10; i++)
            gridListaCompra.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
    }

    private IReadOnlyList<CompraMaterialViewModel> BuildListaCompraRows()
    {
        return services.PurchaseList.Build(Cubicacion, Materiales, listaCompraToleranciaPct);
    }

    private void LoadListaCompraGrid()
    {
        if (gridListaCompra == null || gridListaCompra.IsDisposed) return;

        var rows = BuildListaCompraRows();
        gridListaCompra.Rows.Clear();

        foreach (var x in rows)
        {
            int idx = gridListaCompra.Rows.Add(
                x.Codigo,
                x.Descripcion,
                x.Unidad,
                x.Categoria,
                FormatQty(x.CantidadNeta),
                x.ToleranciaPct.ToString("N1") + "%",
                FormatQty(x.CantidadCompra),
                x.MatUfUnitario.ToString("N4"),
                x.TotalNetoUf.ToString("N3"),
                x.TotalCompraUf.ToString("N3"),
                x.Lineas.ToString("N0"));

            gridListaCompra.Rows[idx].Tag = x;
            if (x.MatUfUnitario <= 0m)
                gridListaCompra.Rows[idx].DefaultCellStyle.BackColor = AppTheme.WarningSoft;
        }

        decimal totalNeto = rows.Sum(r => r.TotalNetoUf);
        decimal totalCompra = rows.Sum(r => r.TotalCompraUf);
        _deps.Host.SetStatus($"Lista de compra consolidada: {rows.Count:N0} materiales · tolerancia {listaCompraToleranciaPct:N1}%");

        if (lblListaCompraSummary != null && !lblListaCompraSummary.IsDisposed)
            lblListaCompraSummary.Text = $"{rows.Count:N0} materiales   ·   Neto: {totalNeto:N3} UF   ·   Compra (con tolerancia {listaCompraToleranciaPct:N1}%): {totalCompra:N3} UF";
    }

    private async Task ExportListaCompraWithDialog()
    {
        try
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar Lista de Compra Consolidada",
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = SafeFileName(ProjectTitle()) + $"_ListaCompra_{listaCompraToleranciaPct:N1}pct.xlsx".Replace(",", "."),
                OverwritePrompt = true
            };

            if (dialog.ShowDialog() != DialogResult.OK) return;
            decimal tolerancia = listaCompraToleranciaPct;
            var rows = BuildListaCompraRows();
            await RunBackgroundAsync("Exportar lista de compra", () =>
            {
                services.PurchaseListExcel.Export(dialog.FileName, new PurchaseListExcelRequest(ProjectTitle(), tolerancia, rows));
                return true;
            });
            _deps.Host.SetStatus($"Lista de compra exportada: {System.IO.Path.GetFileName(dialog.FileName)}");
            ShowToast("Lista de compra exportada correctamente.", "", ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Exportar lista de compra consolidada", showUser: true);
        }
    }

    private static string FormatQty(decimal qty)
    {
        return qty.ToString(qty == Math.Floor(qty) && qty < 1000000 ? "N0" : "N2");
    }

    private static string SafeFileName(string name)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }
}

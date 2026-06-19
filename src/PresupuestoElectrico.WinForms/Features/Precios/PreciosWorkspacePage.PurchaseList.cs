using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class PreciosWorkspacePage
{
    private decimal listaCompraToleranciaPct = 5m;
    private DataGridView gridListaCompra = new();
    private NumericUpDown? nudListaCompraTolerancia;

    private Panel BuildListaCompraCard()
    {
        var card = CleanCard(
            "LISTA DE COMPRA CONSOLIDADA",
            "Resumen por código de material en todo el proyecto, con cantidad neta y tolerancia configurable");

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.White,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root);
        root.BringToFront();

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 7,
            RowCount = 1,
            BackColor = Color.White,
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

        var btn5 = ActionButton("5%", Color.White, AppTheme.Navy, 80);
        var btn10 = ActionButton("10%", Color.White, AppTheme.Navy, 85);
        var btnExport = ActionButton("Exportar Excel", AppTheme.Navy, Color.White, 150);
        btn5.Click += (_, _) => SetListaCompraTolerancia(5m);
        btn10.Click += (_, _) => SetListaCompraTolerancia(10m);
        btnExport.Click += (_, _) => ExportListaCompraWithDialog();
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
            BackColor = Color.FromArgb(250, 252, 255),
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

        _deps.Host.SetStatus($"Lista de compra consolidada: {rows.Count:N0} materiales · tolerancia {listaCompraToleranciaPct:N1}%");
    }

    private async void ExportListaCompraWithDialog()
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
            await RunBackgroundAsync("Exportar lista de compra", () => ExportListaCompraToXlsx(dialog.FileName, tolerancia));
            _deps.Host.SetStatus($"Lista de compra exportada: {System.IO.Path.GetFileName(dialog.FileName)}");
            ShowToast("Lista de compra exportada correctamente.", "", ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Exportar lista de compra consolidada", showUser: true);
        }
    }

    private void ExportListaCompraToXlsx(string path, decimal toleranciaPct)
    {
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);

        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Segoe UI";
        wb.Style.Font.FontSize = 9;
        ExportClosedXmlListaCompraConsolidada(wb, toleranciaPct);

        foreach (var ws in wb.Worksheets)
            FinalizeClosedXmlWorksheet(ws);

        wb.SaveAs(path);
    }

    private void ExportClosedXmlListaCompraConsolidada(XLWorkbook wb, decimal toleranciaPct)
    {
        decimal originalPct = listaCompraToleranciaPct;
        listaCompraToleranciaPct = toleranciaPct;
        var rows = BuildListaCompraRows();
        listaCompraToleranciaPct = originalPct;

        var ws = wb.Worksheets.Add("ListaCompra");
        PrepareClosedXmlSheet(ws);
        AddSheetTitle(ws, "LISTA DE COMPRA CONSOLIDADA", 12);

        ws.Cell(2, 1).Value = "Proyecto";
        ws.Cell(2, 2).Value = ProjectTitle();
        ws.Cell(2, 4).Value = "Tolerancia";
        ws.Cell(2, 5).SetValue(D(toleranciaPct / 100m));
        ws.Cell(2, 5).Style.NumberFormat.Format = "0.00%";
        ws.Cell(2, 7).Value = "Fecha";
        ws.Cell(2, 8).SetValue(DateTime.Now);
        ws.Cell(2, 8).Style.NumberFormat.Format = "dd-mm-yyyy hh:mm";
        ws.Range(2, 1, 2, 8).Style.Font.Bold = true;

        int headerRow = 4;
        SetHeaderRow(ws, headerRow, new[]
        {
            "RANK", "CÓDIGO", "DESCRIPCIÓN", "UNIDAD", "CATEGORÍA", "CANTIDAD NETA",
            "TOLERANCIA %", "CANTIDAD COMPRA", "PRECIO MAT UF", "TOTAL NETO UF", "TOTAL COMPRA UF", "LÍNEAS"
        });

        int row = headerRow + 1;
        int rank = 1;
        foreach (var x in rows)
        {
            ws.Cell(row, 1).SetValue(rank++);
            ws.Cell(row, 2).Value = x.Codigo;
            ws.Cell(row, 3).Value = x.Descripcion;
            ws.Cell(row, 4).Value = x.Unidad;
            ws.Cell(row, 5).Value = x.Categoria;
            ws.Cell(row, 6).SetValue(D(x.CantidadNeta));
            ws.Cell(row, 7).SetValue(D(x.ToleranciaPct / 100m));
            ws.Cell(row, 8).FormulaA1 = $"F{row}*(1+G{row})";
            ws.Cell(row, 9).SetValue(D(x.MatUfUnitario));
            ws.Cell(row, 10).FormulaA1 = $"F{row}*I{row}";
            ws.Cell(row, 11).FormulaA1 = $"H{row}*I{row}";
            ws.Cell(row, 12).SetValue(x.Lineas);
            row++;
        }

        int lastRow = Math.Max(row - 1, headerRow);
        StyleClosedXmlTable(ws, headerRow, 1, lastRow, 12, "tbl_lista_compra");
        ws.Range(headerRow + 1, 6, Math.Max(lastRow, headerRow + 1), 6).Style.NumberFormat.Format = "#,##0.00";
        ws.Range(headerRow + 1, 7, Math.Max(lastRow, headerRow + 1), 7).Style.NumberFormat.Format = "0.00%";
        ws.Range(headerRow + 1, 8, Math.Max(lastRow, headerRow + 1), 8).Style.NumberFormat.Format = "#,##0.00";
        ws.Range(headerRow + 1, 9, Math.Max(lastRow, headerRow + 1), 11).Style.NumberFormat.Format = UfExcelFormat();
        ws.Range(headerRow + 1, 12, Math.Max(lastRow, headerRow + 1), 12).Style.NumberFormat.Format = "#,##0";

        int totalRow = lastRow + 2;
        ws.Cell(totalRow, 10).Value = "TOTAL COMPRA UF";
        ws.Cell(totalRow, 10).Style.Font.Bold = true;
        ws.Cell(totalRow, 11).FormulaA1 = lastRow > headerRow ? $"SUM(K{headerRow + 1}:K{lastRow})" : "0";
        ws.Cell(totalRow, 11).Style.NumberFormat.Format = UfExcelFormat();
        ws.Range(totalRow, 10, totalRow, 11).Style.Fill.BackgroundColor = XLColor.FromColor(Color.FromArgb(229, 241, 255));
        ws.Range(totalRow, 10, totalRow, 11).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

        ws.SheetView.FreezeRows(headerRow);
        ws.Column(3).Width = 48;
        ws.Column(5).Width = 22;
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

    private static double D(decimal value) => ClosedXmlExportStyler.ToDouble(value);
    private static string UfExcelFormat() => ClosedXmlExportStyler.UfExcelFormat();

    private static void PrepareClosedXmlSheet(IXLWorksheet ws)
        => ClosedXmlExportStyler.PrepareClosedXmlSheet(ws);

    private static void AddSheetTitle(IXLWorksheet ws, string title, int columns)
        => ClosedXmlExportStyler.AddSheetTitle(ws, title, columns);

    private static void SetHeaderRow(IXLWorksheet ws, int row, string[] headers)
        => ClosedXmlExportStyler.SetHeaderRow(ws, row, headers);

    private static void StyleClosedXmlTable(IXLWorksheet ws, int headerRow, int colFrom, int colTo, int lastRow, string tableName)
        => ClosedXmlExportStyler.StyleClosedXmlTable(ws, headerRow, colFrom, colTo, lastRow, tableName);

    private static void FinalizeClosedXmlWorksheet(IXLWorksheet ws)
        => ClosedXmlExportStyler.FinalizeClosedXmlWorksheet(ws);
}

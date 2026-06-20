using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Dialog para importar una cotización de distribuidor al banco de precios global.
/// Lee cualquier Excel, permite mapear las columnas y convierte CLP→UF si es necesario.
/// </summary>
public sealed class ImportarCotizacionDialog : Form
{
    private readonly TextBox txtArchivo = new();
    private readonly TextBox txtProveedor = new();
    private readonly DateTimePicker dtpFecha = new();
    private readonly ComboBox cboMoneda = new();
    private readonly TextBox txtValorUf = new();
    private readonly Label lblValorUf = new();

    private readonly ComboBox cboCodigo = new();
    private readonly ComboBox cboDescripcion = new();
    private readonly ComboBox cboUnidad = new();
    private readonly ComboBox cboPrecio = new();
    private readonly ComboBox cboMarca = new();

    private readonly DataGridView gridPreview = new();
    private readonly Button btnImportar = new();
    private readonly Label lblStatus = new();

    private string[] _rawHeaders = Array.Empty<string>();
    private IReadOnlyList<IReadOnlyList<string>> _rawRows = Array.Empty<IReadOnlyList<string>>();

    public IReadOnlyList<PriceBankEntry> Entries { get; private set; } = Array.Empty<PriceBankEntry>();
    public string Proveedor => txtProveedor.Text.Trim();

    public ImportarCotizacionDialog()
    {
        Text = "Importar cotización al banco de precios";
        Size = new Size(860, 640);
        MinimumSize = new Size(760, 560);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        BackColor = AppTheme.Bg;
        Font = new Font("Segoe UI", 9f);

        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(14),
            BackColor = AppTheme.Bg
        };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));   // archivo
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));   // metadata
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));   // mapeo
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // preview
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));   // status
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));   // botones
        Controls.Add(main);

        main.Controls.Add(BuildFileRow(), 0, 0);
        main.Controls.Add(BuildMetadataRow(), 0, 1);
        main.Controls.Add(BuildMappingRow(), 0, 2);
        main.Controls.Add(BuildPreviewPanel(), 0, 3);
        main.Controls.Add(BuildStatusRow(), 0, 4);
        main.Controls.Add(BuildButtonRow(), 0, 5);

        cboMoneda.SelectedIndexChanged += (_, _) =>
        {
            bool esCLP = cboMoneda.SelectedItem?.ToString() == "CLP";
            lblValorUf.Visible = esCLP;
            txtValorUf.Visible = esCLP;
        };
    }

    // ── secciones ────────────────────────────────────────────────────────────

    private Control BuildFileRow()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            BackColor = AppTheme.Bg,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };

        var lbl = new Label { Text = "Archivo:", AutoSize = true, Margin = new Padding(0, 6, 6, 0), ForeColor = AppTheme.TextDark };
        txtArchivo.Width = 480;
        txtArchivo.Height = 26;
        txtArchivo.ReadOnly = true;
        txtArchivo.Margin = new Padding(0, 3, 6, 0);
        txtArchivo.BackColor = AppTheme.Panel;
        txtArchivo.ForeColor = AppTheme.TextDark;
        txtArchivo.BorderStyle = BorderStyle.FixedSingle;

        var btnSeleccionar = new Button
        {
            Text = "Seleccionar...",
            Width = 110,
            Height = 26,
            Margin = new Padding(0, 3, 0, 0),
            BackColor = AppTheme.Navy,
            ForeColor = AppTheme.OnPrimary,
            FlatStyle = FlatStyle.Flat
        };
        btnSeleccionar.FlatAppearance.BorderSize = 0;
        btnSeleccionar.Click += OnSeleccionarArchivo;

        panel.Controls.Add(lbl);
        panel.Controls.Add(txtArchivo);
        panel.Controls.Add(btnSeleccionar);
        return panel;
    }

    private Control BuildMetadataRow()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            BackColor = AppTheme.Bg,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };

        static Label Lbl(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 8, 4, 0), ForeColor = AppTheme.TextDark };

        txtProveedor.Width = 180; txtProveedor.Height = 26; txtProveedor.Margin = new Padding(0, 5, 10, 0); txtProveedor.BorderStyle = BorderStyle.FixedSingle;
        txtProveedor.PlaceholderText = "Elecgas, Promelsa…";

        dtpFecha.Width = 130; dtpFecha.Height = 26; dtpFecha.Margin = new Padding(0, 5, 10, 0);
        dtpFecha.Format = DateTimePickerFormat.Short;
        dtpFecha.Value = DateTime.Today;

        cboMoneda.Items.AddRange(new object[] { "CLP", "UF" });
        cboMoneda.Width = 68; cboMoneda.Height = 26; cboMoneda.Margin = new Padding(0, 5, 10, 0);
        cboMoneda.DropDownStyle = ComboBoxStyle.DropDownList;
        cboMoneda.SelectedIndex = 0;

        lblValorUf.Text = "Valor UF:"; lblValorUf.AutoSize = true; lblValorUf.Margin = new Padding(0, 8, 4, 0); lblValorUf.ForeColor = AppTheme.TextDark;
        txtValorUf.Width = 90; txtValorUf.Height = 26; txtValorUf.Margin = new Padding(0, 5, 0, 0); txtValorUf.BorderStyle = BorderStyle.FixedSingle;
        txtValorUf.PlaceholderText = "38000";

        panel.Controls.Add(Lbl("Proveedor:")); panel.Controls.Add(txtProveedor);
        panel.Controls.Add(Lbl("Fecha:")); panel.Controls.Add(dtpFecha);
        panel.Controls.Add(Lbl("Moneda:")); panel.Controls.Add(cboMoneda);
        panel.Controls.Add(lblValorUf); panel.Controls.Add(txtValorUf);
        return panel;
    }

    private Control BuildMappingRow()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            BackColor = AppTheme.Panel,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = new Padding(6, 4, 6, 4)
        };

        static Label Lbl(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 7, 4, 0), ForeColor = AppTheme.TextDark };

        foreach (var cbo in new[] { cboCodigo, cboDescripcion, cboUnidad, cboPrecio, cboMarca })
        {
            cbo.Width = 110; cbo.Height = 24; cbo.Margin = new Padding(0, 4, 12, 0);
            cbo.DropDownStyle = ComboBoxStyle.DropDownList;
            cbo.SelectedIndexChanged += (_, _) => RefreshPreview();
        }

        panel.Controls.Add(Lbl("Código:")); panel.Controls.Add(cboCodigo);
        panel.Controls.Add(Lbl("Descripción:")); panel.Controls.Add(cboDescripcion);
        panel.Controls.Add(Lbl("Unidad:")); panel.Controls.Add(cboUnidad);
        panel.Controls.Add(Lbl("Precio:")); panel.Controls.Add(cboPrecio);
        panel.Controls.Add(Lbl("Marca:")); panel.Controls.Add(cboMarca);
        return panel;
    }

    private Control BuildPreviewPanel()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Bg, Margin = new Padding(0, 6, 0, 0) };

        var lbl = new Label { Text = "Vista previa (primeras 8 filas):", Dock = DockStyle.Top, Height = 18, ForeColor = AppTheme.Muted };
        gridPreview.Dock = DockStyle.Fill;
        gridPreview.ReadOnly = true;
        gridPreview.AllowUserToAddRows = false;
        gridPreview.AllowUserToDeleteRows = false;
        gridPreview.RowHeadersVisible = false;
        gridPreview.BackgroundColor = AppTheme.Panel;
        gridPreview.BorderStyle = BorderStyle.None;
        gridPreview.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        gridPreview.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
        gridPreview.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.Navy;
        gridPreview.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.OnPrimary;
        gridPreview.EnableHeadersVisualStyles = false;
        gridPreview.DefaultCellStyle.BackColor = AppTheme.Panel;
        gridPreview.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        gridPreview.AlternatingRowsDefaultCellStyle.BackColor = AppTheme.Panel;

        panel.Controls.Add(gridPreview);
        panel.Controls.Add(lbl);
        return panel;
    }

    private Control BuildStatusRow()
    {
        lblStatus.Dock = DockStyle.Fill;
        lblStatus.ForeColor = AppTheme.Muted;
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        lblStatus.Text = "Selecciona un archivo Excel para comenzar.";
        return lblStatus;
    }

    private Control BuildButtonRow()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Bg,
            WrapContents = false,
            Margin = Padding.Empty
        };

        btnImportar.Text = "Importar al banco";
        btnImportar.Width = 160;
        btnImportar.Height = 30;
        btnImportar.Enabled = false;
        btnImportar.BackColor = AppTheme.Green;
        btnImportar.ForeColor = AppTheme.OnPrimary;
        btnImportar.FlatStyle = FlatStyle.Flat;
        btnImportar.FlatAppearance.BorderSize = 0;
        btnImportar.Margin = new Padding(8, 3, 0, 0);
        btnImportar.Click += OnImportar;

        var btnCancelar = new Button
        {
            Text = "Cancelar",
            Width = 90,
            Height = 30,
            Margin = new Padding(0, 3, 0, 0),
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark,
            FlatStyle = FlatStyle.Flat,
            DialogResult = DialogResult.Cancel
        };
        btnCancelar.FlatAppearance.BorderSize = 1;

        panel.Controls.Add(btnImportar);
        panel.Controls.Add(btnCancelar);
        CancelButton = btnCancelar;
        return panel;
    }

    // ── handlers ──────────────────────────────────────────────────────────────

    private void OnSeleccionarArchivo(object? sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Seleccionar cotización Excel",
            Filter = "Excel (*.xlsx;*.xls)|*.xlsx;*.xls|Todos los archivos (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        txtArchivo.Text = dlg.FileName;
        LoadExcelFile(dlg.FileName);
    }

    private void LoadExcelFile(string path)
    {
        try
        {
            lblStatus.Text = "Leyendo archivo…";
            lblStatus.ForeColor = AppTheme.Muted;
            Refresh();

            var reader = new ItemizadoSpreadsheetReader();
            _rawRows = reader.ReadFirstWorksheet(path);
            if (_rawRows.Count == 0)
            {
                SetStatus("El archivo no tiene datos.", isError: true);
                return;
            }

            _rawHeaders = _rawRows[0].ToArray();
            PopulateColumnCombos();
            RefreshPreview();
            btnImportar.Enabled = true;
        }
        catch (ProjectOperationException ex)
        {
            SetStatus(ex.Message, isError: true);
        }
        catch (Exception ex)
        {
            SetStatus($"No se pudo leer el archivo: {ex.Message}", isError: true);
        }
    }

    private void PopulateColumnCombos()
    {
        var options = new List<string> { "(no mapear)" };
        for (int i = 0; i < _rawHeaders.Length; i++)
        {
            string label = string.IsNullOrWhiteSpace(_rawHeaders[i])
                ? $"Columna {i + 1}"
                : $"{_rawHeaders[i]} (col {i + 1})";
            options.Add(label);
        }

        foreach (var cbo in new[] { cboCodigo, cboDescripcion, cboUnidad, cboPrecio, cboMarca })
        {
            cbo.Items.Clear();
            cbo.Items.AddRange(options.Cast<object>().ToArray());
        }

        cboCodigo.SelectedIndex = AutoSuggest("CÓDIGO", "CODIGO", "COD", "CODE", "ITEM", "PARTIDA") + 1;
        cboDescripcion.SelectedIndex = AutoSuggest("DESCRIPCIÓN", "DESCRIPCION", "DESC", "NOMBRE", "MATERIAL", "PRODUCT", "DETALLE") + 1;
        cboUnidad.SelectedIndex = AutoSuggest("UNIDAD", "UN", "UND", "UNIT", "U.") + 1;
        cboPrecio.SelectedIndex = AutoSuggest("PRECIO", "NETO", "COSTO", "VALOR", "UNITARIO", "PRICE", "COST", "MAT") + 1;
        cboMarca.SelectedIndex = AutoSuggest("MARCA", "BRAND", "FABRICANTE") + 1;
    }

    private int AutoSuggest(params string[] keywords)
    {
        for (int i = 0; i < _rawHeaders.Length; i++)
        {
            string h = _rawHeaders[i].ToUpperInvariant().Trim();
            if (keywords.Any(k => h.Contains(k, StringComparison.OrdinalIgnoreCase)))
                return i;
        }
        return -1;
    }

    private void RefreshPreview()
    {
        gridPreview.Columns.Clear();
        gridPreview.Rows.Clear();

        if (_rawRows.Count == 0) return;

        gridPreview.Columns.Add("Codigo", "Código");
        gridPreview.Columns.Add("Descripcion", "Descripción");
        gridPreview.Columns.Add("Unidad", "Unidad");
        gridPreview.Columns.Add("PrecioOrigen", $"Precio ({cboMoneda.SelectedItem ?? "CLP"})");
        gridPreview.Columns.Add("PrecioUf", "Precio UF");
        gridPreview.Columns.Add("Marca", "Marca");

        decimal ufValue = ParseDecimal(txtValorUf.Text);
        bool esCLP = cboMoneda.SelectedItem?.ToString() == "CLP";
        int limit = Math.Min(8, _rawRows.Count - 1);

        int colCod = cboCodigo.SelectedIndex - 1;
        int colDesc = cboDescripcion.SelectedIndex - 1;
        int colUn = cboUnidad.SelectedIndex - 1;
        int colPrecio = cboPrecio.SelectedIndex - 1;
        int colMarca = cboMarca.SelectedIndex - 1;

        for (int i = 1; i <= limit; i++)
        {
            var row = _rawRows[i];
            string cod = GetCell(row, colCod);
            string desc = GetCell(row, colDesc);
            if (string.IsNullOrWhiteSpace(cod) && string.IsNullOrWhiteSpace(desc)) continue;

            decimal precio = ParseDecimal(GetCell(row, colPrecio));
            decimal precioUf = esCLP && ufValue > 0 ? Math.Round(precio / ufValue, 6) : precio;

            gridPreview.Rows.Add(
                cod,
                desc,
                GetCell(row, colUn),
                precio > 0 ? precio.ToString("N2") : "",
                precioUf > 0 ? precioUf.ToString("N6") : "",
                GetCell(row, colMarca)
            );
        }

        int total = _rawRows.Count - 1;
        SetStatus($"{total} fila(s) en el archivo. Se importarán las que tengan código.");
    }

    private void OnImportar(object? sender, EventArgs e)
    {
        if (_rawRows.Count == 0) return;

        string proveedor = txtProveedor.Text.Trim();
        if (string.IsNullOrWhiteSpace(proveedor))
        {
            MessageBox.Show(this, "Ingresa el nombre del proveedor antes de importar.", "Proveedor requerido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtProveedor.Focus();
            return;
        }

        bool esCLP = cboMoneda.SelectedItem?.ToString() == "CLP";
        decimal ufValue = ParseDecimal(txtValorUf.Text);
        if (esCLP && ufValue <= 0)
        {
            MessageBox.Show(this, "Ingresa el valor UF para convertir los precios CLP.", "Valor UF requerido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            txtValorUf.Focus();
            return;
        }

        int colCod = cboCodigo.SelectedIndex - 1;
        int colDesc = cboDescripcion.SelectedIndex - 1;
        int colUn = cboUnidad.SelectedIndex - 1;
        int colPrecio = cboPrecio.SelectedIndex - 1;
        int colMarca = cboMarca.SelectedIndex - 1;

        if (colCod < 0 || colDesc < 0)
        {
            MessageBox.Show(this, "Debes mapear al menos las columnas Código y Descripción.", "Mapeo incompleto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DateTime fecha = dtpFecha.Value.Date;
        string origen = $"Cotización: {proveedor}";

        var entries = new List<PriceBankEntry>();
        for (int i = 1; i < _rawRows.Count; i++)
        {
            var row = _rawRows[i];
            string cod = GetCell(row, colCod);
            string desc = GetCell(row, colDesc);
            if (string.IsNullOrWhiteSpace(cod)) continue;

            decimal precio = ParseDecimal(GetCell(row, colPrecio));
            decimal matUf = esCLP && ufValue > 0 ? Math.Round(precio / ufValue, 6) : precio;

            entries.Add(new PriceBankEntry
            {
                Codigo = cod.Trim().ToUpperInvariant(),
                Descripcion = desc,
                Unidad = GetCell(row, colUn) is { Length: > 0 } un ? un : "UN",
                MatUf = matUf,
                MonedaPrecio = "UF",
                Proveedor = proveedor,
                Marca = GetCell(row, colMarca),
                FechaPrecio = fecha,
                OrigenPrecio = origen
            });
        }

        if (entries.Count == 0)
        {
            MessageBox.Show(this, "No se encontraron filas con código válido.", "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Entries = entries;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void SetStatus(string message, bool isError = false)
    {
        lblStatus.Text = message;
        lblStatus.ForeColor = isError ? AppTheme.Red : AppTheme.Muted;
    }

    private static string GetCell(IReadOnlyList<string> row, int col)
    {
        if (col < 0 || col >= row.Count) return "";
        return (row[col] ?? "").Trim();
    }

    private static decimal ParseDecimal(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0m;
        value = value.Trim().Replace("$", "", StringComparison.Ordinal)
                             .Replace(" ", "", StringComparison.Ordinal)
                             .Replace(" ", "", StringComparison.Ordinal);
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.GetCultureInfo("es-CL"), out decimal r)) return r;
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out r)) return r;
        string normalized = value.Replace(",", "", StringComparison.Ordinal);
        if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out r)) return r;
        return 0m;
    }
}

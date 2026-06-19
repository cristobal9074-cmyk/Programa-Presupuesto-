using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

// Vista cruzada Partidas × Zonas.
// Responde preguntas del tipo "¿cuánto cuesta materializar el Piso 3?"
// sin necesidad de abrir partida por partida.
// Cada celda muestra la cantidad en esa zona y el costo en moneda del proyecto.
// La fila de totales al pie acumula el costo por zona.
partial class CubicacionWorkspacePage
{
    private void ShowMatrizZonasDialog()
    {
        var zonas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        if (zonas.Count == 0)
        {
            MessageBox.Show("No hay zonas activas en el proyecto.", "Matriz de zonas",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Construir datos: una fila por CubicacionRow con al menos una cantidad asignada
        var partidas = Cubicacion
            .Where(r => !string.IsNullOrWhiteSpace(r.Codigo))
            .OrderBy(r => r.Codigo)
            .ToList();

        // Pre-calcular cantidades por fila × zona
        var data = BuildMatrizData(partidas, zonas);

        using var dlg = new Form
        {
            Text = "Matriz Partidas × Zonas",
            Size = new Size(Math.Min(1400, 300 + zonas.Count * 130), 680),
            MinimumSize = new Size(600, 400),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = AppTheme.Bg,
            Font = AppTheme.Fonts.Body()
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Bg,
            Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        dlg.Controls.Add(layout);

        // Header
        var headerPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var lblTitulo = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.Blue,
            Text = $"Matriz Partidas × Zonas — {ProjectCurrencyLabel()}"
        };
        var chkMostrarSoloCostos = new CheckBox
        {
            Text = "Solo costo",
            Dock = DockStyle.Right,
            Width = 100,
            Checked = false,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body()
        };
        headerPanel.Controls.Add(lblTitulo);
        headerPanel.Controls.Add(chkMostrarSoloCostos);
        layout.Controls.Add(headerPanel, 0, 0);

        // Grid
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 36,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            BackgroundColor = Color.White,
            GridColor = Color.FromArgb(220, 225, 235),
            BorderStyle = BorderStyle.None,
            Font = AppTheme.Fonts.Body(),
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };
        typeof(DataGridView).GetProperty("DoubleBuffered",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(grid, true);

        // Columnas fijas
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Codigo", HeaderText = "Código", Width = 90, Frozen = true,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleLeft }
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Descripcion", HeaderText = "Descripción", Width = 260, Frozen = true,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleLeft }
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Unidad", HeaderText = "Ud.", Width = 44,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter }
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalQty", HeaderText = "Total Qty",  Width = 80,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });

        // Una columna por zona
        for (int z = 0; z < zonas.Count; z++)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = $"Z{z}",
                HeaderText = zonas[z].Nombre,
                Width = 110,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
            });
        }

        // Columna total de costo
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "TotalCosto", HeaderText = $"Total {ProjectCurrencyLabel()}", Width = 110,
            DefaultCellStyle =
            {
                Alignment = DataGridViewContentAlignment.MiddleRight,
                Font = AppTheme.Fonts.Body(FontStyle.Bold)
            }
        });

        PopulateMatrizGrid(grid, data, zonas, chkMostrarSoloCostos.Checked);
        ApplyMatrizGridStyle(grid);
        layout.Controls.Add(grid, 0, 1);

        // Footer con totales
        var footerPanel = BuildMatrizFooter(data, zonas);
        layout.Controls.Add(footerPanel, 0, 2);

        // Toggle solo costos
        chkMostrarSoloCostos.CheckedChanged += (_, _) =>
        {
            PopulateMatrizGrid(grid, data, zonas, chkMostrarSoloCostos.Checked);
            footerPanel.Invalidate();
        };

        // Tooltip en encabezados de columna con totales de zona
        grid.CellMouseEnter += (_, e) =>
        {
            if (e.RowIndex != -1 || e.ColumnIndex < 4 || e.ColumnIndex >= 4 + zonas.Count) return;
            int z = e.ColumnIndex - 4;
            decimal totalCosto = data.Sum(r => r.CostosPorZona[z]);
            grid.Columns[e.ColumnIndex].ToolTipText =
                $"Total {zonas[z].Nombre}: {FormatCurrency(totalCosto)} {ProjectCurrencyLabel()}";
        };

        dlg.ShowDialog(this);
    }

    // ── Modelo de datos para la matriz ──────────────────────────────────────

    private sealed class MatrizRow
    {
        public string Codigo { get; init; } = "";
        public string Descripcion { get; init; } = "";
        public string Unidad { get; init; } = "";
        public decimal TotalQty { get; init; }
        public decimal UfUnit { get; init; }
        public decimal[] CantidadesPorZona { get; init; } = Array.Empty<decimal>();
        public decimal[] CostosPorZona { get; init; } = Array.Empty<decimal>();
        public decimal TotalCosto => CostosPorZona.Sum();
    }

    private List<MatrizRow> BuildMatrizData(List<CubicacionRow> partidas, List<ZonaProyecto> zonas)
    {
        var result = new List<MatrizRow>();
        var variables = (IReadOnlyDictionary<string, decimal>?)projectVariables;

        foreach (var row in partidas)
        {
            var exprs = row.QtyExpressions ?? Array.Empty<string>();
            var cantidades = new decimal[zonas.Count];
            var costos = new decimal[zonas.Count];

            for (int z = 0; z < zonas.Count; z++)
            {
                if (z < exprs.Length && !string.IsNullOrWhiteSpace(exprs[z]))
                {
                    var res = EvaluateQuantityFormulaSafe(exprs[z], variables, $"Matriz:{row.Codigo}:Z{z}");
                    cantidades[z] = res.Success ? res.Value : 0;
                }
                costos[z] = cantidades[z] * ConvertUfToProjectCurrency(row.UfUnit);
            }

            bool hayAlgo = cantidades.Any(c => c != 0);
            if (!hayAlgo) continue;

            result.Add(new MatrizRow
            {
                Codigo = row.Codigo,
                Descripcion = row.Descripcion,
                Unidad = row.Unidad,
                TotalQty = row.Cantidad,
                UfUnit = row.UfUnit,
                CantidadesPorZona = cantidades,
                CostosPorZona = costos
            });
        }

        return result;
    }

    // ── Relleno de la grilla ────────────────────────────────────────────────

    private void PopulateMatrizGrid(DataGridView grid, List<MatrizRow> data, List<ZonaProyecto> zonas, bool soloCostos)
    {
        grid.Rows.Clear();

        foreach (var row in data)
        {
            var values = new object[4 + zonas.Count + 1];
            values[0] = row.Codigo;
            values[1] = row.Descripcion;
            values[2] = row.Unidad;
            values[3] = row.TotalQty != 0 ? row.TotalQty.ToString("N3", CultureInfo.InvariantCulture) : "";

            for (int z = 0; z < zonas.Count; z++)
            {
                if (row.CantidadesPorZona[z] == 0)
                {
                    values[4 + z] = "";
                }
                else if (soloCostos)
                {
                    values[4 + z] = FormatCurrency(row.CostosPorZona[z]);
                }
                else
                {
                    string qty = row.CantidadesPorZona[z].ToString("G", CultureInfo.InvariantCulture);
                    string cost = FormatCurrency(row.CostosPorZona[z]);
                    values[4 + z] = $"{qty}  ({cost})";
                }
            }

            values[4 + zonas.Count] = FormatCurrency(row.TotalCosto);
            int ri = grid.Rows.Add(values);

            // Resaltar celdas con valor
            for (int z = 0; z < zonas.Count; z++)
            {
                if (row.CantidadesPorZona[z] != 0)
                    grid.Rows[ri].Cells[4 + z].Style.BackColor = Color.FromArgb(235, 245, 255);
            }
        }

        // Fila de TOTAL al pie
        var totals = new object[4 + zonas.Count + 1];
        totals[0] = "TOTAL";
        totals[1] = "";
        totals[2] = "";
        totals[3] = "";
        decimal grandTotal = 0;
        for (int z = 0; z < zonas.Count; z++)
        {
            decimal t = data.Sum(r => r.CostosPorZona[z]);
            totals[4 + z] = t != 0 ? FormatCurrency(t) : "";
            grandTotal += t;
        }
        totals[4 + zonas.Count] = FormatCurrency(grandTotal);
        int totalRowIdx = grid.Rows.Add(totals);
        var totalRow = grid.Rows[totalRowIdx];
        totalRow.DefaultCellStyle.BackColor = Color.FromArgb(230, 235, 245);
        totalRow.DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        totalRow.DefaultCellStyle.ForeColor = AppTheme.Blue;
    }

    private static void ApplyMatrizGridStyle(DataGridView grid)
    {
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(42, 74, 130);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.EnableHeadersVisualStyles = false;

        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 255);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(200, 220, 255);
        grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(20, 30, 60);
    }

    private Panel BuildMatrizFooter(List<MatrizRow> data, List<ZonaProyecto> zonas)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };

        var lblInfo = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            Text = $"{data.Count} partidas con al menos una zona cubicada · {zonas.Count} zonas activas"
        };

        var btnExportar = ActionButton("Exportar CSV", Color.White, AppTheme.Navy, 110);
        btnExportar.Dock = DockStyle.Right;
        btnExportar.Click += (_, _) => ExportarMatrizCsv(data, zonas);

        panel.Controls.Add(lblInfo);
        panel.Controls.Add(btnExportar);
        return panel;
    }

    // ── Exportar CSV ────────────────────────────────────────────────────────

    private void ExportarMatrizCsv(List<MatrizRow> data, List<ZonaProyecto> zonas)
    {
        using var dlg = new SaveFileDialog
        {
            Title = "Exportar matriz de zonas",
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"MatrizZonas_{DateTime.Now:yyyyMMdd}.csv",
            DefaultExt = "csv"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            using var sw = new System.IO.StreamWriter(dlg.FileName, false, System.Text.Encoding.UTF8);

            // Header
            var header = new System.Text.StringBuilder();
            header.Append("Código;Descripción;Ud.;Total Qty");
            foreach (var z in zonas)
                header.Append($";{EscCsv(z.Nombre)} Qty;{EscCsv(z.Nombre)} {ProjectCurrencyLabel()}");
            header.Append($";Total {ProjectCurrencyLabel()}");
            sw.WriteLine(header);

            foreach (var row in data)
            {
                var line = new System.Text.StringBuilder();
                line.Append($"{EscCsv(row.Codigo)};{EscCsv(row.Descripcion)};{EscCsv(row.Unidad)};{row.TotalQty:N3}");
                for (int z = 0; z < zonas.Count; z++)
                {
                    line.Append(row.CantidadesPorZona[z] != 0
                        ? $";{row.CantidadesPorZona[z]:N3};{row.CostosPorZona[z]:N2}"
                        : ";;");
                }
                line.Append($";{row.TotalCosto:N2}");
                sw.WriteLine(line);
            }

            // Fila totales
            var totLine = new System.Text.StringBuilder();
            totLine.Append("TOTAL;;;");
            decimal grandTotal = 0;
            for (int z = 0; z < zonas.Count; z++)
            {
                decimal t = data.Sum(r => r.CostosPorZona[z]);
                grandTotal += t;
                totLine.Append(';');
                totLine.Append($";{t:N2}");
            }
            totLine.Append($";{grandTotal:N2}");
            sw.WriteLine(totLine);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error al exportar: {ex.Message}", "Exportar CSV",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        MessageBox.Show("Exportación completada.", "Exportar CSV",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static string EscCsv(string v) =>
        v.Contains(';') || v.Contains('"') || v.Contains('\n')
            ? $"\"{v.Replace("\"", "\"\"")}\""
            : v;

    private string FormatCurrency(decimal v) =>
        v.ToString(ProjectCurrencyNumberFormat(), CultureInfo.InvariantCulture);
}

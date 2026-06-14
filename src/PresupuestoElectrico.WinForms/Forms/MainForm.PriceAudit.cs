using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowPriceAudit()
    {
        SaveCurrentUiStateSafe();
        workspace.Controls.Add(BuildPriceAuditCard());
    }

    private Panel BuildPriceAuditCard()
    {

        var card = CleanCard("AUDITORÍA DE PRECIOS", "Origen, fecha, proveedor, moneda, UF usada, usuario, última actualización y estado de cada precio usado");

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root);
        root.BringToFront();

        var trace = services.PriceTraceability.Build(Materiales, Cubicacion, Apus, CreateProjectSnapshot().Proyecto, UserDisplayName());
        int missing = trace.Count(x => x.Estado == PriceTraceStatus.FaltaPrecio);
        int stale = trace.Count(x => x.Estado == PriceTraceStatus.PrecioVencido);
        int manual = trace.Count(x => x.Estado == PriceTraceStatus.ManualSinRespaldo || x.Estado == PriceTraceStatus.ImportadoSinValidar);

        var summary = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(250, 252, 255),
            ForeColor = missing > 0 ? AppTheme.Red : AppTheme.Navy,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(14, 0, 14, 0),
            Text = $"Registros: {trace.Count:N0}   ·   Falta precio: {missing:N0}   ·   Precios vencidos: {stale:N0}   ·   Manual/importado sin validar: {manual:N0}"
        };
        root.Controls.Add(summary, 0, 0);

        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.Columns.Add("Estado", "ESTADO");
        grid.Columns.Add("Codigo", "CÓDIGO");
        grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        grid.Columns.Add("Unidad", "UD");
        grid.Columns.Add("Precio", "PRECIO UF");
        grid.Columns.Add("Moneda", "MONEDA");
        grid.Columns.Add("Uf", "UF USADA CLP");
        grid.Columns.Add("Proveedor", "PROVEEDOR");
        grid.Columns.Add("Origen", "ORIGEN");
        grid.Columns.Add("Fecha", "FECHA PRECIO");
        grid.Columns.Add("Usuario", "USUARIO");
        grid.Columns.Add("UsadoEn", "USADO EN");
        grid.Columns.Add("Obs", "OBSERVACIÓN");

        grid.Columns["Estado"].Width = 130;
        grid.Columns["Codigo"].Width = 120;
        grid.Columns["Descripcion"].Width = 320;
        grid.Columns["Unidad"].Width = 55;
        grid.Columns["Precio"].Width = 95;
        grid.Columns["Moneda"].Width = 80;
        grid.Columns["Uf"].Width = 110;
        grid.Columns["Proveedor"].Width = 160;
        grid.Columns["Origen"].Width = 140;
        grid.Columns["Fecha"].Width = 105;
        grid.Columns["Usuario"].Width = 130;
        grid.Columns["UsadoEn"].Width = 140;
        grid.Columns["Obs"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

        foreach (var row in trace)
        {
            int idx = grid.Rows.Add(
                row.EstadoTexto,
                row.Codigo,
                row.Descripcion,
                row.Unidad,
                row.PrecioUf.ToString("N4"),
                row.Moneda,
                row.UfUsadaClp > 0m ? row.UfUsadaClp.ToString("N0") : "",
                row.Proveedor,
                row.Origen,
                row.FechaPrecio.ToString("yyyy-MM-dd"),
                row.Usuario,
                row.UsadoEn,
                row.Observacion);

            var dgRow = grid.Rows[idx];
            if (row.Estado != PriceTraceStatus.OK)
            {
                dgRow.DefaultCellStyle.ForeColor = row.Estado == PriceTraceStatus.FaltaPrecio ? AppTheme.Red : AppTheme.Orange;
                dgRow.DefaultCellStyle.BackColor = row.Estado == PriceTraceStatus.FaltaPrecio ? Color.FromArgb(255, 245, 245) : Color.FromArgb(255, 250, 240);
            }
        }

        root.Controls.Add(grid, 0, 1);
        status.Text = $"Auditoría de precios: {trace.Count:N0} registro(s), {missing:N0} sin precio";

        return card;
    }
}

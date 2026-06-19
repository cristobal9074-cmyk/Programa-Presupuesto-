using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    private MaterialRow? ShowMaterialPicker(string search, List<MaterialRow> matches)
    {
        if (matches == null || matches.Count == 0) return null;

        using var form = new Form
        {
            Text = $"Seleccionar material: {search}",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(760, 430),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var rootPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        form.Controls.Add(rootPanel);

        var title = new Label
        {
            Text = $"Resultados para: {search}",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        rootPanel.Controls.Add(title, 0, 0);

        var help = new Label
        {
            Text = "Doble clic o Enter para seleccionar. Escribe en el buscador para filtrar.",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Table(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        rootPanel.Controls.Add(help, 0, 1);

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            Font = AppTheme.Fonts.Table()
        };

        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        grid.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);

        grid.Columns.Add("Codigo", "CÓDIGO");
        grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        grid.Columns.Add("Unidad", "UD");
        grid.Columns.Add("Precio", $"PRECIO {ProjectCurrencyLabel()}");
        grid.Columns.Add("Marca", "MARCA");
        grid.Columns.Add("Antiguedad", "ANTIGÜEDAD");

        grid.Columns["Codigo"].FillWeight = 16;
        grid.Columns["Descripcion"].FillWeight = 48;
        grid.Columns["Unidad"].FillWeight = 7;
        grid.Columns["Precio"].FillWeight = 13;
        grid.Columns["Marca"].FillWeight = 8;
        grid.Columns["Antiguedad"].FillWeight = 8;
        AppTheme.ApplyGridHeaderTypography(grid);

        foreach (var m in matches.OrderBy(m => m.Codigo).Take(12))
        {
            int rowIndex = grid.Rows.Add(
                m.Codigo,
                m.Descripcion,
                m.Unidad,
                ConvertUfToProjectCurrency(m.MatUf + m.MoUf).ToString(ProjectCurrencyNumberFormat()),
                string.IsNullOrWhiteSpace(m.Marca) ? "—" : m.Marca,
                FormatMaterialPriceAge(m));

            ApplyMaterialPickerAgeStyle(grid.Rows[rowIndex], m);
        }

        rootPanel.Controls.Add(grid, 0, 2);

        MaterialRow? selected = null;

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.Panel
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        rootPanel.Controls.Add(footer, 0, 3);

        var count = new Label
        {
            Text = $"{matches.Count} materiales encontrados",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Table(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        footer.Controls.Add(count, 0, 0);

        var btnOk = new Button
        {
            Text = "Seleccionar",
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Blue,
            ForeColor = AppTheme.OnPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(8, 8, 4, 6)
        };
        btnOk.FlatAppearance.BorderSize = 0;

        var btnCancel = new Button
        {
            Text = "Cancelar",
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Navy,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(4, 8, 0, 6)
        };
        btnCancel.FlatAppearance.BorderColor = AppTheme.Border;

        footer.Controls.Add(btnOk, 1, 0);
        footer.Controls.Add(btnCancel, 2, 0);

        void choose()
        {
            if (grid.CurrentRow == null) return;
            string code = Convert.ToString(grid.CurrentRow.Cells["Codigo"].Value) ?? "";
            selected = matches.FirstOrDefault(m =>
                string.Equals(m.Codigo, code, StringComparison.OrdinalIgnoreCase));
            form.DialogResult = DialogResult.OK;
            form.Close();
        }

        grid.CellDoubleClick += (_, _) => choose();
        grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                choose();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                form.DialogResult = DialogResult.Cancel;
                form.Close();
            }
        };

        btnOk.Click += (_, _) => choose();
        btnCancel.Click += (_, _) =>
        {
            form.DialogResult = DialogResult.Cancel;
            form.Close();
        };

        form.Shown += (_, _) =>
        {
            if (grid.Rows.Count > 0)
            {
                grid.CurrentCell = grid.Rows[0].Cells["Codigo"];
                grid.Rows[0].Selected = true;
                grid.Focus();
            }
        };

        return form.ShowDialog(this) == DialogResult.OK ? selected : null;
    }

    private static string FormatMaterialPriceAge(MaterialRow material)
    {
        int days = material?.PrecioAntiguedadDias ?? 0;
        if (days <= 0) return "Hoy";
        if (days == 1) return "1 día";
        return $"{days:N0} días";
    }

    private static void ApplyMaterialPickerAgeStyle(DataGridViewRow row, MaterialRow material)
    {
        var grid = row?.DataGridView;
        if (grid == null || material == null || !grid.Columns.Contains("Antiguedad")) return;
        int days = material.PrecioAntiguedadDias;
        var cell = row!.Cells["Antiguedad"];
        cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        cell.Style.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        if (days <= 60)
        {
            cell.Style.BackColor = AppTheme.SuccessSoft;
            cell.Style.ForeColor = AppTheme.Green;
        }
        else if (days <= 180)
        {
            cell.Style.BackColor = AppTheme.WarningSoft;
            cell.Style.ForeColor = AppTheme.Amber;
        }
        else
        {
            cell.Style.BackColor = AppTheme.ErrorSoft;
            cell.Style.ForeColor = AppTheme.Red;
        }
    }



}

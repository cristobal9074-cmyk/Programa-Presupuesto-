using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class PriceUpdateReviewForm : Form
{
    private readonly DataGridView _grid;
    private readonly bool _frozenProject;
    private Label? _errorLabel;

    public IReadOnlyList<PriceBankPriceUpdate> SelectedUpdates { get; private set; } = Array.Empty<PriceBankPriceUpdate>();

    public PriceUpdateReviewForm(
        IReadOnlyList<PriceBankPriceUpdate> updates,
        bool frozenProject,
        string projectTitle)
    {
        _frozenProject = frozenProject;
        Text = frozenProject
            ? "Actualizar precios congelados — revisión obligatoria"
            : "Actualizar precios desde banco";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(920, 480);
        ClientSize = new Size(980, 520);
        BackColor = AppTheme.Panel;
        Font = AppTheme.Fonts.Body();

        var header = new Label
        {
            Dock = DockStyle.Top,
            Height = frozenProject ? 72 : 52,
            Padding = AppTheme.Pad(16, 12, 16, 8),
            Text = frozenProject
                ? $"El presupuesto «{projectTitle}» tiene precios congelados.\nRevisa cada cambio antes/después y confirma solo los que quieras aplicar."
                : $"Se encontraron {updates.Count} materiales con precios más recientes en el banco.\nMarca los cambios a aplicar en este proyecto.",
            ForeColor = frozenProject ? AppTheme.State.Warning.Foreground : AppTheme.TextDark,
            BackColor = frozenProject ? AppTheme.WarningSoft : AppTheme.PanelSoft
        };
        Controls.Add(header);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = AppTheme.Pad(12, 8, 16, 12),
            BackColor = AppTheme.Panel
        };
        Controls.Add(footer);

        var btnApply = new Button
        {
            Text = "Aplicar seleccionados",
            Width = 150,
            Height = AppTheme.Metrics.ButtonHeight,
            BackColor = AppTheme.Navy,
            ForeColor = AppTheme.OnPrimary,
            FlatStyle = FlatStyle.Flat
        };
        btnApply.FlatAppearance.BorderSize = 0;
        btnApply.Click += (_, _) => ConfirmSelection(updates);

        var btnCancel = new Button
        {
            Text = "Cancelar",
            Width = 100,
            Height = AppTheme.Metrics.ButtonHeight,
            DialogResult = DialogResult.Cancel
        };
        _errorLabel = new Label
        {
            AutoSize = true,
            ForeColor = AppTheme.Red,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
            Text = "",
            Margin = new Padding(4, 0, 0, 0)
        };
        footer.Controls.Add(btnApply);
        footer.Controls.Add(btnCancel);
        footer.Controls.Add(_errorLabel);
        CancelButton = btnCancel;

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = AppTheme.Panel
        };
        ProfessionalUiStyles.ApplyExcelGrid(_grid);

        var colApply = new DataGridViewCheckBoxColumn
        {
            Name = "Aplicar",
            HeaderText = "✓",
            Width = 36,
            TrueValue = true,
            FalseValue = false
        };
        _grid.Columns.Add(colApply);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Codigo", HeaderText = "Código", ReadOnly = true, FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Descripcion", HeaderText = "Descripción", ReadOnly = true, FillWeight = 28 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MatAntes", HeaderText = "MAT antes", ReadOnly = true, FillWeight = 10 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MatDespues", HeaderText = "MAT después", ReadOnly = true, FillWeight = 10 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MoAntes", HeaderText = "M.O. antes", ReadOnly = true, FillWeight = 10 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "MoDespues", HeaderText = "M.O. después", ReadOnly = true, FillWeight = 10 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Proveedor", HeaderText = "Proveedor", ReadOnly = true, FillWeight = 14 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha", HeaderText = "Fecha precio", ReadOnly = true, FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Moneda", HeaderText = "Moneda", ReadOnly = true, FillWeight = 8 });

        foreach (var update in updates)
        {
            int rowIndex = _grid.Rows.Add(
                true,
                update.Codigo,
                update.Descripcion,
                FormatUf(update.MatUfAnterior),
                FormatUf(update.MatUfNuevo),
                FormatUf(update.MoUfAnterior),
                FormatUf(update.MoUfNuevo),
                string.IsNullOrWhiteSpace(update.ProveedorNuevo) ? update.ProveedorAnterior : $"{update.ProveedorAnterior} → {update.ProveedorNuevo}",
                $"{FormatDate(update.FechaPrecioAnterior)} → {FormatDate(update.FechaPrecioNuevo)}",
                string.IsNullOrWhiteSpace(update.MonedaNueva) || update.MonedaAnterior == update.MonedaNueva
                    ? update.MonedaNueva
                    : $"{update.MonedaAnterior} → {update.MonedaNueva}");
            _grid.Rows[rowIndex].Tag = update;
        }

        Controls.Add(_grid);
        _grid.BringToFront();
    }

    private void ConfirmSelection(IReadOnlyList<PriceBankPriceUpdate> allUpdates)
    {
        var selected = new List<PriceBankPriceUpdate>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.IsNewRow) continue;
            bool apply = row.Cells["Aplicar"].Value is true;
            if (!apply) continue;
            if (row.Tag is PriceBankPriceUpdate update)
                selected.Add(update);
        }

        if (selected.Count == 0)
        {
            if (_errorLabel != null) _errorLabel.Text = "Selecciona al menos un material para actualizar.";
            return;
        }

        if (_frozenProject)
        {
            var confirm = MessageBox.Show(
                this,
                $"Vas a modificar {selected.Count} precios congelados del presupuesto.\n¿Confirmas la actualización?",
                "Confirmar cambio de precios congelados",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
        }

        SelectedUpdates = selected;
        DialogResult = DialogResult.OK;
        Close();
    }

    private static string FormatUf(decimal value) => value.ToString("N4", CultureInfo.CurrentCulture);

    private static string FormatDate(DateTime value)
        => value == default || value == DateTime.MinValue ? "—" : value.ToString("dd/MM/yyyy");
}

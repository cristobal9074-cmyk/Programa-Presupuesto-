using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ConjuntoBulkApplyForm : Form
{
    private readonly CheckedListBox _partidas;
    private readonly ComboBox _conjuntos;
    private readonly RadioButton _soloCubicacion;
    private readonly RadioButton _cubicacionApu;
    private readonly CheckBox _reemplazar;
    private readonly Label _errorLabel;

    public ConjuntoElectricoRow? SelectedConjunto { get; private set; }
    public ConjuntoApplyMode ApplyMode => _cubicacionApu.Checked ? ConjuntoApplyMode.CubicacionYApu : ConjuntoApplyMode.CubicacionOnly;
    public bool ReplaceCubicacion => _reemplazar.Checked;
    public IReadOnlyList<ItemizadoRow> SelectedPartidas => _partidas.CheckedItems.Cast<ItemizadoRow>().ToList();

    public ConjuntoBulkApplyForm(
        IReadOnlyList<ConjuntoElectricoRow> conjuntos,
        IReadOnlyList<ItemizadoRow> partidas,
        string? preselectConjuntoId = null)
    {
        Text = "Aplicar conjunto eléctrico a partidas";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(720, 520);
        ClientSize = new Size(760, 540);
        BackColor = AppTheme.Panel;
        Font = AppTheme.Fonts.Body();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = AppTheme.Pad(16)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Elige un conjunto y las partidas destino. Puedes aplicar solo cubicación o cubicación + APU con merma y herramientas.",
            ForeColor = AppTheme.TextDark
        }, 0, 0);

        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _conjuntos = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var c in conjuntos.OrderBy(x => x.Codigo, StringComparer.OrdinalIgnoreCase))
            _conjuntos.Items.Add(c);
        if (_conjuntos.Items.Count > 0)
        {
            int idx = 0;
            if (!string.IsNullOrWhiteSpace(preselectConjuntoId))
            {
                for (int i = 0; i < _conjuntos.Items.Count; i++)
                {
                    if (_conjuntos.Items[i] is ConjuntoElectricoRow row &&
                        string.Equals(row.Id, preselectConjuntoId, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
            }
            _conjuntos.SelectedIndex = idx;
        }
        top.Controls.Add(new Label { Text = "Conjunto", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(FontStyle.Bold) }, 0, 0);
        top.Controls.Add(_conjuntos, 1, 0);
        layout.Controls.Add(top, 0, 1);

        _partidas = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
        foreach (var p in partidas.Where(x => !x.EsTitulo))
            _partidas.Items.Add(p, true);
        layout.Controls.Add(_partidas, 0, 2);

        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        _soloCubicacion = new RadioButton { Text = "Solo cubicación (materiales)", AutoSize = true, Checked = true };
        _cubicacionApu = new RadioButton { Text = "Cubicación + APU (MO, merma, herramientas)", AutoSize = true };
        _reemplazar = new CheckBox { Text = "Reemplazar cubicación existente de cada partida", AutoSize = true, Checked = true };
        options.Controls.Add(_soloCubicacion);
        options.Controls.Add(_cubicacionApu);
        options.Controls.Add(_reemplazar);
        layout.Controls.Add(options, 0, 3);

        _errorLabel = new Label
        {
            AutoSize = true,
            ForeColor = AppTheme.Red,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
            Text = "",
            Margin = new System.Windows.Forms.Padding(4, 0, 0, 0)
        };

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var ok = new Button { Text = "Aplicar", Width = 110, Height = AppTheme.Metrics.ButtonHeight, BackColor = AppTheme.Navy, ForeColor = AppTheme.OnPrimary, FlatStyle = FlatStyle.Flat };
        ok.FlatAppearance.BorderSize = 0;
        ok.Click += (_, _) =>
        {
            if (_conjuntos.SelectedItem is not ConjuntoElectricoRow conjunto)
            {
                _errorLabel.Text = "Selecciona un conjunto.";
                return;
            }
            if (SelectedPartidas.Count == 0)
            {
                _errorLabel.Text = "Marca al menos una partida.";
                return;
            }
            SelectedConjunto = conjunto;
            DialogResult = DialogResult.OK;
            Close();
        };
        var cancel = new Button { Text = "Cancelar", Width = 100, DialogResult = DialogResult.Cancel };
        footer.Controls.Add(ok);
        footer.Controls.Add(cancel);
        footer.Controls.Add(_errorLabel);
        layout.Controls.Add(footer, 0, 4);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}

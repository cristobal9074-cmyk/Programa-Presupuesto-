using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Constructor de formularios etiqueta + campo con alineación vertical consistente.
///
/// Centraliza el patrón repetido en los diálogos (TableLayoutPanel de 2 columnas,
/// columna de etiqueta de ancho fijo, filas a la altura del input) para que la etiqueta
/// quede siempre centrada con el alto de 36px del campo y no "flotando" arriba.
///
/// Uso:
/// <code>
/// var panel = new FormRowBuilder()
///     .Row("Nombre cliente", txtNombre)
///     .Row("RUT", txtRut)
///     .Multiline("Notas", txtNotas, height: 96)
///     .Section("Comercial")
///     .Row("Moneda", cboMoneda)
///     .FullWidth(buttonsPanel)
///     .Build();
/// </code>
/// </summary>
public sealed class FormRowBuilder
{
    private sealed record RowSpec(string Label, Control? Control, int Height, bool IsSection, bool IsFullWidth, bool Grow);

    private readonly List<RowSpec> _rows = new();
    private readonly int _labelColumnWidth;
    private readonly bool _boldLabels;

    public FormRowBuilder(int labelColumnWidth = AppTheme.FormLabelColumnWidth, bool boldLabels = true)
    {
        _labelColumnWidth = Math.Max(80, labelColumnWidth);
        _boldLabels = boldLabels;
    }

    /// <summary>Fila estándar etiqueta + campo a la altura de un input (36px).</summary>
    public FormRowBuilder Row(string label, Control control)
    {
        _rows.Add(new RowSpec(label, control ?? throw new ArgumentNullException(nameof(control)),
            AppTheme.Metrics.InputHeight, false, false, false));
        return this;
    }

    /// <summary>Fila para campos de varias líneas (notas, descripciones). La etiqueta se ancla arriba.</summary>
    public FormRowBuilder Multiline(string label, Control control, int height = AppTheme.Metrics.MultilineInputHeight)
    {
        _rows.Add(new RowSpec(label, control ?? throw new ArgumentNullException(nameof(control)),
            Math.Max(AppTheme.Metrics.InputHeight, height), false, false, false));
        return this;
    }

    /// <summary>Encabezado de sección que ocupa el ancho completo.</summary>
    public FormRowBuilder Section(string title)
    {
        _rows.Add(new RowSpec(title, null, 30, true, false, false));
        return this;
    }

    /// <summary>Control que ocupa ambas columnas (paneles, barras de botones, separadores).</summary>
    public FormRowBuilder FullWidth(Control control, int height = AppTheme.Metrics.ButtonHeight)
    {
        _rows.Add(new RowSpec(string.Empty, control ?? throw new ArgumentNullException(nameof(control)),
            Math.Max(1, height), false, true, false));
        return this;
    }

    /// <summary>Control que ocupa ambas columnas y absorbe el espacio sobrante (rellena la altura).</summary>
    public FormRowBuilder FullWidthFill(Control control)
    {
        _rows.Add(new RowSpec(string.Empty, control ?? throw new ArgumentNullException(nameof(control)),
            0, false, true, true));
        return this;
    }

    public TableLayoutPanel Build()
    {
        int scaledLabelWidth = AppTheme.Scale(_labelColumnWidth);
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = _rows.Count,
            AutoScroll = true,
            Padding = AppTheme.Pad(AppTheme.Scale(AppTheme.SpaceMD)),
            BackColor = AppTheme.Panel,
            GrowStyle = TableLayoutPanelGrowStyle.AddRows
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, scaledLabelWidth));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        for (int i = 0; i < _rows.Count; i++)
        {
            var spec = _rows[i];
            table.RowStyles.Add(spec.Grow
                ? new RowStyle(SizeType.Percent, 100f)
                : new RowStyle(SizeType.Absolute, AppTheme.Scale(spec.Height)));

            if (spec.IsSection)
            {
                var header = BuildSectionLabel(spec.Label);
                table.Controls.Add(header, 0, i);
                table.SetColumnSpan(header, 2);
                continue;
            }

            if (spec.IsFullWidth)
            {
                spec.Control!.Margin = AppTheme.Pad(0, AppTheme.Scale(AppTheme.SpaceXS));
                table.Controls.Add(spec.Control, 0, i);
                table.SetColumnSpan(spec.Control, 2);
                continue;
            }

            // Multiline rows anchor the label to the top; single-line rows center it.
            bool multiline = spec.Height > AppTheme.Metrics.InputHeight;
            var label = BuildFieldLabel(spec.Label, multiline);
            table.Controls.Add(label, 0, i);

            spec.Control!.Dock = DockStyle.Fill;
            spec.Control.Margin = AppTheme.Pad(0, AppTheme.Scale(AppTheme.SpaceXS));
            table.Controls.Add(spec.Control, 1, i);
        }

        return table;
    }

    private Label BuildFieldLabel(string text, bool multiline)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            // MiddleLeft centra la etiqueta con el alto del input → alineación vertical correcta.
            TextAlign = multiline ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft,
            Padding = multiline ? AppTheme.Pad(0, AppTheme.SpaceSM, AppTheme.SpaceSM, 0) : AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0),
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(_boldLabels ? FontStyle.Bold : FontStyle.Regular),
            BackColor = Color.Transparent
        };
    }

    private static Label BuildSectionLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Padding = AppTheme.Pad(0, AppTheme.SpaceSM, 0, AppTheme.SpaceXS),
            BackColor = Color.Transparent
        };
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly HashSet<IntPtr> readableLayoutAppliedHandles = new();


    /// <summary>
    /// Hist. STARTUP FIX:
    /// Ejecuta acciones diferidas solo cuando el formulario/control ya tiene Handle.
    /// Evita el error de WinForms: "No se puede llamar a Invoke o BeginInvoke
    /// hasta que se haya creado el identificador de ventana" durante el inicio.
    /// </summary>
    private void SafeBeginInvoke(Action action, Control? owner = null)
    {
        if (action == null) return;

        Control target = owner ?? this;
        if (target.IsDisposed || target.Disposing) return;

        void RunSafely()
        {
            if (target.IsDisposed || target.Disposing) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                ReportHandledException(ex, "Ejecución diferida de interfaz", showUser: false);
            }
        }

        try
        {
            if (target.IsHandleCreated)
            {
                target.BeginInvoke((Action)RunSafely);
                return;
            }

            EventHandler? handler = null;
            handler = (_, _) =>
            {
                target.HandleCreated -= handler;
                if (target.IsDisposed || target.Disposing) return;

                try
                {
                    target.BeginInvoke((Action)RunSafely);
                }
                catch
                {
                    RunSafely();
                }
            };

            target.HandleCreated += handler;
        }
        catch
        {
            RunSafely();
        }
    }

    private void InstallReadableTextLayoutGuard()
    {
        Application.Idle += (_, _) => ApplyReadableTextLayoutToOpenDialogs();
    }

    private void ApplyReadableTextLayoutToOpenDialogs()
    {
        try
        {
            foreach (Form form in Application.OpenForms.Cast<Form>().ToArray())
            {
                if (form == this) continue;
                if (!form.IsHandleCreated || form.IsDisposed) continue;
                if (!readableLayoutAppliedHandles.Add(form.Handle)) continue;

                ApplyReadableTextLayoutTo(form);

                // Hist.: en modo oscuro, tematizar también los diálogos modales (muchos se
                // crean con BackColor = Color.White literal). El fondo del propio Form no lo
                // toca el tematizador recursivo, así que se ajusta aquí.
                if (AppTheme.IsDarkMode)
                {
                    if (IsHardcodedLight(form.BackColor)) form.BackColor = AppTheme.Bg;
                    ApplyCurrentVisualTheme(form);
                }

                form.PerformLayout();
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Ajuste visual de ventanas emergentes", showUser: false);
        }
    }

    /// <summary>
    /// Hist. THEME RESPONSIVE FONT FIX:
    /// Ajuste global posterior a cada navegación. Aplica AppTheme tokens y evita textos tapados por TextBox,
    /// botones cortados, encabezados de grilla sobrepuestos y filas demasiado bajas
    /// cuando Windows aplica DPI/escala de pantalla diferente a 100%.
    /// </summary>
    private void ApplyReadableTextLayout()
    {
        try
        {
            if (workspace != null && !workspace.IsDisposed)
                ApplyReadableTextLayoutTo(workspace);

            if (header != null && !header.IsDisposed)
                ApplyReadableTextLayoutTo(header);

            if (toolbar != null && !toolbar.IsDisposed)
                ApplyReadableTextLayoutTo(toolbar);

            if (modernStatusBar != null && !modernStatusBar.IsDisposed)
                ApplyReadableTextLayoutTo(modernStatusBar);

            if (string.Equals(currentPage, "Cubicacion", StringComparison.OrdinalIgnoreCase))
                ApplyCubicacionReadableLayout();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Ajuste visual de textos", showUser: false);
        }
    }

    private static void ApplyReadableTextLayoutTo(Control root)
    {
        root.SuspendLayout();
        try
        {
            AppTheme.ApplyDesignSystem(root);
            AppTheme.NormalizeUnsupportedTransparentBackColors(root);

            var controls = EnumerateControls(root).ToList();

            foreach (var control in controls)
                ConfigureReadableControl(control);

            foreach (var table in controls.OfType<TableLayoutPanel>())
            {
                NormalizeTableColumns(table);
                NormalizeTableRows(table);
            }

            foreach (var grid in controls.OfType<DataGridView>())
                NormalizeReadableGrid(grid);
        }
        finally
        {
            root.ResumeLayout(true);
        }
    }

    private static IEnumerable<Control> EnumerateControls(Control root)
    {
        yield return root;

        foreach (Control child in root.Controls)
        {
            foreach (var nested in EnumerateControls(child))
                yield return nested;
        }
    }

    private static void ConfigureReadableControl(Control control)
    {
        if (control is StatusPill)
            return;

        if (control is Label label)
        {
            label.UseMnemonic = false;

            // En formularios de datos y cards de contenido es mejor mostrar el texto
            // completo que ocultarlo con "...". Solo mantenemos elipsis en barras
            // compactas donde el espacio horizontal es realmente variable.
            bool compactChromeLabel = label.FindForm() is MainForm &&
                (label.Parent is FlowLayoutPanel || string.Equals(label.Name, "lblTitleBarProject", StringComparison.OrdinalIgnoreCase));

            if (!label.AutoSize)
                label.AutoEllipsis = compactChromeLabel;

            int textHeight = TextRenderer.MeasureText("Áy", label.Font).Height;
            int minLabelHeight = Math.Max(24, textHeight + 8);

            if (label.Dock is DockStyle.Top or DockStyle.Bottom && label.Height > 0 && label.Height < minLabelHeight)
                label.Height = minLabelHeight;

            if (label.Dock == DockStyle.Fill)
                label.Margin = ExpandPadding(label.Margin, 0, 2, 0, 2);

            return;
        }

        if (control is MaterialTextBox mtb)
        {
            mtb.Font = EnsureMinimumFont(mtb.Font, AppTheme.Fonts.Body().SizeInPoints);
            int mtbMinHeight = AppTheme.Scale(mtb.Multiline ? AppTheme.Metrics.MultilineInputHeight : AppTheme.Metrics.InputHeight, mtb);
            mtb.MinimumSize = new Size(mtb.MinimumSize.Width, mtbMinHeight);
            mtb.Margin = ExpandPadding(mtb.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xs, AppTheme.Spacing.Md);
            if (!mtb.Multiline && mtb.Height < mtbMinHeight) mtb.Height = mtbMinHeight;
            return;
        }

        if (control is TextBox txt)
        {
            txt.Font = EnsureMinimumFont(txt.Font, AppTheme.Fonts.Body().SizeInPoints);
            txt.Margin = ExpandPadding(txt.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xs, AppTheme.Spacing.Md);
            int txtMinHeight = AppTheme.Scale(txt.Multiline ? AppTheme.Metrics.MultilineInputHeight : AppTheme.Metrics.InputHeight, txt);
            txt.MinimumSize = new Size(txt.MinimumSize.Width, txtMinHeight);
            if (!txt.Multiline && txt.Height < txtMinHeight) txt.Height = txtMinHeight;
            return;
        }

        if (control is ComboBox combo)
        {
            combo.Font = EnsureMinimumFont(combo.Font, AppTheme.Fonts.Body().SizeInPoints);
            combo.Margin = ExpandPadding(combo.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xs, AppTheme.Spacing.Md);
            combo.MinimumSize = new Size(combo.MinimumSize.Width, AppTheme.Scale(AppTheme.Metrics.InputHeight, combo));
            return;
        }

        if (control is Button button)
        {
            button.Font = EnsureMinimumFont(button.Font, AppTheme.Fonts.BodySmall().SizeInPoints);
            int buttonMinHeight = AppTheme.Scale(AppTheme.Metrics.ButtonHeight, button);
            button.MinimumSize = new Size(button.MinimumSize.Width, buttonMinHeight);
            if (button.Height < buttonMinHeight) button.Height = buttonMinHeight;
            button.Margin = ExpandPadding(button.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Xxs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xxs);
        }
    }

    private static void NormalizeTableColumns(TableLayoutPanel table)
    {
        if (table.ColumnCount < 2 || table.ColumnStyles.Count < 2)
            return;

        var first = table.ColumnStyles[0];
        if (first.SizeType != SizeType.Absolute)
            return;

        bool looksLikeForm = false;
        int maxNeeded = 0;

        foreach (Control child in table.Controls)
        {
            if (table.GetColumn(child) != 0 || child is not Label label)
                continue;

            string text = label.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            maxNeeded = Math.Max(maxNeeded, AppTheme.PreferredLabelWidth(text, label.Font, AppTheme.CompactFormLabelColumnWidth, 280));

            if (text.Length >= 10)
                looksLikeForm = true;
        }

        if (!looksLikeForm || maxNeeded <= 0)
            return;

        // Solo ampliar tablas de formulario. No toca dashboards ni grillas
        // porque quedan protegidos por el límite de ancho existente.
        if (first.Width < maxNeeded && first.Width <= 230)
            first.Width = maxNeeded;
    }

    private static void NormalizeTableRows(TableLayoutPanel table)
    {
        if (table.RowCount <= 0 || table.RowStyles.Count == 0)
            return;

        int rows = Math.Min(table.RowCount, table.RowStyles.Count);
        for (int row = 0; row < rows; row++)
        {
            var style = table.RowStyles[row];
            if (style.SizeType != SizeType.Absolute)
                continue;

            // Mantiene separadores decorativos de 0-18 px sin alterarlos.
            if (style.Height <= 18)
                continue;

            int minHeight = 0;
            foreach (Control child in table.Controls)
            {
                int childRow = table.GetRow(child);
                int rowSpan = Math.Max(1, table.GetRowSpan(child));
                bool belongsToRow = row >= childRow && row < childRow + rowSpan;
                if (!belongsToRow)
                    continue;

                if (child is TextBox or ComboBox or SearchBox)
                    minHeight = Math.Max(minHeight, AppTheme.Metrics.InputHeight + 8);

                if (child is Button)
                    minHeight = Math.Max(minHeight, AppTheme.Metrics.ButtonHeight + 8);

                if (child is FlowLayoutPanel flow && flow.Controls.OfType<Button>().Any())
                    minHeight = Math.Max(minHeight, AppTheme.Metrics.ButtonHeight + 12);

                if (child is Label label)
                {
                    int manualLines = Math.Max(1, (label.Text ?? string.Empty).Split('\n').Length);
                    int lineHeight = Math.Max(22, TextRenderer.MeasureText("Áy", label.Font).Height + 8);
                    int estimated = lineHeight * manualLines;

                    if ((label.Text?.Length ?? 0) > 70 || manualLines > 1)
                        minHeight = Math.Max(minHeight, Math.Min(92, estimated));
                    else
                        minHeight = Math.Max(minHeight, lineHeight);
                }

                if (table.GetColumnSpan(child) > 1 && child is Label spanLabel && (spanLabel.Text?.Length ?? 0) > 90)
                    minHeight = Math.Max(minHeight, 64);
            }

            if (minHeight > 0 && style.Height < minHeight)
                style.Height = minHeight;
        }
    }

    private static void NormalizeReadableGrid(DataGridView grid)
    {
        if (grid.IsDisposed)
            return;

        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight;
        grid.RowTemplate.Height = AppTheme.Metrics.GridRowHeight;
        AppTheme.ApplyGridHeaderTypography(grid);
        grid.DefaultCellStyle.Padding = MaxPadding(grid.DefaultCellStyle.Padding, AppTheme.Pad(AppTheme.Spacing.Sm, AppTheme.Spacing.Xxs));
        grid.ColumnHeadersDefaultCellStyle.Padding = MaxPadding(grid.ColumnHeadersDefaultCellStyle.Padding, AppTheme.Pad(AppTheme.Spacing.Sm, AppTheme.Spacing.Xxs));
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.HeaderText = AppTheme.ToDisplaySentenceCase(column.HeaderText);
            column.ToolTipText = string.IsNullOrWhiteSpace(column.ToolTipText)
                ? column.HeaderText
                : column.ToolTipText;
        }

        foreach (DataGridViewRow row in grid.Rows)
        {
            if (!row.IsNewRow)
                row.Height = grid.RowTemplate.Height;
        }
    }

    private void ApplyCubicacionReadableLayout()
    {
        const int rowHeight = AppTheme.Metrics.GridRowHeight;
        const int headerHeight = AppTheme.Metrics.GridHeaderHeight;

        // Hist.: una sola grilla unificada de cubicación.
        if (gridFixed != null && !gridFixed.IsDisposed)
        {
            gridFixed.RowTemplate.Height = rowHeight;
            foreach (DataGridViewRow row in gridFixed.Rows)
                row.Height = rowHeight;
            gridFixed.ColumnHeadersHeight = headerHeight;
            gridFixed.ColumnHeadersVisible = true;
        }
    }

    private static Font EnsureMinimumFont(Font current, float minSize)
    {
        if (current.SizeInPoints >= minSize)
            return current;

        return AppTheme.Fonts.FromLegacySize(minSize, current.Style);
    }

    private static Padding ExpandPadding(Padding current, int left, int top, int right, int bottom)
    {
        return AppTheme.Pad(
            Math.Max(current.Left, left),
            Math.Max(current.Top, top),
            Math.Max(current.Right, right),
            Math.Max(current.Bottom, bottom));
    }

    private static Padding MaxPadding(Padding current, Padding min)
    {
        return AppTheme.Pad(
            Math.Max(current.Left, min.Left),
            Math.Max(current.Top, min.Top),
            Math.Max(current.Right, min.Right),
            Math.Max(current.Bottom, min.Bottom));
    }
}

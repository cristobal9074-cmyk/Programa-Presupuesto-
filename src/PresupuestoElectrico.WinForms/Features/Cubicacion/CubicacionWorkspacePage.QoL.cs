using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    // Hist.: Cubicación QoL / Ergonomía Pro.
    // Mejoras de productividad sin cambiar el motor de cálculo ni el modo virtual.
    private TableLayoutPanel? cubicacionRootLayout;
    private TableLayoutPanel? cubicacionDetailLayout;
    private Panel? cubicacionMedicionPanel;
    private int _cubicacionLeftPanelWidth = CubicacionLeftDefaultWidth;
    private Control? cubicacionLeftCard;
    private Button? btnCubicacionFocusMode;
    private Button? btnCubicacionZonesMode;
    private bool cubicacionFocusMode;
    private bool cubicacionShowAllZones;
    private string cubicacionQuickFilter = "Todas";
    private FlowLayoutPanel? cubicacionFilterChips;
    private TextBox? txtCubicacionFormulaBar;
    private Label? lblCubicacionFormulaContext;
    private Label? lblCubicacionRowStatus;
    private Label? lblCubicacionDelta;
    private Label? lblCubicacionUsedMaterials;

    private Control BuildCubicacionPartidaFilters(TextBox searchBox)
    {
        cubicacionFilterChips = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 6),
            Padding = AppTheme.Pad(0, 0, 0, 0)
        };

        foreach (string filter in new[] { "Todas", "Sin cubicar", "Incompletas", "Falta precio", "Cubicadas" })
        {
            var chip = BuildCubicacionFilterChip(filter);
            chip.Click += (_, _) =>
            {
                cubicacionQuickFilter = filter;
                RefreshCubicacionFilterChips();
                LoadPartidasCubicacionGrid(searchBox.Text);
            };
            cubicacionFilterChips.Controls.Add(chip);
        }

        RefreshCubicacionFilterChips();
        return cubicacionFilterChips;
    }

    private Button BuildCubicacionFilterChip(string filter)
    {
        bool active = string.Equals(cubicacionQuickFilter, filter, StringComparison.OrdinalIgnoreCase);
        // Hist. UI: AutoSize evita que el texto del chip se recorte ("Incompletas",
        // "Cubicadas"). Con la fuente Micro las 5 pestañas caben completas en una fila
        // dentro del panel de partidas. El alto mínimo conserva un objetivo de clic cómodo.
        var btn = new Button
        {
            Text = filter,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 26),
            FlatStyle = FlatStyle.Flat,
            BackColor = active ? AppTheme.Navy : AppTheme.PanelSoft,
            ForeColor = active ? AppTheme.OnPrimary : AppTheme.Navy,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            Margin = AppTheme.Pad(0, 0, 3, 0),
            Padding = AppTheme.Pad(5, 0, 5, 0),
            Cursor = Cursors.Hand,
            Tag = filter
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = active ? AppTheme.Navy : AppTheme.Border;
        btn.FlatAppearance.MouseOverBackColor = active ? AppTheme.Navy : AppTheme.InfoSoft;
        SetContextualToolTip(btn, $"Filtrar partidas: {filter}");
        return btn;
    }

    private void RefreshCubicacionFilterChips()
    {
        if (cubicacionFilterChips == null || cubicacionFilterChips.IsDisposed) return;

        foreach (Control control in cubicacionFilterChips.Controls)
        {
            if (control is not Button btn) continue;
            string filter = Convert.ToString(btn.Tag) ?? btn.Text;
            bool active = string.Equals(cubicacionQuickFilter, filter, StringComparison.OrdinalIgnoreCase);
            btn.BackColor = active ? AppTheme.Navy : AppTheme.PanelSoft;
            btn.ForeColor = active ? AppTheme.OnPrimary : AppTheme.Navy;
            btn.FlatAppearance.BorderColor = active ? AppTheme.Navy : AppTheme.Border;
        }
    }

    private bool PassesCubicacionQuickFilter(ItemizadoRow item, PartidaCompletionState state, PartidaCompletionDetail detail)
    {
        if (item == null) return false;
        string filter = string.IsNullOrWhiteSpace(cubicacionQuickFilter) ? "Todas" : cubicacionQuickFilter;

        if (filter.Equals("Todas", StringComparison.OrdinalIgnoreCase))
            return true;

        if (filter.Equals("Sin cubicar", StringComparison.OrdinalIgnoreCase))
            return !item.EsTitulo && state == PartidaCompletionState.Empty;

        if (filter.Equals("Incompletas", StringComparison.OrdinalIgnoreCase))
            return state == PartidaCompletionState.Incomplete || (item.EsTitulo && detail.PendingPartidas > 0);

        if (filter.Equals("Cubicadas", StringComparison.OrdinalIgnoreCase))
            return !item.EsTitulo && state == PartidaCompletionState.Completed;

        if (filter.Equals("Falta precio", StringComparison.OrdinalIgnoreCase))
        {
            if (item.EsTitulo) return false;
            return Cubicacion.Any(x =>
                string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(x.Codigo) &&
                x.UfUnit == 0m);
        }

        return true;
    }

    private Control BuildCubicacionFormulaBar()
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0, 0, 0, 4),
            Padding = AppTheme.Pad(8, 4, 8, 4)
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        bar.Paint += (_, e) => DrawBorder(bar, e.Graphics);

        lblCubicacionFormulaContext = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Celda actual",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        bar.Controls.Add(lblCubicacionFormulaContext, 0, 0);

        txtCubicacionFormulaBar = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Regular),
            Margin = AppTheme.Pad(0, 0, 8, 0)
        };
        txtCubicacionFormulaBar.KeyDown += CubicacionFormulaBar_KeyDown;
        txtCubicacionFormulaBar.LostFocus += (_, _) => ApplyCubicacionFormulaBarValue(silent: true);
        SetContextualToolTip(txtCubicacionFormulaBar, "Barra tipo Excel. Edita cantidades, fórmulas o código de la celda seleccionada. Enter aplica.");
        bar.Controls.Add(txtCubicacionFormulaBar, 1, 0);

        lblCubicacionRowStatus = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Estado: Sin datos",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true
        };
        bar.Controls.Add(lblCubicacionRowStatus, 2, 0);

        lblCubicacionDelta = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Contrato - | Cubicado - | Dif -",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        bar.Controls.Add(lblCubicacionDelta, 3, 0);

        lblCubicacionUsedMaterials = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Usados: -",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        bar.Controls.Add(lblCubicacionUsedMaterials, 4, 0);

        return bar;
    }

    private void CubicacionFormulaBar_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab)
        {
            ApplyCubicacionFormulaBarValue(silent: false);
            e.SuppressKeyPress = true;
            e.Handled = true;
            gridFixed?.Focus();
            return;
        }

        if (e.KeyCode == Keys.Escape)
        {
            UpdateCubicacionFormulaBar();
            e.SuppressKeyPress = true;
            e.Handled = true;
            gridFixed?.Focus();
        }
    }

    private void ApplyCubicacionFormulaBarValue(bool silent)
    {
        try
        {
            if (txtCubicacionFormulaBar == null || gridFixed == null || gridFixed.CurrentCell == null) return;
            if (string.IsNullOrWhiteSpace(currentItemId)) return;

            int rowIndex = gridFixed.CurrentCell.RowIndex;
            int colIndex = gridFixed.CurrentCell.ColumnIndex;
            if (rowIndex < 0 || colIndex < 0 || colIndex >= gridFixed.Columns.Count) return;

            string value = txtCubicacionFormulaBar.Text.Trim();
            string column = gridFixed.Columns[colIndex].Name;
            var row = services.Cubicacion.GetOrCreateVisualRow(Cubicacion, currentItemId, rowIndex);

            if (IsQtyGridColumn(colIndex))
            {
                int offset = QtyOffsetFromGlobal(colIndex);
                var expressions = NormalizeQtyExpressions(row.QtyExpressions);
                if (offset >= expressions.Length)
                    Array.Resize(ref expressions, offset + 1);
                expressions[offset] = value;
                row.QtyExpressions = TrimQtyExpressions(expressions);
                row.Cantidad = EvaluateStoredQtyExpressions(row);
            }
            else if (column.Equals("FormulaTotal", StringComparison.OrdinalIgnoreCase))
            {
                row.TotalExpression = value;
                row.Cantidad = EvaluateStoredQtyExpressions(row);
            }
            else if (column.Equals("Codigo", StringComparison.OrdinalIgnoreCase))
            {
                row.Codigo = value;
                SaveSingleCubicacionVisualRow(rowIndex, updateKpisAfter: false);
            }
            else
            {
                return;
            }

            InvalidateCubicacionVirtualRows(rowIndex);
            UpdateKpis(services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true));
            MarkProjectDirty("cubicacion");
            RefreshCubicacionCompletionIndicators();
            ApplyCubicacionZoneVisibility();
            UpdateCubicacionFormulaBar();

            if (!silent)
                status.Text = "Valor aplicado desde la barra de fórmula.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Aplicar barra de fórmula de cubicación", showUser: !silent);
        }
    }

    private void CubicacionActiveEditingTextChanged(object? sender, EventArgs e)
    {
        if (sender is not TextBox tb) return;
        if (txtCubicacionFormulaBar == null || txtCubicacionFormulaBar.Focused) return;
        if (gridFixed == null || gridFixed.CurrentCell == null) return;

        txtCubicacionFormulaBar.Text = tb.Text;
        UpdateCubicacionFormulaContextOnly();
    }

    private void UpdateCubicacionFormulaBar()
    {
        try
        {
            if (gridFixed == null || gridFixed.IsDisposed || gridFixed.CurrentCell == null)
            {
                if (lblCubicacionFormulaContext != null) lblCubicacionFormulaContext.Text = "Celda actual";
                if (txtCubicacionFormulaBar != null) txtCubicacionFormulaBar.Text = "";
                return;
            }

            int rowIndex = gridFixed.CurrentCell.RowIndex;
            int colIndex = gridFixed.CurrentCell.ColumnIndex;
            if (rowIndex < 0 || colIndex < 0 || colIndex >= gridFixed.Columns.Count) return;

            string column = gridFixed.Columns[colIndex].Name;
            var row = GetCubicacionVirtualRow(rowIndex);
            string value = "";

            if (row != null)
            {
                if (IsQtyGridColumn(colIndex))
                {
                    int offset = QtyOffsetFromGlobal(colIndex);
                    var expressions = NormalizeQtyExpressions(row.QtyExpressions);
                    if (offset < expressions.Length)
                        value = expressions[offset] ?? "";
                    else if (!expressions.Any(x => !string.IsNullOrWhiteSpace(x)) && offset == 0 && row.Cantidad != 0m)
                        value = FormatQty(row.Cantidad);
                }
                else
                {
                    value = column switch
                    {
                        "Codigo" => row.Codigo,
                        "FormulaTotal" => row.TotalExpression,
                        "Cantidad" => row.Cantidad != 0m ? FormatQty(row.Cantidad) : "",
                        "Mat" => ConvertUfToProjectCurrency(row.MatUf).ToString(ProjectCurrencyNumberFormat()),
                        "Mo" => ConvertUfToProjectCurrency(row.MoUf).ToString(ProjectCurrencyNumberFormat()),
                        "Unit" => ConvertUfToProjectCurrency(row.UfUnit).ToString(ProjectCurrencyNumberFormat()),
                        "Total" => ConvertUfToProjectCurrency(row.UfTotal).ToString(ProjectCurrencyNumberFormat()),
                        "EstadoFila" => GetCubicacionRowStatus(row).Label,
                        _ => ""
                    };
                }
            }

            if (txtCubicacionFormulaBar != null && !txtCubicacionFormulaBar.Focused)
            {
                txtCubicacionFormulaBar.Text = value;
                txtCubicacionFormulaBar.ReadOnly = row == null || !(IsQtyGridColumn(colIndex) || column == "FormulaTotal" || column == "Codigo");
                txtCubicacionFormulaBar.BackColor = txtCubicacionFormulaBar.ReadOnly ? AppTheme.DisabledSurface : AppTheme.Panel;
            }

            UpdateCubicacionFormulaContextOnly();
            UpdateCubicacionRowStatusBadge(row);
            UpdateCubicacionDeltaSummary();
            UpdateCubicacionUsedMaterialsLabel();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Actualizar barra de fórmula de cubicación", showUser: false);
        }
    }

    private void UpdateCubicacionFormulaContextOnly()
    {
        if (lblCubicacionFormulaContext == null || gridFixed == null || gridFixed.CurrentCell == null) return;

        int colIndex = gridFixed.CurrentCell.ColumnIndex;
        string header = colIndex >= 0 && colIndex < gridFixed.Columns.Count
            ? gridFixed.Columns[colIndex].HeaderText
            : "";
        string rowText = (gridFixed.CurrentCell.RowIndex + 1).ToString("N0", CultureInfo.CurrentCulture);
        lblCubicacionFormulaContext.Text = $"Fila {rowText} · {header}";
    }

    private void UpdateCubicacionRowStatusBadge(CubicacionRow? row)
    {
        if (lblCubicacionRowStatus == null) return;

        var statusInfo = GetCubicacionRowStatus(row);
        lblCubicacionRowStatus.Text = $"Estado: {statusInfo.Label}";
        lblCubicacionRowStatus.ForeColor = statusInfo.ForeColor;
        lblCubicacionRowStatus.BackColor = statusInfo.BackColor;
        SetContextualToolTip(lblCubicacionRowStatus, statusInfo.Tooltip);
    }

    private void UpdateCubicacionDeltaSummary()
    {
        if (lblCubicacionDelta == null) return;

        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            lblCubicacionDelta.Text = "Contrato - | Cubicado - | Dif -";
            lblCubicacionDelta.ForeColor = AppTheme.Muted;
            return;
        }

        decimal contrato = item.Cantidad;
        decimal cubicado = services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true).Sum(x => x.Cantidad);
        decimal diff = cubicado - contrato;
        lblCubicacionDelta.Text = $"Contrato {FormatQty(contrato)} {item.Unidad} | Cubicado {FormatQty(cubicado)} | Dif {FormatQty(diff)}";
        lblCubicacionDelta.ForeColor = diff == 0m ? AppTheme.Green : (Math.Abs(diff) <= 0.01m ? AppTheme.Green : AppTheme.Amber);
    }

    private void UpdateCubicacionUsedMaterialsLabel()
    {
        if (lblCubicacionUsedMaterials == null) return;

        var codes = services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true)
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .Select(x => x.Codigo.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToList();

        lblCubicacionUsedMaterials.Text = codes.Count == 0
            ? "Usados: -"
            : "Usados: " + string.Join(", ", codes);
    }

    private (string Label, Color BackColor, Color ForeColor, string Tooltip) GetCubicacionRowStatus(CubicacionRow? row)
    {
        if (row == null || string.IsNullOrWhiteSpace(row.Codigo))
            return ("Vacio", AppTheme.PanelSoft, AppTheme.Muted, "Fila libre para agregar un material.");

        if (HasCubicacionFormulaError(row, out string formulaError))
            return ("Revisar formula", AppTheme.ErrorSoft, AppTheme.Red, formulaError);

        EnsureMaterialSearchIndex();
        string codeKey = NormalizeMaterialSearch(row.Codigo);
        bool existsInCatalog = materialSearchIndex.Any(m => m.CodigoKey.Equals(codeKey, StringComparison.OrdinalIgnoreCase));
        if (!existsInCatalog)
            return ("Codigo no encontrado", AppTheme.WarningSoft, AppTheme.Amber, "El codigo no coincide con la lista de precios.");

        if (row.UfUnit == 0m)
            return ("Falta precio", AppTheme.WarningSoft, AppTheme.Amber, "El material existe, pero su precio unitario está en cero.");

        if (row.Cantidad == 0m)
            return ("Sin cantidad", AppTheme.WarningSoft, AppTheme.Amber, "Tiene material, pero todavia no tiene cantidad cubicada.");

        return ("Correcto", AppTheme.SuccessSoft, AppTheme.Green, "Fila completa: material, precio y cantidad valida.");
    }

    private bool HasCubicacionFormulaError(CubicacionRow row, out string error)
    {
        error = "";
        try
        {
            var variables = BuildQuantityFormulaVariables(row.ItemId);
            var expressions = NormalizeQtyExpressions(row.QtyExpressions);
            for (int i = 0; i < expressions.Length && i < QtyColumnCount; i++)
            {
                string expression = expressions[i] ?? "";
                if (string.IsNullOrWhiteSpace(expression)) continue;
                var result = EvaluateQuantityFormulaSafe(expression, variables, "Validación de fórmula de cubicación");
                if (!result.Success)
                {
                    error = $"Revisar fórmula en {DefaultQtyHeaderLabel(i)}: {expression}";
                    return true;
                }
            }

            if (!string.IsNullOrWhiteSpace(row.TotalExpression))
            {
                var result = EvaluateQuantityFormulaSafe(row.TotalExpression, variables, "Validación de fórmula total");
                if (!result.Success)
                {
                    error = $"Revisar fórmula total: {row.TotalExpression}";
                    return true;
                }
            }
        }
        catch
        {
            error = "No se pudo validar la fórmula de esta fila.";
            return true;
        }

        return false;
    }

    private void CubicacionQoL_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (gridFixed == null || e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= gridFixed.Columns.Count) return;
        if (e.CellStyle == null) return;

        var col = gridFixed.Columns[e.ColumnIndex];
        var row = GetCubicacionVirtualRow(e.RowIndex);

        if (col.Name == "EstadoFila")
        {
            var info = GetCubicacionRowStatus(row);
            e.CellStyle.BackColor = info.BackColor;
            e.CellStyle.ForeColor = info.ForeColor;
            e.CellStyle.Font = AppTheme.Fonts.Caption(FontStyle.Bold);
            e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            return;
        }

        if (IsQtyGridColumn(e.ColumnIndex))
        {
            e.CellStyle.BackColor = AppTheme.InfoSoft;
            e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            return;
        }

        if (col.Name is "Mat" or "Mo" or "Unit" or "Total")
        {
            e.CellStyle.BackColor = AppTheme.PanelSoft;
            e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
    }

    private void CubicacionQoL_CellToolTipTextNeeded(object? sender, DataGridViewCellToolTipTextNeededEventArgs e)
    {
        if (gridFixed == null || e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex >= gridFixed.Columns.Count) return;
        var col = gridFixed.Columns[e.ColumnIndex];
        var row = GetCubicacionVirtualRow(e.RowIndex);

        if (col.Name == "EstadoFila")
        {
            e.ToolTipText = GetCubicacionRowStatus(row).Tooltip;
            return;
        }

        if (IsQtyGridColumn(e.ColumnIndex))
        {
            int offset = QtyOffsetFromGlobal(e.ColumnIndex);
            e.ToolTipText = $"{gridFixed.Columns[e.ColumnIndex].HeaderText}: acepta números o fórmulas. Ej.: 14.5*2+3";
            if (row != null)
            {
                var expressions = NormalizeQtyExpressions(row.QtyExpressions);
                if (offset < expressions.Length && !string.IsNullOrWhiteSpace(expressions[offset]))
                    e.ToolTipText += $"\nActual: {expressions[offset]}";
            }
        }
    }

    private void ApplyCubicacionZoneVisibility()
    {
        try
        {
            if (gridFixed == null || gridFixed.IsDisposed || gridFixed.Columns.Count == 0) return;

            var rows = services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId);
            var headers = GetQtyHeadersForCurrentItem();
            var used = new bool[QtyColumnCount];

            for (int i = 0; i < Math.Min(QtyVisibleColumns, QtyColumnCount); i++)
                used[i] = true;

            foreach (var row in rows)
            {
                var expressions = NormalizeQtyExpressions(row.QtyExpressions);
                for (int i = 0; i < expressions.Length && i < QtyColumnCount; i++)
                {
                    if (!string.IsNullOrWhiteSpace(expressions[i]))
                        used[i] = true;
                }
            }

            for (int i = 0; i < headers.Length && i < QtyColumnCount; i++)
            {
                string header = headers[i] ?? "";
                if (!string.IsNullOrWhiteSpace(header) && !string.Equals(header, DefaultQtyHeaderLabel(i), StringComparison.OrdinalIgnoreCase))
                    used[i] = true;
            }

            int currentQty = gridFixed.CurrentCell != null && IsQtyGridColumn(gridFixed.CurrentCell.ColumnIndex)
                ? QtyOffsetFromGlobal(gridFixed.CurrentCell.ColumnIndex)
                : -1;
            if (currentQty >= 0 && currentQty < QtyColumnCount)
                used[currentQty] = true;

            for (int i = 0; i < QtyColumnCount; i++)
            {
                string name = $"Q{i + 1}";
                if (!gridFixed.Columns.Contains(name)) continue;
                gridFixed.Columns[name].Visible = cubicacionShowAllZones || used[i];
            }

            UpdateCubicacionZonesModeButton();
            cubicacionTotalsPanel?.Invalidate();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Aplicar visibilidad de zonas de cubicación", showUser: false);
        }
    }

    private void ToggleCubicacionZonesMode()
    {
        cubicacionShowAllZones = !cubicacionShowAllZones;
        ApplyCubicacionZoneVisibility();
        status.Text = cubicacionShowAllZones
            ? "Cubicación: mostrando las 50 zonas."
            : "Cubicación: ocultando zonas vacías y dejando visibles las usadas.";
    }

    private void UpdateCubicacionZonesModeButton()
    {
        if (btnCubicacionZonesMode == null || btnCubicacionZonesMode.IsDisposed) return;
        if (gridFixed == null || gridFixed.IsDisposed)
        {
            btnCubicacionZonesMode.Text = "Zonas";
            return;
        }

        int visibleZones = gridFixed.Columns.Cast<DataGridViewColumn>().Count(c => IsQtyColumnName(c.Name) && c.Visible);
        btnCubicacionZonesMode.Text = cubicacionShowAllZones ? "Ocultar vacías" : $"Zonas {visibleZones}";
    }

    private void GoToCubicacionZoneDialog()
    {
        if (gridFixed == null || gridFixed.IsDisposed || gridFixed.Columns.Count == 0) return;

        using var dlg = new Form
        {
            Text = "Ir a zona / plano",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(420, 170),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(14),
            BackColor = AppTheme.Panel
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dlg.Controls.Add(root);

        root.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Escribe número de zona o parte del nombre del encabezado:",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var txt = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body()
        };
        root.Controls.Add(txt, 0, 1);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var go = ActionButton("Ir", AppTheme.Navy, AppTheme.OnPrimary, 86);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 100);
        buttons.Controls.Add(go);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons, 0, 2);

        cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        go.Click += (_, _) => dlg.DialogResult = DialogResult.OK;
        dlg.AcceptButton = go;
        dlg.CancelButton = cancel;

        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        int offset = FindCubicacionZoneOffset(txt.Text);
        if (offset < 0)
        {
            status.Text = "No encontré esa zona.";
            return;
        }

        cubicacionShowAllZones = cubicacionShowAllZones || !IsCubicacionZoneVisible(offset);
        ApplyCubicacionZoneVisibility();
        EnsureQtyColumnVisible(offset);
        int row = Math.Max(0, Math.Min(gridFixed.CurrentCell?.RowIndex ?? 0, gridFixed.Rows.Count - 1));
        gridFixed.Focus();
        gridFixed.CurrentCell = gridFixed.Rows[row].Cells[QtyGlobalFromOffset(offset)];
        gridFixed.BeginEdit(true);
    }

    private bool IsCubicacionZoneVisible(int offset)
    {
        if (gridFixed == null) return false;
        string name = $"Q{offset + 1}";
        return gridFixed.Columns.Contains(name) && gridFixed.Columns[name].Visible;
    }

    private int FindCubicacionZoneOffset(string input)
    {
        string query = (input ?? "").Trim();
        if (string.IsNullOrWhiteSpace(query)) return -1;

        if (int.TryParse(query, NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) ||
            int.TryParse(query, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            int offset = number - 1;
            return offset >= 0 && offset < QtyColumnCount ? offset : -1;
        }

        string normalized = query.ToUpperInvariant();
        for (int i = 0; i < QtyColumnCount; i++)
        {
            string name = $"Q{i + 1}";
            string header = gridFixed != null && gridFixed.Columns.Contains(name) ? gridFixed.Columns[name].HeaderText : DefaultQtyHeaderLabel(i);
            if (header.ToUpperInvariant().Contains(normalized))
                return i;
        }

        return -1;
    }

    private void ToggleCubicacionFocusMode()
    {
        if (cubicacionRootLayout == null || cubicacionRootLayout.ColumnStyles.Count == 0) return;

        cubicacionFocusMode = !cubicacionFocusMode;
        cubicacionRootLayout.SuspendLayout();
        try
        {
            cubicacionRootLayout.ColumnStyles[0].Width = cubicacionFocusMode ? 0 : _cubicacionLeftPanelWidth;
            if (cubicacionLeftCard != null && !cubicacionLeftCard.IsDisposed)
                cubicacionLeftCard.Visible = !cubicacionFocusMode;
            if (btnCubicacionFocusMode != null && !btnCubicacionFocusMode.IsDisposed)
                btnCubicacionFocusMode.Text = cubicacionFocusMode ? "Salir foco" : "Foco";
        }
        finally
        {
            cubicacionRootLayout.ResumeLayout(true);
        }

        gridFixed?.Focus();
        status.Text = cubicacionFocusMode
            ? "Modo foco activado: más ancho para cubicación."
            : "Modo foco desactivado: panel de partidas visible.";
    }

    private void RepeatLastMaterial()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(currentItemId)) return;
            EndCubicacionGridEdits();
            SaveCubicacionFromGrids();

            var source = services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true)
                .LastOrDefault();
            if (source == null)
            {
                AddEmptyMaterialToCurrent();
                return;
            }

            var copy = CloneCubicacionMaterialOnly(source);
            Cubicacion.Add(copy);
            int absoluteRow = CurrentCubicacionItemRowCount() - 1;
            GoToCubicacionRowPage(absoluteRow);
            LoadCubicacionGrids();
            RefreshCubicacionCompletionIndicators();
            FocusQtyOneOnVisualRow(ToVisualCubicacionRowIndex(absoluteRow));
            status.Text = $"Material repetido sin cantidades: {copy.Codigo}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Repetir último material", showUser: true);
        }
    }

    private void DuplicateCurrentMaterialOnly()
    {
        try
        {
            if (gridFixed == null || string.IsNullOrWhiteSpace(currentItemId)) return;
            int visualRow = GetCurrentCubicacionRowIndex();
            int absoluteRow = ToAbsoluteCubicacionRowIndex(visualRow);
            var rows = Cubicacion.Where(x => x.ItemId == currentItemId).ToList();
            if (absoluteRow < 0 || absoluteRow >= rows.Count) return;

            EndCubicacionGridEdits();
            SaveCubicacionFromGrids();

            var src = rows[absoluteRow];
            var copy = CloneCubicacionMaterialOnly(src);
            int globalIndex = Cubicacion.IndexOf(src);
            if (globalIndex >= 0)
                Cubicacion.Insert(globalIndex + 1, copy);
            else
                Cubicacion.Add(copy);

            int duplicatedAbsoluteRow = absoluteRow + 1;
            GoToCubicacionRowPage(duplicatedAbsoluteRow);
            LoadCubicacionGrids();
            RefreshCubicacionCompletionIndicators();
            FocusQtyOneOnVisualRow(ToVisualCubicacionRowIndex(duplicatedAbsoluteRow));
            status.Text = $"Material duplicado sin cantidades: {copy.Codigo}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Duplicar solo material", showUser: true);
        }
    }

    private CubicacionRow CloneCubicacionMaterialOnly(CubicacionRow src)
    {
        return new CubicacionRow
        {
            ItemId = currentItemId,
            Tipo = src.Tipo,
            Codigo = src.Codigo,
            Descripcion = src.Descripcion,
            Unidad = src.Unidad,
            Cantidad = 0m,
            QtyExpressions = Array.Empty<string>(),
            TotalExpression = "",
            MatUf = src.MatUf,
            MoUf = src.MoUf,
            Area = src.Area,
            MermaPctOverride = src.MermaPctOverride,
            HerramientasPctOverride = src.HerramientasPctOverride,
            RedondeoMultiplo = src.RedondeoMultiplo,
            RedondeoModo = src.RedondeoModo
        };
    }

    private void FocusQtyOneOnVisualRow(int visualRow)
    {
        if (gridFixed == null || gridFixed.IsDisposed || gridFixed.Rows.Count == 0) return;
        int row = Math.Max(0, Math.Min(visualRow, gridFixed.Rows.Count - 1));
        EnsureQtyColumnVisible(0);
        gridFixed.Focus();
        gridFixed.CurrentCell = gridFixed.Rows[row].Cells[QtyGlobalFromOffset(0)];
        gridFixed.BeginEdit(true);
    }

    private void ShowBulkZoneNamesDialog()
    {
        if (string.IsNullOrWhiteSpace(currentItemId)) return;

        using var dlg = new Form
        {
            Text = "Crear nombres de zonas por pisos",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(470, 245),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 5,
            Padding = AppTheme.Pad(14),
            BackColor = AppTheme.Panel
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dlg.Controls.Add(root);

        var title = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Genera encabezados masivos: Piso -3, Piso -2, Piso -1, Piso 1...",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(title, 0, 0);
        root.SetColumnSpan(title, 4);

        root.Controls.Add(FormLabel("Prefijo"), 0, 1);
        var txtPrefix = FormTextBox("Piso");
        root.Controls.Add(txtPrefix, 1, 1);
        root.Controls.Add(FormLabel("Desde"), 2, 1);
        var txtFrom = FormTextBox("-3");
        root.Controls.Add(txtFrom, 3, 1);

        root.Controls.Add(FormLabel("Hasta"), 0, 2);
        var txtTo = FormTextBox("15");
        root.Controls.Add(txtTo, 1, 2);
        root.Controls.Add(FormLabel("Omitir 0"), 2, 2);
        var chkSkipZero = new CheckBox { Dock = DockStyle.Fill, Checked = true, BackColor = AppTheme.Panel, Text = "Sí", ForeColor = AppTheme.TextDark };
        root.Controls.Add(chkSkipZero, 3, 2);

        var presets = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = AppTheme.Panel };
        var btnZones = ActionButton("Zona A-D", AppTheme.Panel, AppTheme.Navy, 92);
        var btnDeptos = ActionButton("Depto Tipo A-C", AppTheme.Panel, AppTheme.Navy, 128);
        btnZones.Click += (_, _) => ApplyBulkZoneNames(new[] { "Zona A", "Zona B", "Zona C", "Zona D" });
        btnDeptos.Click += (_, _) => ApplyBulkZoneNames(new[] { "Depto Tipo A", "Depto Tipo B", "Depto Tipo C" });
        presets.Controls.Add(btnZones);
        presets.Controls.Add(btnDeptos);
        root.Controls.Add(presets, 0, 3);
        root.SetColumnSpan(presets, 4);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Crear", AppTheme.Navy, AppTheme.OnPrimary, 96);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 100);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons, 0, 4);
        root.SetColumnSpan(buttons, 4);

        cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        ok.Click += (_, _) =>
        {
            if (!int.TryParse(txtFrom.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int from)) return;
            if (!int.TryParse(txtTo.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int to)) return;

            var labels = new List<string>();
            int step = from <= to ? 1 : -1;
            for (int n = from; step > 0 ? n <= to : n >= to; n += step)
            {
                if (chkSkipZero.Checked && n == 0) continue;
                labels.Add($"{txtPrefix.Text.Trim()} {n}".Trim());
            }
            ApplyBulkZoneNames(labels);
            dlg.DialogResult = DialogResult.OK;
        };
        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;

        dlg.ShowDialog(this);
    }

    private Label FormLabel(string text) => new()
    {
        Dock = DockStyle.Fill,
        Text = text,
        ForeColor = AppTheme.Navy,
        Font = AppTheme.Fonts.Caption(FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleLeft
    };

    private TextBox FormTextBox(string text) => new()
    {
        Dock = DockStyle.Fill,
        Text = text,
        BackColor = AppTheme.PanelSoft,
        ForeColor = AppTheme.TextDark,
        Font = AppTheme.Fonts.Body(),
        Margin = AppTheme.Pad(0, 4, 8, 4)
    };

    private void ApplyBulkZoneNames(IEnumerable<string> labels)
    {
        try
        {
            var clean = labels.Where(x => !string.IsNullOrWhiteSpace(x)).Take(QtyColumnCount).ToList();
            if (clean.Count == 0) return;

            PushUndoPoint("Crear nombres de zonas", captureUiState: false);
            for (int i = 0; i < clean.Count; i++)
                SaveZoneHeaderLabel(i, clean[i]);

            cubicacionShowAllZones = false;
            ApplyCubicacionZoneVisibility();
            status.Text = $"Zonas creadas: {clean.Count:N0} encabezado(s).";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Crear nombres masivos de zonas", showUser: true);
        }
    }
}

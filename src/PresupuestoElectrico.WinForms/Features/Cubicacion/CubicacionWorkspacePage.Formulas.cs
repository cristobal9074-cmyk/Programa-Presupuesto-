using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    internal string[] NormalizeQtyExpressions(string[]? expressions)
    {
        var result = new string[QtyColumnCount];
        if (expressions == null) return result;

        for (int i = 0; i < Math.Min(QtyColumnCount, expressions.Length); i++)
            result[i] = expressions[i] ?? "";

        return result;
    }


    private QuantityFormulaResult EvaluateQuantityFormulaSafe(string? expression, IReadOnlyDictionary<string, decimal>? variables, string context)
    {
        try
        {
            var result = QuantityFormulaService.Evaluate(expression, variables);
            if (!result.Success)
                return result;

            if (result.Value == decimal.MinValue || result.Value == decimal.MaxValue)
                return new QuantityFormulaResult(0m, false, "Resultado fuera de rango.");

            return result;
        }
        catch (DivideByZeroException)
        {
            return new QuantityFormulaResult(0m, false, "División por cero.");
        }
        catch (OverflowException)
        {
            return new QuantityFormulaResult(0m, false, "Resultado demasiado grande para una cantidad.");
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, context, showUser: false);
            return new QuantityFormulaResult(0m, false, ex.Message);
        }
    }

    private string[] GetQtyExpressionsForVisualRow(int row)
    {
        if (gridFixed == null || row < 0 || row >= gridFixed.Rows.Count)
            return Array.Empty<string>();

        if (UseCubicacionVirtualMode())
        {
            var virtualRow = GetCubicacionVirtualRow(row);
            if (virtualRow == null) return Array.Empty<string>();
            return TrimQtyExpressions(NormalizeQtyExpressions(virtualRow.QtyExpressions)
                .Take(QtyColumnCount)
                .ToArray());
        }

        var values = new string[Math.Min(QtyColumnCount, gridFixed.Columns.Count)];
        for (int c = 0; c < values.Length; c++)
            values[c] = (Convert.ToString(gridFixed.Rows[row].Cells[c].Value) ?? "").Trim();

        int last = values.Length - 1;
        while (last >= 0 && string.IsNullOrWhiteSpace(values[last])) last--;
        if (last < 0) return Array.Empty<string>();

        Array.Resize(ref values, last + 1);
        return values;
    }


    private Dictionary<string, decimal> BuildQuantityFormulaVariables(string itemId)
    {
        var variables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["m2"] = metrosCuadrados,
            ["metros_cuadrados"] = metrosCuadrados,
            ["valor_uf"] = valorUfClp,
            ["uf_clp"] = valorUfClp,
            ["dolar_clp"] = tipoCambioUsdClp,
            ["gastos_generales_pct"] = gastosGeneralesPct,
            ["utilidad_pct"] = utilidadPct,
            ["herramientas_pct"] = herramientasPct,
            ["mermas_pct"] = mermasPct,
            ["riesgo_pct"] = riesgoPct,
            ["descuento_pct"] = descuentoPct,
            ["iva_pct"] = ivaPct
        };

        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, itemId, StringComparison.OrdinalIgnoreCase));
        if (item != null)
        {
            variables["cantidad_item"] = item.Cantidad;
            variables["cantidad_partida"] = item.Cantidad;
        }

        foreach (var kv in projectVariables)
        {
            if (QuantityFormulaService.IsValidVariableName(kv.Key))
                variables[QuantityFormulaService.NormalizeVariableName(kv.Key)] = kv.Value;
        }

        return variables;
    }


    private void ApplyQtyCellFormulaFeedback(int row, int col, string raw, QuantityFormulaResult result)
    {
        if (gridFixed == null) return;
        if (row < 0 || row >= gridFixed.Rows.Count || col < 0 || col >= gridFixed.Columns.Count) return;

        var cell = gridFixed.Rows[row].Cells[col];
        bool empty = string.IsNullOrWhiteSpace(raw);

        if (empty)
        {
            cell.Style.BackColor = AppTheme.DisabledSurface;
            cell.Style.ForeColor = AppTheme.TextDark;
            cell.ToolTipText = "Cantidad o fórmula. Ej.: 14.5*2+3";
            return;
        }

        if (result.Success)
        {
            bool formulaLike = QuantityFormulaService.IsFormulaLike(raw);
            cell.Style.BackColor = formulaLike ? AppTheme.SuccessSoft : AppTheme.DisabledSurface;
            cell.Style.ForeColor = AppTheme.TextDark;
            cell.ToolTipText = formulaLike
                ? $"{raw} = {FormatQty(result.Value)}"
                : $"Cantidad = {FormatQty(result.Value)}";
            return;
        }

        cell.Style.BackColor = AppTheme.ErrorSoft;
        cell.Style.ForeColor = AppTheme.Red;
        cell.ToolTipText = result.Error;
    }


    private decimal EvaluateStoredQtyExpressions(CubicacionRow row)
    {
        if (row == null) return 0m;

        var expressions = NormalizeQtyExpressions(row.QtyExpressions);
        bool hasStoredExpressions = expressions.Any(x => !string.IsNullOrWhiteSpace(x));
        if (!hasStoredExpressions && string.IsNullOrWhiteSpace(row.TotalExpression))
            return ApplyCubicacionQuantityRounding(row, row.Cantidad);

        decimal total = 0m;
        var variables = BuildQuantityFormulaVariables(row.ItemId);
        var zoneValues = new decimal[expressions.Length];

        for (int i = 0; i < expressions.Length; i++)
        {
            string expression = expressions[i] ?? string.Empty;
            if (string.IsNullOrWhiteSpace(expression))
            {
                zoneValues[i] = 0m;
                continue;
            }

            var result = EvaluateQuantityFormulaSafe(expression, variables, "Evaluar fórmula de cantidad almacenada");
            if (result.Success)
            {
                zoneValues[i] = result.Value;
                total += result.Value;
            }
        }

        AddZoneVariables(row.ItemId, variables, zoneValues);

        string totalFormula = (row.TotalExpression ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(totalFormula))
        {
            var totalResult = EvaluateQuantityFormulaSafe(totalFormula, variables, "Evaluar fórmula total de cantidad");
            if (totalResult.Success)
                total = totalResult.Value;
        }

        return ApplyCubicacionQuantityRounding(row, total);
    }


    private void AddZoneVariables(string itemId, Dictionary<string, decimal> variables, IReadOnlyList<decimal> zoneValues)
    {
        var headers = GetQtyHeadersForItemId(itemId);
        for (int i = 0; i < zoneValues.Count; i++)
        {
            decimal value = zoneValues[i];
            variables[$"q{i + 1}"] = value;
            variables[$"zona{i + 1}"] = value;
            variables[$"zona_{i + 1}"] = value;

            string header = i < headers.Length ? headers[i] : string.Empty;
            string key = NormalizeFormulaVariableName(header);
            if (QuantityFormulaService.IsValidVariableName(key))
                variables[key] = value;
        }

        variables["zonas_total"] = zoneValues.Sum();
        variables["q_total"] = zoneValues.Sum();
    }


    private string[] GetQtyHeadersForItemId(string itemId)
    {
        if (!string.IsNullOrWhiteSpace(itemId) && qtyHeadersByItem.TryGetValue(itemId, out var headers))
            return NormalizeQtyExpressions(headers);

        var defaults = new string[QtyColumnCount];
        for (int i = 0; i < QtyColumnCount; i++)
            defaults[i] = DefaultQtyHeaderLabel(i);
        return defaults;
    }


    private static string NormalizeFormulaVariableName(string? label)
    {
        string raw = (label ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;

        var chars = new List<char>(raw.Length);
        bool lastWasUnderscore = false;
        foreach (char original in raw)
        {
            char ch = original switch
            {
                'á' or 'à' or 'ä' or 'â' => 'a',
                'é' or 'è' or 'ë' or 'ê' => 'e',
                'í' or 'ì' or 'ï' or 'î' => 'i',
                'ó' or 'ò' or 'ö' or 'ô' => 'o',
                'ú' or 'ù' or 'ü' or 'û' => 'u',
                'ñ' => 'n',
                _ => original
            };

            if (char.IsLetterOrDigit(ch) || ch == '_')
            {
                chars.Add(ch);
                lastWasUnderscore = false;
            }
            else if (!lastWasUnderscore)
            {
                chars.Add('_');
                lastWasUnderscore = true;
            }
        }

        string key = new string(chars.ToArray()).Trim('_');
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        if (!(char.IsLetter(key[0]) || key[0] == '_')) key = "z_" + key;
        return key;
    }


    private static decimal ApplyCubicacionQuantityRounding(CubicacionRow row, decimal value)
    {
        if (row == null || row.RedondeoMultiplo <= 0m) return value;
        decimal multiple = row.RedondeoMultiplo;
        if (multiple <= 0m) return value;

        string mode = (row.RedondeoModo ?? "").Trim().ToUpperInvariant();
        decimal ratio = value / multiple;
        return mode switch
        {
            "ARRIBA" or "CEIL" or "SUPERIOR" => Math.Ceiling(ratio) * multiple,
            "ABAJO" or "FLOOR" or "INFERIOR" => Math.Floor(ratio) * multiple,
            "CERCANO" or "ROUND" or "REDONDEAR" => Math.Round(ratio, 0, MidpointRounding.AwayFromZero) * multiple,
            _ => value
        };
    }


    private void RecalculateAllCubicacionQuantitiesFromStoredExpressions()
    {
        foreach (var row in Cubicacion)
        {
            if ((row.QtyExpressions != null && row.QtyExpressions.Any(x => !string.IsNullOrWhiteSpace(x))) || !string.IsNullOrWhiteSpace(row.TotalExpression))
                row.Cantidad = EvaluateStoredQtyExpressions(row);
        }
    }


    private void ShowQuantityVariablesDialog()
    {
        using var form = new Form
        {
            Text = "Variables de cantidad del proyecto",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(720, 560),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        form.Controls.Add(layout);

        var help = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Crea variables para usar en las celdas grises de cantidad. Ej.: largo_corredor = 42.5, luego escribe largo_corredor * 1.1. También existen variables automáticas: m2, metros_cuadrados, cantidad_item, valor_uf, dolar_clp, gastos_generales_pct, utilidad_pct.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(help, 0, 0);

        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.AllowUserToAddRows = true;
        grid.AllowUserToDeleteRows = true;
        grid.ReadOnly = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.Columns.Add("Nombre", "VARIABLE");
        grid.Columns.Add("Valor", "VALOR");
        grid.Columns["Nombre"].FillWeight = 55;
        grid.Columns["Valor"].FillWeight = 45;
        grid.Columns["Nombre"].ToolTipText = "Solo letras, números y guion bajo. Debe comenzar con letra o _.";
        grid.Columns["Valor"].ToolTipText = "Número. Puede usar punto o coma decimal.";
        layout.Controls.Add(grid, 0, 1);

        foreach (var kv in projectVariables.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            grid.Rows.Add(kv.Key, FormatQty(kv.Value));

        var preview = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Ejemplo de celda: 14.5 * 2 + 3  →  32\nEjemplo con variable: largo_corredor * 1.1",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(preview, 0, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 120);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 120);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 3);

        cancel.Click += (_, _) => form.Close();
        ok.Click += (_, _) =>
        {
            var next = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();

            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                string name = QuantityFormulaService.NormalizeVariableName(Convert.ToString(row.Cells["Nombre"].Value));
                string valueText = Convert.ToString(row.Cells["Valor"].Value) ?? "";

                if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(valueText)) continue;

                if (!QuantityFormulaService.IsValidVariableName(name))
                {
                    errors.Add($"Variable inválida: '{name}'. Usa solo letras, números y _; debe comenzar con letra o _." );
                    continue;
                }

                if (next.ContainsKey(name))
                {
                    errors.Add($"Variable duplicada: {name}.");
                    continue;
                }

                decimal value = ParseDecimal(valueText);
                next[name] = value;
            }

            if (errors.Count > 0)
            {
                MessageBox.Show(
                    "Corrige las variables antes de guardar:\n\n" + string.Join("\n", errors.Take(12)),
                    "Variables de cantidad",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            PushUndoPoint("Editar variables de cantidad");
            projectVariables.Clear();
            foreach (var kv in next.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
                projectVariables[kv.Key] = kv.Value;

            RecalculateAllCubicacionQuantitiesFromStoredExpressions();
            MarkProjectDirty();
            if (currentPage == "Cubicacion") LoadCubicacionGrids();
            RefreshCubicacionCompletionIndicators();
            status.Text = $"Variables actualizadas: {projectVariables.Count:N0}. Cantidades recalculadas.";
            form.DialogResult = DialogResult.OK;
            form.Close();
        };

        form.AcceptButton = ok;
        form.CancelButton = cancel;
        form.ShowDialog(this);
    }




}

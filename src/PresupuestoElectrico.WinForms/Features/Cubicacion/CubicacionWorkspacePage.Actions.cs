using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    private void CubicacionEditingTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (HandleCubicacionItemNavigationShortcut(e)) return;

        bool editingCodigoCell =
            ReferenceEquals(sender, currentCodigoEditor) &&
            gridFixed != null &&
            gridFixed.CurrentCell != null &&
            gridFixed.IsCurrentCellInEditMode &&
            gridFixed.Columns[gridFixed.CurrentCell.ColumnIndex].Name == "Codigo";

        if (editingCodigoCell &&
            inlineMaterialPanel != null &&
            inlineMaterialPanel.Visible &&
            inlineMaterialList != null)
        {
            if (e.KeyCode == Keys.Down)
            {
                if (inlineMaterialList.Items.Count > 0)
                    inlineMaterialList.SelectedIndex = Math.Min(inlineMaterialList.Items.Count - 1, inlineMaterialList.SelectedIndex + 1);
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.Up)
            {
                if (inlineMaterialList.Items.Count > 0)
                    inlineMaterialList.SelectedIndex = Math.Max(0, inlineMaterialList.SelectedIndex - 1);
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab)
            {
                if (SelectInlineMaterial())
                {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    return;
                }
            }

            if (e.KeyCode == Keys.Escape)
            {
                HideInlineMaterialSuggest();
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }
        }

        if (e.Shift && e.KeyCode == Keys.Enter)
        {
            if (gridFixed != null && gridFixed.CurrentCell != null && IsQtyGridColumn(gridFixed.CurrentCell.ColumnIndex))
            {
                gridFixed.EndEdit();
                MoveQtyCellLeft();
                e.SuppressKeyPress = true;
                e.Handled = true;
            }
            return;
        }

        if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Tab) return;

        if (gridFixed == null || gridFixed.CurrentCell == null) return;
        if (!gridFixed.Focused && !gridFixed.IsCurrentCellInEditMode && !gridFixed.ContainsFocus) return;

        int currentColumn = gridFixed.CurrentCell.ColumnIndex;
        bool isQtyCell = IsQtyGridColumn(currentColumn);
        bool isCodigoCell2 = gridFixed.Columns[currentColumn].Name == "Codigo";

        int editedRow = gridFixed.CurrentCell.RowIndex;
        if (isQtyCell && editingQtyRow >= 0) editedRow = editingQtyRow;
        if (!isQtyCell && editingFixedRow >= 0) editedRow = editingFixedRow;

        if (isCodigoCell2 && sender is TextBox tb)
        {
            gridFixed.Rows[editedRow].Cells["Codigo"].Value = tb.Text.Trim();
        }

        gridFixed.EndEdit();
        SaveSingleCubicacionVisualRow(editedRow);

        if (isCodigoCell2)
        {
            // Tras confirmar el código, saltar a la primera celda de cantidad de la misma fila.
            int r = editedRow;
            if (r >= 0 && r < gridFixed.Rows.Count)
            {
                gridFixed.Focus();
                gridFixed.CurrentCell = gridFixed.Rows[Math.Max(0, r)].Cells[QtyGlobalFromOffset(0)];
                EnsureQtyColumnVisible(0);
                gridFixed.BeginEdit(true);
            }
        }
        else if (isQtyCell)
        {
            MoveQtyCellRight();
        }

        e.SuppressKeyPress = true;
        e.Handled = true;
    }


    internal void CubicacionGrid_KeyDown(object? sender, KeyEventArgs e)
    {
        if (HandleCubicacionItemNavigationShortcut(e)) return;
        if (sender is not DataGridView g || g.CurrentCell == null) return;

        if (e.Shift && e.KeyCode == Keys.Enter)
        {
            try
            {
                int currentColumn = g.CurrentCell.ColumnIndex;
                if (IsQtyGridColumn(currentColumn))
                {
                    g.EndEdit();
                    MoveQtyCellLeft();
                }
            }
            catch (Exception ex)
            {
                ReportHandledException(ex, "Navegación hacia atrás en cubicación", showUser: false);
            }

            e.SuppressKeyPress = true;
            e.Handled = true;
            return;
        }

        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Tab)
        {
            try
            {
                int currentColumn = g.CurrentCell.ColumnIndex;
                bool isQtyCell = IsQtyGridColumn(currentColumn);
                bool isCodigoCell = gridFixed.Columns[currentColumn].Name == "Codigo";

                if (isCodigoCell)
                {
                    string value = Convert.ToString(gridFixed.CurrentCell.Value) ?? "";
                    if (value.Contains("|"))
                        gridFixed.CurrentCell.Value = value.Split('|')[0].Trim();
                }

                int editedRow = g.CurrentCell.RowIndex;
                if (isQtyCell && editingQtyRow >= 0) editedRow = editingQtyRow;
                if (!isQtyCell && editingFixedRow >= 0) editedRow = editingFixedRow;

                g.EndEdit();
                SaveSingleCubicacionVisualRow(editedRow);

                if (isCodigoCell)
                {
                    int r = editedRow;
                    if (r >= 0 && r < gridFixed.Rows.Count)
                    {
                        gridFixed.Focus();
                        gridFixed.CurrentCell = gridFixed.Rows[r].Cells[QtyGlobalFromOffset(0)];
                        EnsureQtyColumnVisible(0);
                        gridFixed.BeginEdit(true);
                    }
                }
                else if (isQtyCell)
                {
                    MoveQtyCellRight();
                }
            }
            catch (Exception ex)
            {
                ReportHandledException(ex, "Navegación de grilla de cubicación", showUser: false);
            }

            e.SuppressKeyPress = true;
            e.Handled = true;
        }
    }


    private void MoveQtyCellRight()
    {
        if (gridFixed.CurrentCell == null) return;
        int row = gridFixed.CurrentCell.RowIndex;
        int globalCol = gridFixed.CurrentCell.ColumnIndex;
        int offset = QtyOffsetOrZero(globalCol);

        if (offset < QtyColumnCount - 1)
        {
            offset++;
        }
        else
        {
            row = Math.Min(row + 1, gridFixed.Rows.Count - 1);
            offset = 0;
        }

        EnsureQtyColumnVisible(offset);
        gridFixed.Focus();
        gridFixed.CurrentCell = gridFixed.Rows[row].Cells[QtyGlobalFromOffset(offset)];
        UpdateCubicacionFormulaBar();
        gridFixed.BeginEdit(true);
    }


    private void MoveQtyCellLeft()
    {
        if (gridFixed.CurrentCell == null) return;
        int row = gridFixed.CurrentCell.RowIndex;
        int globalCol = gridFixed.CurrentCell.ColumnIndex;
        int offset = QtyOffsetOrZero(globalCol);

        if (offset > 0)
        {
            offset--;
        }
        else
        {
            row = Math.Max(0, row - 1);
            offset = QtyColumnCount - 1;
        }

        EnsureQtyColumnVisible(offset);
        gridFixed.Focus();
        gridFixed.CurrentCell = gridFixed.Rows[row].Cells[QtyGlobalFromOffset(offset)];
        UpdateCubicacionFormulaBar();
        gridFixed.BeginEdit(true);
    }


    private string lastKpiItemId = "";
    private int lastKpiCubicacionVersion = -1;
    private int lastKpiRowCount = -1;
    private decimal lastKpiMaterialUf = 0m;
    private decimal lastKpiManoObraUf = 0m;
    private decimal lastKpiTotalUf = 0m;

    private void UpdateKpis(List<CubicacionRow> rows)
    {
        rows ??= new List<CubicacionRow>();
        int cubicacionVersion = projectSession.GetScopeVersion("cubicacion");
        bool canReuse = string.Equals(lastKpiItemId, currentItemId, StringComparison.OrdinalIgnoreCase)
            && lastKpiCubicacionVersion == cubicacionVersion
            && lastKpiRowCount == rows.Count;

        decimal material;
        decimal manoObra;
        decimal total;

        if (canReuse)
        {
            material = lastKpiMaterialUf;
            manoObra = lastKpiManoObraUf;
            total = lastKpiTotalUf;
        }
        else
        {
            var totals = services.BudgetCalculation.GetDirectCostTotals(rows);
            material = totals.Material;
            manoObra = totals.ManoObra;
            total = totals.Total;

            lastKpiItemId = currentItemId;
            lastKpiCubicacionVersion = cubicacionVersion;
            lastKpiRowCount = rows.Count;
            lastKpiMaterialUf = material;
            lastKpiManoObraUf = manoObra;
            lastKpiTotalUf = total;
        }

        // Hist.: KPIs en una línea para el footer compacto.
        lblKpiMat.Text = $"Mat. {FormatMoneyFromUf(material)}";
        lblKpiMo.Text = $"M.O. {FormatMoneyFromUf(manoObra)}";
        lblKpiTotal.Text = $"Total partida {FormatMoneyFromUf(total)}";

        UpdateCubicacionTotals();
        UpdateCubicacionFormulaBar();
    }

    private void AddEmptyMaterialToCurrent()
    {
        if (string.IsNullOrWhiteSpace(currentItemId)) return;

        Cubicacion.Add(new CubicacionRow
        {
            ItemId = currentItemId,
            Tipo = "MAT",
            Codigo = "",
            Descripcion = "",
            Unidad = "",
            Cantidad = 0,
            MatUf = 0,
            MoUf = 0,
            Area = "General"
        });

        int absoluteRow = CurrentCubicacionItemRowCount() - 1;
        GoToCubicacionRowPage(absoluteRow);
        LoadCubicacionGrids();

        int row = ToVisualCubicacionRowIndex(absoluteRow);
        if (row >= 0 && row < gridFixed.Rows.Count)
        {
            gridFixed.Focus();
            gridFixed.CurrentCell = gridFixed.Rows[row].Cells["Codigo"];
            gridFixed.BeginEdit(true);
        }
    }


    private void AddMaterialToCurrent(string code)
    {
        if (string.IsNullOrWhiteSpace(currentItemId)) return;
        var mat = Materiales.FirstOrDefault(x => x.Codigo == code) ?? Materiales.First();
        Cubicacion.Add(new CubicacionRow
        {
            ItemId = currentItemId,
            Tipo = mat.Categoria == "Equipo" ? "EQ" : "MAT",
            Codigo = mat.Codigo,
            Descripcion = mat.Descripcion,
            Unidad = mat.Unidad,
            Cantidad = 1,
            MatUf = mat.MatUf,
            MoUf = mat.MoUf,
            Area = "Servicios Comunes"
        });
        GoToCubicacionRowPage(CurrentCubicacionItemRowCount() - 1);
        LoadCubicacionGrids();
        RefreshCubicacionCompletionIndicators();
    }


    private void DuplicateCurrentMaterial(bool preserveKeyboardContext = false)
    {
        try
        {
            if (gridFixed == null || string.IsNullOrWhiteSpace(currentItemId)) return;
            int r = GetCurrentCubicacionRowIndex();
            int currentCol = gridFixed.CurrentCell?.ColumnIndex ?? -1;
            bool wasInQtyGrid = IsQtyGridColumn(currentCol) && (ContainsFocusSafe(gridFixed) || gridFixed.IsCurrentCellInEditMode);
            int qtyColumn = QtyOffsetOrZero(currentCol);
            bool wasInFixedGrid = !wasInQtyGrid && (ContainsFocusSafe(gridFixed) || gridFixed.IsCurrentCellInEditMode);
            if (r < 0) return;

            EndCubicacionGridEdits();
            SaveCubicacionFromGrids();

            int absoluteRow = ToAbsoluteCubicacionRowIndex(r);
            var rows = Cubicacion.Where(x => x.ItemId == currentItemId).ToList();
            if (absoluteRow < 0 || absoluteRow >= rows.Count) return;

            var src = rows[absoluteRow];
            var copy = new CubicacionRow
            {
                ItemId = currentItemId,
                Tipo = src.Tipo,
                Codigo = src.Codigo,
                Descripcion = src.Descripcion,
                Unidad = src.Unidad,
                Cantidad = src.Cantidad,
                QtyExpressions = (src.QtyExpressions ?? Array.Empty<string>()).ToArray(),
                MatUf = src.MatUf,
                MoUf = src.MoUf,
                Area = src.Area
            };

            int globalIndex = Cubicacion.IndexOf(src);
            if (globalIndex >= 0)
                Cubicacion.Insert(globalIndex + 1, copy);
            else
                Cubicacion.Add(copy);

            int duplicatedAbsoluteRow = absoluteRow + 1;
            GoToCubicacionRowPage(duplicatedAbsoluteRow);
            LoadCubicacionGrids();
            RefreshCubicacionCompletionIndicators();

            if (gridFixed == null || gridFixed.IsDisposed) return;
            int duplicatedRow = Math.Max(0, Math.Min(ToVisualCubicacionRowIndex(duplicatedAbsoluteRow), Math.Max(0, gridFixed.Rows.Count - 1)));
            if (preserveKeyboardContext && wasInQtyGrid && gridFixed.Rows.Count > 0 && gridFixed.Columns.Count > 0)
            {
                int col = Math.Max(0, Math.Min(qtyColumn, QtyColumnCount - 1));
                int row = Math.Max(0, Math.Min(duplicatedRow, gridFixed.Rows.Count - 1));
                EnsureQtyColumnVisible(col);
                gridFixed.Focus();
                gridFixed.CurrentCell = gridFixed.Rows[row].Cells[QtyGlobalFromOffset(col)];
            }
            else
            {
                SelectCubicacionVisualRow(duplicatedRow, focusCodigo: wasInFixedGrid || !preserveKeyboardContext, beginEdit: false);
            }

            status.Text = "Fila duplicada. F2 edita código; Alt+↓/↑ cambia de partida.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Duplicar fila de cubicación", showUser: true);
        }
    }


    private void DuplicateCurrentCubicacionRowFromKeyboard()
    {
        PushUndoPoint("Duplicar fila de cubicación");
        DuplicateCurrentMaterial(preserveKeyboardContext: true);
    }


    private void FocusCodigoCellForCurrentCubicacionRow(bool beginEdit)
    {
        int row = GetCurrentCubicacionRowIndex();
        EndCubicacionGridEdits();
        SelectCubicacionVisualRow(row, focusCodigo: true, beginEdit);
        status.Text = "Edición de código. Escribe para buscar insumo; Enter confirma.";
    }


    private void SelectCubicacionVisualRow(int rowIndex, bool focusCodigo, bool beginEdit)
    {
        try
        {
            if (gridFixed == null || gridFixed.IsDisposed || gridFixed.Rows.Count == 0) return;

            int row = Math.Max(0, Math.Min(rowIndex, gridFixed.Rows.Count - 1));
            string columnName = focusCodigo && gridFixed.Columns.Contains("Codigo") ? "Codigo" : gridFixed.Columns[0].Name;

            gridFixed.ClearSelection();
            gridFixed.Focus();
            gridFixed.CurrentCell = gridFixed.Rows[row].Cells[columnName];
            gridFixed.Rows[row].Selected = true;

            if (beginEdit)
                gridFixed.BeginEdit(true);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Seleccionar fila de cubicación", showUser: false);
        }
    }


    private void DeleteCurrentMaterial()
    {
        var rows = Cubicacion.Where(x => x.ItemId == currentItemId).ToList();

        int visualRow = gridFixed.CurrentCell?.RowIndex ?? -1;

        int idx = ToAbsoluteCubicacionRowIndex(visualRow);
        if (idx < 0 || idx >= rows.Count) return;

        if (MessageBox.Show($"¿Eliminar material?\n\n{rows[idx].Codigo} {rows[idx].Descripcion}", "Eliminar material", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        Cubicacion.Remove(rows[idx]);
        EnsureCubicacionPageIndexInRange(Math.Max(0, rows.Count - 1));
        LoadCubicacionGrids();
        RefreshCubicacionCompletionIndicators();
    }


    private void ApplySuggestedTemplate()
    {
        if (string.IsNullOrWhiteSpace(currentItemId)) return;
        var partida = Itemizado.FirstOrDefault(x => x.Id == currentItemId);
        if (partida == null) return;
        var suggested = SuggestTemplate(partida.Descripcion);
        var tpl = Plantillas.FirstOrDefault(p => p.Nombre == suggested) ?? Plantillas.FirstOrDefault();
        if (tpl == null) return;

        string tipoPlantilla = tpl.Items.Any(x => IsTemplateReference(x)) ? "plantilla compuesta" : "plantilla";
        if (MessageBox.Show($"Aplicar {tipoPlantilla}:\n\n{tpl.Nombre}\n\n¿Reemplazar materiales actuales?", "Aplicar plantilla", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        List<CubicacionRow> rows;
        List<string> warnings;
        try
        {
            rows = BuildCubicacionRowsFromTemplate(tpl, partida, out warnings);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Aplicar plantilla jerárquica", showUser: true);
            return;
        }

        Cubicacion.RemoveAll(x => x.ItemId == currentItemId);
        Cubicacion.AddRange(rows);
        ResetCubicacionPaging();
        LoadCubicacionGrids();
        RefreshCubicacionCompletionIndicators();

        if (warnings.Count > 0)
        {
            status.Text = $"Plantilla aplicada con {warnings.Count:N0} advertencia(s): {tpl.Nombre}";
            MessageBox.Show(
                "La plantilla se aplicó, pero hay advertencias:\n\n" + string.Join("\n", warnings.Take(12)),
                "Plantillas jerárquicas",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        else
        {
            status.Text = $"Plantilla aplicada: {tpl.Nombre} · {rows.Count:N0} material(es) generado(s)";
        }
    }


    // Hist.: diálogo para ELEGIR qué plantilla aplicar (cuando hay varias cargadas) y decidir
    // entre reemplazar los materiales o agregar la plantilla DEBAJO de los actuales.
    private void ShowApplyTemplateDialog()
    {
        if (string.IsNullOrWhiteSpace(currentItemId))
        {
            status.Text = "Selecciona una partida antes de aplicar una plantilla.";
            return;
        }

        var partida = Itemizado.FirstOrDefault(x => x.Id == currentItemId);
        if (partida == null) return;

        if (Plantillas.Count == 0)
        {
            MessageBox.Show("No hay plantillas cargadas. Crea o importa plantillas en la pestaña Plantillas.",
                "Aplicar plantilla", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new Form
        {
            Text = "Aplicar plantilla",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(460, 430),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = AppTheme.Panel
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        dlg.Controls.Add(root);

        root.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = $"Elige la plantilla para «{partida.Item} {partida.Descripcion}»:",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);

        var list = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Body(),
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            BorderStyle = BorderStyle.FixedSingle
        };
        foreach (var p in Plantillas)
            list.Items.Add(string.IsNullOrWhiteSpace(p.Nombre) ? "(sin nombre)" : p.Nombre);
        int suggestedIndex = Plantillas.FindIndex(p => string.Equals(p.Nombre, SuggestTemplate(partida.Descripcion), StringComparison.OrdinalIgnoreCase));
        list.SelectedIndex = suggestedIndex >= 0 ? suggestedIndex : 0;
        root.Controls.Add(list, 0, 1);

        root.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "«Reemplazar» borra los materiales actuales de la partida.\n«Agregar abajo» los conserva y añade la plantilla debajo.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel,
            WrapContents = false
        };
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 92);
        var append = ActionButton("Agregar abajo", AppTheme.Blue, AppTheme.OnPrimary, 132);
        var replace = ActionButton("Reemplazar", AppTheme.Navy, AppTheme.OnPrimary, 122);

        TemplateRow? Selected() =>
            list.SelectedIndex >= 0 && list.SelectedIndex < Plantillas.Count ? Plantillas[list.SelectedIndex] : null;

        cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        replace.Click += (_, _) =>
        {
            var tpl = Selected();
            if (tpl == null) return;
            dlg.DialogResult = DialogResult.OK;
            ApplyTemplateRows(tpl, partida, replace: true);
        };
        append.Click += (_, _) =>
        {
            var tpl = Selected();
            if (tpl == null) return;
            dlg.DialogResult = DialogResult.OK;
            ApplyTemplateRows(tpl, partida, replace: false);
        };

        buttons.Controls.Add(cancel);
        buttons.Controls.Add(append);
        buttons.Controls.Add(replace);
        root.Controls.Add(buttons, 0, 3);

        dlg.CancelButton = cancel;
        dlg.ShowDialog(this);
    }

    // Aplica la plantilla elegida: replace=true reemplaza los materiales de la partida;
    // replace=false los conserva y agrega los de la plantilla debajo.
    private void ApplyTemplateRows(TemplateRow tpl, ItemizadoRow partida, bool replace)
    {
        PushUndoPoint(replace ? "Reemplazar con plantilla" : "Agregar plantilla");

        List<CubicacionRow> rows;
        List<string> warnings;
        try
        {
            rows = BuildCubicacionRowsFromTemplate(tpl, partida, out warnings);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Aplicar plantilla jerárquica", showUser: true);
            return;
        }

        if (replace)
            Cubicacion.RemoveAll(x => x.ItemId == currentItemId);
        Cubicacion.AddRange(rows);

        ResetCubicacionPaging();
        LoadCubicacionGrids();
        RefreshCubicacionCompletionIndicators();
        MarkProjectDirty("cubicacion");

        string verb = replace ? "aplicada (reemplazo)" : "agregada debajo";
        if (warnings.Count > 0)
        {
            status.Text = $"Plantilla {verb} con {warnings.Count:N0} advertencia(s): {tpl.Nombre}";
            MessageBox.Show(
                "La plantilla se aplicó, pero hay advertencias:\n\n" + string.Join("\n", warnings.Take(12)),
                "Plantillas jerárquicas",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        else
        {
            status.Text = $"Plantilla {verb}: {tpl.Nombre} · {rows.Count:N0} material(es)";
        }
    }

    private void ShowConjuntoBulkApplyDialog()
    {
        if (ConjuntosElectricos.Count == 0)
        {
            if (MessageBox.Show(
                    "No hay conjuntos eléctricos en este proyecto.\n¿Ir a la biblioteca de conjuntos?",
                    "Aplicar conjunto",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                _deps.Host.Navigate(NavigationPage.ConjuntosElectricos);
            return;
        }

        using var dialog = new ConjuntoBulkApplyForm(ConjuntosElectricos, Itemizado);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedConjunto == null) return;

        PushUndoPoint("Aplicar conjunto eléctrico masivo");
        var service = new ConjuntoElectricoService();
        var result = service.ApplyBulk(
            dialog.SelectedConjunto,
            dialog.SelectedPartidas,
            Cubicacion,
            Apus,
            Materiales,
            dialog.ApplyMode,
            dialog.ReplaceCubicacion);

        ResetCubicacionPaging();
        LoadCubicacionGrids();
        RefreshCubicacionCompletionIndicators();
        MarkProjectDirty("cubicacion", "apu", "conjuntos_electricos");

        status.Text = $"Conjunto aplicado a {result.PartidasProcesadas:N0} partida(s) · {result.FilasCubicacion:N0} filas";
        if (result.Warnings.Count > 0)
        {
            MessageBox.Show(
                string.Join(Environment.NewLine, result.Warnings.Take(12)),
                "Advertencias al aplicar conjunto",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }


}

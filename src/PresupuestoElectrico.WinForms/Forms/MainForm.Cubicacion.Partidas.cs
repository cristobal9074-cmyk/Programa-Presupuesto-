using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void LoadPartidasCubicacionGrid(string filter = "")
    {
        if (gridPartidas == null || gridPartidas.IsDisposed) return;

        BeginSmoothUpdate(gridPartidas);
        try
        {
            // PERF Hist.: el buscador de partidas puede llamar esta carga por tecla.
            // Se suspende layout/redibujado para que Rows.Add() no repinte fila por fila.
            gridPartidas.Columns.Clear();
            gridPartidas.Rows.Clear();

            gridPartidas.Columns.Add("Id", "ID");
        gridPartidas.Columns.Add("Estado", "");
        gridPartidas.Columns.Add("Item", "ITEM");
        gridPartidas.Columns.Add("Descripcion", "DESCRIPCIÓN");
        gridPartidas.Columns.Add("Unidad", "UD");
        gridPartidas.Columns.Add("Cantidad", "CANT");
        gridPartidas.Columns.Add("MontoUf", "UF");

        gridPartidas.Columns["Id"].Visible = false;
        gridPartidas.Columns["Estado"].ToolTipText = "Estado de cubicación: OK cubicado / ! incompleto / - vacío";

        // V2.8.6:
        // Quitar filtros/flechitas del encabezado.
        foreach (DataGridViewColumn col in gridPartidas.Columns)
        {
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            col.HeaderCell.SortGlyphDirection = SortOrder.None;
        }

        gridPartidas.EnableHeadersVisualStyles = false;
        gridPartidas.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        gridPartidas.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        gridPartidas.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        gridPartidas.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        gridPartidas.Font = AppTheme.Fonts.Table(FontStyle.Regular);
        gridPartidas.DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Regular);
        gridPartidas.AlternatingRowsDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Regular);
        gridPartidas.RowTemplate.Height = AppTheme.Metrics.GridRowHeight;
        gridPartidas.ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight;

        AdjustPartidasColumnWidths();

        gridPartidas.Columns["Estado"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        gridPartidas.Columns["Estado"].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        gridPartidas.Columns["Item"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        gridPartidas.Columns["Unidad"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        gridPartidas.Columns["Cantidad"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        gridPartidas.Columns["MontoUf"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        gridPartidas.Columns["MontoUf"].DefaultCellStyle.Font = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Regular);
        gridPartidas.Columns["MontoUf"].ToolTipText = "Costo directo cubicado de la partida (UF)";
        AppTheme.ApplyGridHeaderTypography(gridPartidas);

        var data = services.Itemizado.FilterForCubicacion(Itemizado, filter, partidasItemFilter).ToList();
        var completion = cubicacionPresenter.GetCompletion(Itemizado, Cubicacion);

        // Hist.: total UF cubicado por partida visible directamente en la lista.
        var ufByItemId = Cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);

        var visibleData = data
            .Where(vm =>
            {
                var source = vm.Source;
                var state = completion.GetState(source.Id);
                var detail = completion.GetDetail(source.Id);
                return PassesCubicacionQuickFilter(source, state, detail);
            })
            .ToList();

        bool sectionCollapsed = false;
        foreach (var vm in visibleData)
        {
            var x = vm.Source;
            bool esTitulo = x.EsTitulo;

            if (esTitulo)
                sectionCollapsed = collapsedTitleIds.Contains(x.Id);
            else if (sectionCollapsed)
                continue;

            var state = completion.GetState(x.Id);
            var detail = completion.GetDetail(x.Id);
            string ufText = !esTitulo && ufByItemId.TryGetValue(x.Id, out decimal uf) && uf != 0m
                ? uf.ToString("N1", CultureInfo.CurrentCulture)
                : "";

            string displayDesc = esTitulo
                ? $"{(sectionCollapsed ? "▶" : "▼")}  {vm.DisplayDescription}"
                : $"    {vm.DisplayDescription}";
            string displayItem = esTitulo ? x.Item : $"  {x.Item}";

            int r = gridPartidas.Rows.Add(x.Id, FormatCompletionBadge(state, detail, esTitulo), displayItem, displayDesc, x.Unidad, FormatQty(x.Cantidad), ufText);
            gridPartidas.Rows[r].Cells["Estado"].ToolTipText = FormatCompletionTooltip(state, detail, esTitulo);
            ApplyPartidaStatusCellStyle(gridPartidas.Rows[r].Cells["Estado"], state);

            if (esTitulo)
            {
                gridPartidas.Rows[r].DefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
                gridPartidas.Rows[r].DefaultCellStyle.ForeColor = AppTheme.Navy;
                gridPartidas.Rows[r].DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
                gridPartidas.Rows[r].DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
                gridPartidas.Rows[r].DefaultCellStyle.SelectionForeColor = AppTheme.Navy;
            }
            else
            {
                gridPartidas.Rows[r].DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Regular);
                gridPartidas.Rows[r].DefaultCellStyle.ForeColor = AppTheme.TextDark;
            }
        }

            gridPartidas.ClearSelection();
            UpdateCubicacionCompletionProgress(completion);
            UpdateGridEmptyState(
                gridPartidas,
                "CubicacionPartidas",
                Itemizado.Count == 0 ? "No hay itemizado cargado" : "No hay partidas con ese filtro",
                Itemizado.Count == 0
                    ? "Importa el itemizado de la constructora para comenzar a cubicar partida por partida."
                    : "Ajusta el buscador o cambia el filtro de ítem para volver a ver partidas.",
                Itemizado.Count == 0 ? "Importar itemizado" : "Ver todas",
                Itemizado.Count == 0 ? (Action)ImportItemizadoFromExcel : (Action)(() => { partidasItemFilter = ""; LoadPartidasCubicacionGrid(""); }));
        }
        finally
        {
            EndSmoothUpdate(gridPartidas);
        }
    }


    private void AdjustPartidasColumnWidths()
    {
        if (gridPartidas == null || gridPartidas.Columns.Count == 0) return;
        if (!gridPartidas.Columns.Contains("Descripcion")) return;

        // V2.8.7: Partidas del Itemizado fijo en 485 px.
        // Hist.: se agrega columna UF; se compactan ITEM/UD/CANT para que DESCRIPCIÓN respire.
        int available = Math.Max(340, gridPartidas.ClientSize.Width - 6);
        int statusW = 78;
        int itemW = 42;
        int udW = 36;
        int cantW = 44;
        int ufW = 56;
        int descW = Math.Max(120, available - statusW - itemW - udW - cantW - ufW - 8);

        if (gridPartidas.Columns.Contains("Estado")) gridPartidas.Columns["Estado"].Width = statusW;
        gridPartidas.Columns["Item"].Width = itemW;
        gridPartidas.Columns["Descripcion"].Width = descW;
        gridPartidas.Columns["Unidad"].Width = udW;
        gridPartidas.Columns["Cantidad"].Width = cantW;
        if (gridPartidas.Columns.Contains("MontoUf")) gridPartidas.Columns["MontoUf"].Width = ufW;
    }


    // Hist.: refresco de indicadores de completitud con coalescing.
    // RefreshCubicacionCompletionIndicators reconstruye la completitud de TODAS las
    // partidas del proyecto y repinta el panel izquierdo. Hacerlo en cada confirmación
    // de celda (Tab/Enter al teclear cantidades) congelaba la edición. Ahora la edición
    // pide un refresco "diferido" que se coalesce: si el usuario sigue tecleando, se
    // reprograma y solo corre ~220 ms después de la última edición. El cálculo es el
    // mismo; solo deja de bloquear cada pulsación.
    private System.Windows.Forms.Timer? cubicacionCompletionRefreshTimer;

    private void RequestCubicacionCompletionRefresh()
    {
        if (cubicacionCompletionRefreshTimer == null)
        {
            cubicacionCompletionRefreshTimer = new System.Windows.Forms.Timer { Interval = 220 };
            cubicacionCompletionRefreshTimer.Tick += (_, _) =>
            {
                cubicacionCompletionRefreshTimer?.Stop();
                RefreshCubicacionCompletionIndicators();
            };
        }

        cubicacionCompletionRefreshTimer.Stop();
        cubicacionCompletionRefreshTimer.Start();
    }


    private void RefreshCubicacionCompletionIndicators()
    {
        try
        {
            var completion = cubicacionPresenter.GetCompletion(Itemizado, Cubicacion);
            UpdateCubicacionCompletionProgress(completion);

            if (gridPartidas == null || gridPartidas.IsDisposed || !gridPartidas.Columns.Contains("Estado"))
                return;

            foreach (DataGridViewRow row in gridPartidas.Rows)
            {
                if (row.IsNewRow) continue;
                string id = Convert.ToString(row.Cells["Id"].Value) ?? "";
                var state = completion.GetState(id);
                var detail = completion.GetDetail(id);
                bool esTitulo = Itemizado.Any(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase) && x.EsTitulo);
                row.Cells["Estado"].Value = FormatCompletionBadge(state, detail, esTitulo);
                row.Cells["Estado"].ToolTipText = FormatCompletionTooltip(state, detail, esTitulo);
                ApplyPartidaStatusCellStyle(row.Cells["Estado"], state);
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Actualizar indicador de completitud", showUser: false);
        }
    }


    private void UpdateCubicacionCompletionProgress(PartidaCompletionSummary completion)
    {
        try
        {
            string text = $"{completion.CompletedPartidas:N0} / {completion.TotalPartidas:N0} partidas cubicadas";
            string compactText = $"{completion.CompletedPartidas:N0}/{completion.TotalPartidas:N0} partidas";

            if (lblCubicacionProgress != null && !lblCubicacionProgress.IsDisposed)
                lblCubicacionProgress.Text = compactText;

            if (lblCubicacionLeftProgress != null && !lblCubicacionLeftProgress.IsDisposed)
                lblCubicacionLeftProgress.Text = compactText;

            if (string.Equals(currentPage, "Cubicacion", StringComparison.OrdinalIgnoreCase) && status != null && !status.IsDisposed)
                status.Text = $"Cubicación · {compactText}";

            if (progressCubicacion != null && !progressCubicacion.IsDisposed)
            {
                int pct = completion.TotalPartidas <= 0
                    ? 0
                    : (int)Math.Round((double)completion.CompletedPartidas * 100d / completion.TotalPartidas);
                progressCubicacion.Value = Math.Max(progressCubicacion.Minimum, Math.Min(progressCubicacion.Maximum, pct));
                progressCubicacion.AccessibleDescription = $"{text}. Incompletas: {completion.IncompletePartidas:N0}. Vacías: {completion.EmptyPartidas:N0}.";
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Actualizar barra de completitud", showUser: false);
        }
    }


    private string FormatCompletionBadge(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup)
    {
        // Hist.: badges legibles y sin símbolos raros.
        if (isGroup && detail.TotalPartidas > 0 && detail.PendingPartidas > 0)
            return detail.PendingPartidas > 99 ? "Pend. 99+" : $"Pend. {detail.PendingPartidas:N0}";

        return state switch
        {
            PartidaCompletionState.Completed => "Cubicada",
            PartidaCompletionState.Incomplete => "Revisar",
            _ => "Vacia"
        };
    }


    private string FormatCompletionTooltip(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup)
    {
        if (!isGroup)
            return cubicacionPresenter.GetCompletionTooltip(state);

        if (detail.TotalPartidas <= 0)
            return "Sección sin partidas hijas.";

        if (detail.PendingPartidas <= 0)
            return $"Sección completa: {detail.CompletedPartidas:N0} / {detail.TotalPartidas:N0} partidas cubicadas.";

        return $"Sección incompleta: {detail.PendingPartidas:N0} partidas pendientes de {detail.TotalPartidas:N0}. " +
               $"Incompletas: {detail.IncompletePartidas:N0}. Vacías: {detail.EmptyPartidas:N0}.";
    }


    private void ApplyPartidaStatusCellStyle(DataGridViewCell cell, PartidaCompletionState state)
    {
        cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        cell.Style.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        cell.Style.BackColor = state switch
        {
            PartidaCompletionState.Completed => AppTheme.SuccessSoft,
            PartidaCompletionState.Incomplete => AppTheme.WarningSoft,
            _ => AppTheme.ErrorSoft
        };
        cell.Style.ForeColor = state switch
        {
            PartidaCompletionState.Completed => AppTheme.Green,
            PartidaCompletionState.Incomplete => AppTheme.Amber,
            _ => AppTheme.Red
        };
    }


    private void SelectPartida()
    {
        if (internalNavigation) return;

        if (gridPartidas.CurrentRow == null) return;
        if (gridFixed == null || gridFixed.IsDisposed) return;

        currentItemId = Convert.ToString(gridPartidas.CurrentRow.Cells["Id"].Value) ?? "";
        UpdateHeaderBreadcrumbText();

        var item = Itemizado.FirstOrDefault(x => x.Id == currentItemId);

        string itemNumber = item?.Item ?? Convert.ToString(gridPartidas.CurrentRow.Cells["Item"].Value) ?? "";
        string fullDesc = item?.Descripcion ?? Convert.ToString(gridPartidas.CurrentRow.Cells["Descripcion"].Value) ?? "";

        fullDesc = CleanTreeText(fullDesc);

        string selectedText = string.IsNullOrWhiteSpace(itemNumber)
            ? fullDesc
            : $"{fullDesc} - ítem {itemNumber}";

        lblSelectedPartida.Text = selectedText;
        lblSelectedPartida.AccessibleDescription = selectedText;

        string suggestionBase = item?.Descripcion ?? fullDesc;
        string unit = string.IsNullOrWhiteSpace(item?.Unidad) ? "UD" : item!.Unidad.Trim();
        string designerQty = item == null ? "-" : FormatQty(item.Cantidad);
        decimal partUf = Cubicacion
            .Where(x => string.Equals(x.ItemId, currentItemId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(x.Codigo))
            .Sum(x => x.UfTotal);
        string ufSuffix = partUf > 0 ? $" · {partUf:N2} UF" : "";
        lblSuggestion.Text = $"{unit} · Cant. diseñador: {designerQty} · Plantilla: {SuggestTemplate(suggestionBase)}{ufSuffix}";

        LoadCurrentPartidaObservacion();
        UpdatePartidaNavButtons();

        ResetCubicacionPaging();
        LoadCubicacionGrids();
        RefreshCubicacionCompletionIndicators();
        UpdateCubicacionFormulaBar();
    }

    private void ToggleTitleCollapse(int rowIndex)
    {
        if (rowIndex < 0 || gridPartidas == null || gridPartidas.IsDisposed) return;
        if (rowIndex >= gridPartidas.Rows.Count) return;

        string id = Convert.ToString(gridPartidas.Rows[rowIndex].Cells["Id"].Value) ?? "";
        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        if (item == null || !item.EsTitulo) return;

        if (collapsedTitleIds.Contains(id))
            collapsedTitleIds.Remove(id);
        else
            collapsedTitleIds.Add(id);

        string filter = txtCubicacionSearch?.Text ?? "";
        LoadPartidasCubicacionGrid(filter);
    }

    private void UpdatePartidaNavButtons()
    {
        if (btnPrevPartida == null || btnPrevPartida.IsDisposed) return;
        if (btnNextPartida == null || btnNextPartida.IsDisposed) return;
        if (gridPartidas == null || gridPartidas.IsDisposed) return;

        int current = gridPartidas.CurrentRow?.Index ?? FindVisiblePartidaRowIndex(currentItemId);
        btnPrevPartida.Enabled = current > 0 && FindNextNavigablePartidaIndex(current, -1) >= 0;
        btnNextPartida.Enabled = FindNextNavigablePartidaIndex(current, 1) >= 0;
    }


    // Hist.: campo editable de observación de la partida (reemplaza al botón "Buscar").
    private TextBox? txtCubicacionObservacion;

    private void LoadCurrentPartidaObservacion()
    {
        if (txtCubicacionObservacion == null || txtCubicacionObservacion.IsDisposed) return;
        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase));
        string text = item?.Observaciones ?? "";
        if (!string.Equals(txtCubicacionObservacion.Text, text, StringComparison.Ordinal))
            txtCubicacionObservacion.Text = text;
    }

    private void SaveCurrentPartidaObservacion()
    {
        if (txtCubicacionObservacion == null || txtCubicacionObservacion.IsDisposed) return;
        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase));
        if (item == null) return;

        string value = (txtCubicacionObservacion.Text ?? "").Trim();
        if (string.Equals(item.Observaciones ?? "", value, StringComparison.Ordinal)) return;

        item.Observaciones = value;
        MarkProjectDirty("itemizado");
    }


    private bool HandleCubicacionItemNavigationShortcut(KeyEventArgs e)
    {
        // Hist.: navegación rápida tipo estimador experto.
        // Mantiene el foco dentro del grid de cantidades para trabajar sin mouse.
        if (!IsCubicacionNavigationContext())
            return false;

        var action = CubicacionKeyboardShortcutPolicy.Resolve(e.Alt, e.Control, e.Shift, e.KeyCode.ToString());

        switch (action)
        {
            case CubicacionKeyboardAction.NextPartida:
                NavigateCubicacionItem(1);
                MarkCubicacionShortcutHandled(e);
                return true;

            case CubicacionKeyboardAction.PreviousPartida:
                NavigateCubicacionItem(-1);
                MarkCubicacionShortcutHandled(e);
                return true;

            case CubicacionKeyboardAction.DuplicateRow:
                DuplicateCurrentCubicacionRowFromKeyboard();
                MarkCubicacionShortcutHandled(e);
                return true;

            case CubicacionKeyboardAction.ClonePartida:
                ShowCloneCubicacionDialog();
                MarkCubicacionShortcutHandled(e);
                return true;

            case CubicacionKeyboardAction.RepeatLastMaterial:
                RepeatLastMaterial();
                MarkCubicacionShortcutHandled(e);
                return true;

            case CubicacionKeyboardAction.EditCode:
                FocusCodigoCellForCurrentCubicacionRow(beginEdit: true);
                MarkCubicacionShortcutHandled(e);
                return true;

            default:
                return false;
        }
    }


    private static void MarkCubicacionShortcutHandled(KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;
    }


    private bool IsCubicacionNavigationContext()
    {
        if (!string.Equals(currentPage, "Cubicacion", StringComparison.OrdinalIgnoreCase))
            return false;

        return ContainsFocusSafe(gridFixed) ||
               ContainsFocusSafe(gridPartidas) ||
               (gridFixed != null && gridFixed.IsCurrentCellInEditMode);
    }


    private static bool ContainsFocusSafe(Control? control)
    {
        return control != null && !control.IsDisposed && control.ContainsFocus;
    }


    private void NavigateCubicacionItem(int direction)
    {
        if (direction == 0) return;
        if (gridPartidas == null || gridPartidas.IsDisposed || gridPartidas.Rows.Count == 0) return;

        int restoreRow = GetCurrentCubicacionRowIndex();
        int restoreColumn = gridFixed?.CurrentCell?.ColumnIndex ?? -1;
        int restoreQtyCol = QtyOffsetOrZero(restoreColumn);
        bool preferFixedGrid = !IsQtyGridColumn(restoreColumn) &&
            (ContainsFocusSafe(gridFixed) || (gridFixed != null && gridFixed.IsCurrentCellInEditMode));

        try
        {
            HideInlineMaterialSuggest();
            EndCubicacionGridEdits();
            SaveCubicacionFromGrids();

            int currentIndex = gridPartidas.CurrentRow?.Index ?? FindVisiblePartidaRowIndex(currentItemId);
            if (currentIndex < 0)
                currentIndex = direction > 0 ? -1 : gridPartidas.Rows.Count;

            int nextIndex = FindNextNavigablePartidaIndex(currentIndex, direction);
            if (nextIndex < 0)
            {
                status.Text = direction > 0
                    ? "Ya estás en la última partida visible."
                    : "Ya estás en la primera partida visible.";
                RestoreCubicacionFocus(preferFixedGrid, restoreRow, restoreQtyCol);
                return;
            }

            internalNavigation = true;
            gridPartidas.ClearSelection();
            gridPartidas.CurrentCell = gridPartidas.Rows[nextIndex].Cells["Descripcion"];
            gridPartidas.Rows[nextIndex].Selected = true;
            internalNavigation = false;

            SelectPartida();
            RestoreCubicacionFocus(preferFixedGrid, restoreRow, restoreQtyCol);
            UpdateCubicacionFormulaBar();

            string item = Convert.ToString(gridPartidas.Rows[nextIndex].Cells["Item"].Value) ?? "";
            string desc = CleanTreeText(Convert.ToString(gridPartidas.Rows[nextIndex].Cells["Descripcion"].Value) ?? "");
            status.Text = $"Partida {(direction > 0 ? "siguiente" : "anterior")}: {item} {desc}".Trim();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Navegación entre partidas de cubicación", showUser: false);
        }
        finally
        {
            internalNavigation = false;
        }
    }


    private int GetCurrentCubicacionRowIndex()
    {
        if (gridFixed != null && !gridFixed.IsDisposed && gridFixed.CurrentCell != null)
            return gridFixed.CurrentCell.RowIndex;

        return 0;
    }


    private void EndCubicacionGridEdits()
    {
        try
        {
            if (gridFixed != null && !gridFixed.IsDisposed && gridFixed.IsCurrentCellInEditMode)
                gridFixed.EndEdit();
        }
        catch
        {
            // Si WinForms rechaza EndEdit por una edición inválida, SaveCubicacionFromGrids()
            // conserva el último estado estable y evitamos perder la navegación rápida.
        }
    }


    private int FindVisiblePartidaRowIndex(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId) || gridPartidas == null) return -1;

        for (int i = 0; i < gridPartidas.Rows.Count; i++)
        {
            if (gridPartidas.Rows[i].IsNewRow) continue;
            string rowId = Convert.ToString(gridPartidas.Rows[i].Cells["Id"].Value) ?? "";
            if (string.Equals(rowId, itemId, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }


    private int FindNextNavigablePartidaIndex(int currentIndex, int direction)
    {
        if (gridPartidas == null || direction == 0) return -1;

        for (int i = currentIndex + direction; i >= 0 && i < gridPartidas.Rows.Count; i += direction)
        {
            if (IsNavigablePartidaRow(i))
                return i;
        }

        return -1;
    }


    private bool IsNavigablePartidaRow(int rowIndex)
    {
        if (gridPartidas == null || rowIndex < 0 || rowIndex >= gridPartidas.Rows.Count) return false;
        if (gridPartidas.Rows[rowIndex].IsNewRow) return false;

        string id = Convert.ToString(gridPartidas.Rows[rowIndex].Cells["Id"].Value) ?? "";
        if (string.IsNullOrWhiteSpace(id)) return false;

        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        return item == null || !item.EsTitulo;
    }


    private void RestoreCubicacionFocus(bool preferFixedGrid, int rowIndex, int qtyColumnIndex)
    {
        try
        {
            if (gridFixed == null || gridFixed.IsDisposed || gridFixed.Rows.Count == 0) return;

            int row = Math.Max(0, Math.Min(rowIndex, gridFixed.Rows.Count - 1));

            if (preferFixedGrid)
            {
                gridFixed.Focus();
                gridFixed.CurrentCell = gridFixed.Rows[row].Cells["Codigo"];
                return;
            }

            int col = Math.Max(0, Math.Min(qtyColumnIndex, QtyColumnCount - 1));
            EnsureQtyColumnVisible(col);
            gridFixed.Focus();
            gridFixed.CurrentCell = gridFixed.Rows[row].Cells[QtyGlobalFromOffset(col)];
            gridFixed.BeginEdit(true);
        }
        catch
        {
            // La navegación ya cambió de partida; si no se puede restaurar el foco exacto,
            // dejamos la pantalla estable sin interrumpir al usuario.
        }
    }


    private string CleanTreeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        string clean = text
            .Replace("▾", "")
            .Replace("▸", "")
            .Replace("▭", "")
            .Replace("ðŸ“", "")
            .Replace("◦", "")
            .Trim();

        while (clean.Contains("  "))
            clean = clean.Replace("  ", " ");

        return clean;
    }


    private string SuggestTemplate(string desc)
    {
        var upper = desc.ToUpperInvariant();
        foreach (var p in Plantillas)
        {
            foreach (var k in p.Keywords.Split(';'))
            {
                if (!string.IsNullOrWhiteSpace(k) && upper.Contains(k.Trim().ToUpperInvariant()))
                    return p.Nombre;
            }
        }
        return "Sin sugerencia";
    }


}

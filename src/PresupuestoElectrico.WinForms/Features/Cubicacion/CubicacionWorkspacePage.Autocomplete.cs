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
    private sealed class MaterialSuggestListItem
    {
        public MaterialRow Material { get; }
        public string Hierarchy { get; }
        public string TipoInstalacion { get; }

        public MaterialSuggestListItem(MaterialRow material, string hierarchy)
        {
            Material = material;
            Hierarchy = hierarchy ?? "";
            TipoInstalacion = material?.TipoInstalacion ?? "";
        }

        public override string ToString() => Material?.Codigo ?? "";
    }

    internal void CubicacionGrid_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
    {
        if (e.Control is TextBox tb)
        {
            // IMPORTANTE:
            // DataGridView reutiliza el mismo TextBox interno para todas las celdas.
            // Por eso siempre limpiamos los eventos antes de decidir si corresponde activar el buscador.
            tb.KeyDown -= CubicacionEditingTextBox_KeyDown;
            tb.TextChanged -= CubicacionCodeTextBox_TextChanged;
            tb.TextChanged -= CubicacionActiveEditingTextChanged;
            tb.LostFocus -= CubicacionCodeTextBox_LostFocus;
            tb.PreviewKeyDown -= CubicacionCodeTextBox_PreviewKeyDown;

            tb.AutoCompleteMode = AutoCompleteMode.None;
            tb.AutoCompleteSource = AutoCompleteSource.None;
            tb.AutoCompleteCustomSource = null;

            var fixedGrid = gridFixed;
            var currentCell = fixedGrid?.CurrentCell;
            bool isCodigoCell =
                ReferenceEquals(sender, fixedGrid) &&
                fixedGrid != null &&
                currentCell != null &&
                currentCell.ColumnIndex >= 0 &&
                currentCell.ColumnIndex < fixedGrid.Columns.Count &&
                fixedGrid.Columns[currentCell.ColumnIndex].Name == "Codigo";

            if (isCodigoCell && fixedGrid != null && currentCell != null)
            {
                // Hist.: autocompletado NATIVO de Windows en la celda Código.
                // Escribir "PVC" lista PVC20, PVC25, PVC32… con ↑/↓ y Enter/Tab del propio SO.
                // SuggestAppend deja el código completo en la celda, así que al confirmar se
                // resuelve y autocompleta descripción, unidad, precio y estado. Reemplaza al
                // panel flotante, que no llegaba a mostrarse dentro del DataGridView virtual.
                currentCodigoEditor = tb;
                inlineMaterialRowIndex = currentCell.RowIndex;
                tb.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
                tb.AutoCompleteSource = AutoCompleteSource.CustomSource;
                tb.AutoCompleteCustomSource = GetCubicacionCodeAutoCompleteSource();
                tb.TextChanged += CubicacionCodeTextBox_TextChanged;
            }
            else
            {
                currentCodigoEditor = null;
                inlineMaterialRowIndex = -1;
                HideInlineMaterialSuggest();
            }

            tb.TextChanged += CubicacionActiveEditingTextChanged;
            tb.KeyDown += CubicacionEditingTextBox_KeyDown;
        }
    }


    // Hist.: cuando el popup de sugerencias está visible, ↑/↓ deben navegar la lista
    // de materiales en vez de que el DataGridView cambie de fila. Marcar IsInputKey hace
    // que esas flechas lleguen al KeyDown del editor (CubicacionEditingTextBox_KeyDown).
    private void CubicacionCodeTextBox_PreviewKeyDown(object? sender, PreviewKeyDownEventArgs e)
    {
        if ((e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            && inlineMaterialPanel != null && inlineMaterialPanel.Visible
            && inlineMaterialList != null && inlineMaterialList.Items.Count > 0)
        {
            e.IsInputKey = true;
        }
    }


    // Hist.: fuente del autocompletado nativo de la celda Código (códigos de la lista de
    // precios). Se reconstruye cuando cambia la cantidad de materiales (importar/agregar);
    // los códigos no cambian sin que cambie el conteo en el flujo normal.
    private AutoCompleteStringCollection? cubicacionCodeAutoCompleteSource;
    private int cubicacionCodeAutoCompleteCount = -1;

    private AutoCompleteStringCollection GetCubicacionCodeAutoCompleteSource()
    {
        if (cubicacionCodeAutoCompleteSource == null || cubicacionCodeAutoCompleteCount != Materiales.Count)
        {
            var col = new AutoCompleteStringCollection();
            col.AddRange(Materiales
                .Where(m => !string.IsNullOrWhiteSpace(m.Codigo))
                .Select(m => m.Codigo.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray());
            cubicacionCodeAutoCompleteSource = col;
            cubicacionCodeAutoCompleteCount = Materiales.Count;
        }

        return cubicacionCodeAutoCompleteSource;
    }


    private void CubicacionCodeTextBox_TextChanged(object? sender, EventArgs e)
    {
        if (sender is not TextBox tb) return;
        if (!ReferenceEquals(sender, currentCodigoEditor)) return;
        if (gridFixed == null || gridFixed.CurrentCell == null) return;
        if (!gridFixed.IsCurrentCellInEditMode) return;
        if (gridFixed.Columns[gridFixed.CurrentCell.ColumnIndex].Name != "Codigo") return;

        inlineMaterialRawQuery = tb.Text ?? "";
        inlineMaterialActiveFilter = new MaterialCatalogFilter();
        string query = NormalizeMaterialSearch(inlineMaterialRawQuery);

        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            HideInlineMaterialSuggest();
            return;
        }

        // Código exacto: pre-rellenar descripción en tiempo real sin esperar a Enter.
        EnsureMaterialSearchIndex();
        var exact = materialSearchIndex.FirstOrDefault(m =>
            m.CodigoKey.Equals(query, StringComparison.OrdinalIgnoreCase)).Material;

        if (exact != null)
        {
            HideInlineMaterialSuggest();
            int rowIdx = inlineMaterialRowIndex;
            if (rowIdx >= 0 && !string.IsNullOrWhiteSpace(currentItemId))
            {
                int absRow = ToAbsoluteCubicacionRowIndex(rowIdx);
                var rowData = services.Cubicacion.GetOrCreateVisualRow(Cubicacion, currentItemId, absRow);
                if (string.IsNullOrWhiteSpace(rowData.Descripcion) || !string.Equals(rowData.Codigo, exact.Codigo, StringComparison.OrdinalIgnoreCase))
                {
                    services.Cubicacion.ApplyMaterial(rowData, exact);
                    InvalidateCubicacionVirtualRows(rowIdx);
                }
            }
            return;
        }

        inlineMaterialMatches = FindMaterialMatches(inlineMaterialRawQuery, inlineMaterialActiveFilter, 40);

        if (inlineMaterialMatches.Count == 0)
        {
            HideInlineMaterialSuggest();
            return;
        }

        ShowInlineMaterialSuggest(tb);
    }


    private void CubicacionCodeTextBox_LostFocus(object? sender, EventArgs e)
    {
        // Si el foco se fue al listado de sugerencias, no cerrar aún.
        SafeBeginInvoke(() =>
        {
            if (inlineMaterialPanel != null && inlineMaterialPanel.ContainsFocus) return;
            HideInlineMaterialSuggest();
        });
    }


    private string NormalizeMaterialSearch(string value) => services.MaterialSearch.Normalize(value);


    private string MaterialSuggestText(MaterialRow m)
    {
        string hierarchy = services.MaterialSearch.GetHierarchy(m);
        string tech = string.IsNullOrWhiteSpace(m.TipoInstalacion) ? "" : $" · {m.TipoInstalacion}";
        return string.IsNullOrWhiteSpace(hierarchy)
            ? $"{m.Codigo}  |  {m.Descripcion}  |  {m.Unidad}{tech}"
            : $"{m.Codigo}  |  {m.Descripcion}  |  {m.Unidad}  |  {hierarchy}{tech}";
    }


    private void ShowInlineMaterialSuggest(TextBox editor)
    {
        if (gridFixed == null || gridFixed.CurrentCell == null) return;

        if (inlineMaterialPanel == null || inlineMaterialPanel.IsDisposed)
        {
            inlineMaterialPanel = new Panel
            {
                Visible = false,
                BackColor = AppTheme.Panel,
                BorderStyle = BorderStyle.None,
                Height = 270,
                Width = 720,
                Padding = AppTheme.Pad(8)
            };

            inlineMaterialPanel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var bg = new SolidBrush(AppTheme.Panel);
                using var border = new Pen(AppTheme.WithAlpha(AppTheme.Blue, 70), 1f);
                using var path = AppTheme.RoundedRect(new Rectangle(0, 0, inlineMaterialPanel.Width - 1, inlineMaterialPanel.Height - 1), AppTheme.Radius.Md);
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(border, path);
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(6)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Materiales encontrados · usa chips para filtrar jerarquía",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Caption(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = AppTheme.Panel
            };

            inlineMaterialChipBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0, 2, 0, 4)
            };

            inlineMaterialList = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Font = AppTheme.Fonts.BodySmall(),
                BackColor = AppTheme.Panel,
                ForeColor = AppTheme.TextDark,
                IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 58
            };

            inlineMaterialList.DrawItem += InlineMaterialList_DrawItem;
            inlineMaterialList.DoubleClick += (_, _) => SelectInlineMaterial();
            inlineMaterialList.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    SelectInlineMaterial();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    HideInlineMaterialSuggest();
                    currentCodigoEditor?.Focus();
                }
                else if (e.KeyCode == Keys.Back)
                {
                    e.Handled = true;
                    inlineMaterialActiveFilter = new MaterialCatalogFilter();
                    RefreshInlineMaterialSuggestItems();
                }
            };

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(inlineMaterialChipBar, 0, 1);
            layout.Controls.Add(inlineMaterialList, 0, 2);
            inlineMaterialPanel.Controls.Add(layout);
            workspace.Controls.Add(inlineMaterialPanel);
            inlineMaterialPanel.BringToFront();
        }

        RefreshInlineMaterialSuggestItems();

        Rectangle cellRect = gridFixed.GetCellDisplayRectangle(gridFixed.CurrentCell.ColumnIndex, gridFixed.CurrentCell.RowIndex, true);
        Point screenPoint = gridFixed.PointToScreen(new Point(cellRect.Left, cellRect.Bottom));
        Point workspacePoint = workspace.PointToClient(screenPoint);

        int width = Math.Max(680, Math.Min(920, workspace.Width - workspacePoint.X - 20));
        int itemCount = inlineMaterialList?.Items.Count ?? 0;
        inlineMaterialPanel.Width = width;
        inlineMaterialPanel.Height = Math.Min(330, Math.Max(185, 78 + itemCount * 58));
        inlineMaterialPanel.Location = new Point(
            Math.Max(0, workspacePoint.X),
            Math.Min(workspace.Height - inlineMaterialPanel.Height - 10, Math.Max(0, workspacePoint.Y))
        );

        inlineMaterialPanel.Visible = true;
        inlineMaterialPanel.BringToFront();
    }


    private void RefreshInlineMaterialSuggestItems()
    {
        inlineMaterialMatches = FindMaterialMatches(inlineMaterialRawQuery, inlineMaterialActiveFilter, 40);

        if (inlineMaterialList == null) return;

        RebuildInlineMaterialChips();

        inlineMaterialList.BeginUpdate();
        inlineMaterialList.Items.Clear();

        foreach (var m in inlineMaterialMatches.Take(12))
            inlineMaterialList.Items.Add(new MaterialSuggestListItem(m, services.MaterialSearch.GetHierarchy(m)));

        inlineMaterialList.EndUpdate();

        if (inlineMaterialList.Items.Count > 0)
            inlineMaterialList.SelectedIndex = 0;
    }


    private void RebuildInlineMaterialChips()
    {
        if (inlineMaterialChipBar == null || inlineMaterialChipBar.IsDisposed) return;

        inlineMaterialChipBar.SuspendLayout();
        inlineMaterialChipBar.Controls.Clear();

        if (inlineMaterialActiveFilter is { IsEmpty: false })
        {
            var clear = BuildInlineMaterialChip("Todos", "Limpiar filtro", active: true);
            clear.Click += (_, _) =>
            {
                inlineMaterialActiveFilter = new MaterialCatalogFilter();
                RefreshInlineMaterialSuggestItems();
            };
            inlineMaterialChipBar.Controls.Add(clear);
        }

        var baseMatches = FindMaterialMatches(inlineMaterialRawQuery, new MaterialCatalogFilter(), 60);
        foreach (var chip in services.MaterialSearch.BuildQuickFilters(baseMatches, 9))
        {
            var activeFilter = inlineMaterialActiveFilter ?? new MaterialCatalogFilter();
            bool active = services.MaterialSearch.MatchesFilter(new MaterialRow
            {
                Categoria = chip.Filter.Categoria,
                Subcategoria = chip.Filter.Subcategoria,
                Subcategoria2 = chip.Filter.Subcategoria2,
                TipoInstalacion = chip.Filter.TipoInstalacion,
                EspecificacionTecnica = chip.Filter.EspecificacionTecnica
            }, activeFilter) && !activeFilter.IsEmpty;

            var button = BuildInlineMaterialChip(chip.Label, chip.Hint, active: active);
            button.Click += (_, _) =>
            {
                inlineMaterialActiveFilter = chip.Filter;
                RefreshInlineMaterialSuggestItems();
            };
            inlineMaterialChipBar.Controls.Add(button);
        }

        inlineMaterialChipBar.ResumeLayout();
    }


    private Button BuildInlineMaterialChip(string text, string tooltip, bool active)
    {
        var btn = new Button
        {
            AutoSize = false,
            Width = Math.Min(168, Math.Max(72, TextRenderer.MeasureText(text, AppTheme.Fonts.Caption(FontStyle.Bold)).Width + 28)),
            Height = 26,
            Text = text,
            Tag = tooltip,
            FlatStyle = FlatStyle.Flat,
            BackColor = active ? AppTheme.Blue : AppTheme.BgAlt,
            ForeColor = active ? AppTheme.OnPrimary : AppTheme.Navy,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Margin = AppTheme.Pad(0, 0, 6, 0),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = active ? AppTheme.Blue : AppTheme.Border;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.MouseOverBackColor = active ? AppTheme.Blue : AppTheme.InfoSoft;
        if (!string.IsNullOrWhiteSpace(tooltip))
            SetContextualToolTip(btn, tooltip);
        return btn;
    }


    private void InlineMaterialList_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ListBox list || e.Index < 0 || e.Index >= list.Items.Count) return;
        var item = list.Items[e.Index] as MaterialSuggestListItem;
        if (item == null) return;

        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var bounds = e.Bounds;
        Color bg = selected ? AppTheme.InfoSoft : AppTheme.Panel;
        Color titleColor = AppTheme.Navy;
        Color muted = AppTheme.Muted;

        using (var back = new SolidBrush(bg))
            e.Graphics.FillRectangle(back, bounds);

        var m = item.Material;
        var codeRect = new Rectangle(bounds.Left + 10, bounds.Top + 7, 92, 20);
        var priceRect = new Rectangle(bounds.Right - 120, bounds.Top + 7, 105, 20);
        var descRect = new Rectangle(bounds.Left + 110, bounds.Top + 6, Math.Max(80, bounds.Width - 245), 22);
        var hierarchyRect = new Rectangle(bounds.Left + 110, bounds.Top + 30, Math.Max(80, bounds.Width - 124), 20);

        using var codeBack = new SolidBrush(selected ? AppTheme.Blue : AppTheme.GridAlt);
        using var codePen = new Pen(AppTheme.WithAlpha(AppTheme.Blue, 70));
        using var codePath = AppTheme.RoundedRect(codeRect, 8);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillPath(codeBack, codePath);
        e.Graphics.DrawPath(codePen, codePath);

        TextRenderer.DrawText(e.Graphics, m.Codigo, AppTheme.Fonts.Caption(FontStyle.Bold), codeRect, selected ? AppTheme.OnPrimary : AppTheme.Blue, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        string priceText = ConvertUfToProjectCurrency(m.MatUf + m.MoUf).ToString(ProjectCurrencyNumberFormat()) + " / " + (string.IsNullOrWhiteSpace(m.Unidad) ? "UD" : m.Unidad);
        TextRenderer.DrawText(e.Graphics, priceText, AppTheme.Fonts.Caption(FontStyle.Bold), priceRect, AppTheme.Green, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, m.Descripcion, AppTheme.Fonts.BodySmall(FontStyle.Bold), descRect, titleColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        string hierarchy = string.IsNullOrWhiteSpace(item.Hierarchy) ? "Sin jerarquía catalogada" : item.Hierarchy.Replace(" → ", " › ");
        if (!string.IsNullOrWhiteSpace(item.TipoInstalacion))
            hierarchy += "  ·  " + item.TipoInstalacion;
        if (!string.IsNullOrWhiteSpace(m.Unidad))
            hierarchy += "  ·  UD " + m.Unidad;

        TextRenderer.DrawText(e.Graphics, hierarchy, AppTheme.Fonts.Caption(), hierarchyRect, muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        using var line = new Pen(AppTheme.Border);
        e.Graphics.DrawLine(line, bounds.Left + 8, bounds.Bottom - 1, bounds.Right - 8, bounds.Bottom - 1);
    }


    internal void HideInlineMaterialSuggest()
    {
        if (inlineMaterialPanel != null)
            inlineMaterialPanel.Visible = false;
    }


    private bool SelectInlineMaterial()
    {
        if (inlineMaterialList == null || inlineMaterialList.SelectedIndex < 0) return false;
        if (inlineMaterialList.SelectedItem is not MaterialSuggestListItem item) return false;

        var selected = item.Material;

        HideInlineMaterialSuggest();

        if (gridFixed != null && gridFixed.CurrentCell != null)
        {
            int row = inlineMaterialRowIndex >= 0 ? inlineMaterialRowIndex : gridFixed.CurrentCell.RowIndex;

            if (gridFixed.IsCurrentCellInEditMode)
                gridFixed.EndEdit();

            ApplySelectedMaterialToVisualRow(row, selected);
            return true;
        }

        return false;
    }


    private void ApplySelectedMaterialToVisualRow(int rowIndex, MaterialRow selected)
    {
        if (rowIndex < 0) return;

        int absoluteRow = ToAbsoluteCubicacionRowIndex(rowIndex);
        var rows = Cubicacion.Where(x => x.ItemId == currentItemId).ToList();
        CubicacionRow? rowData = absoluteRow >= 0 && absoluteRow < rows.Count ? rows[absoluteRow] : null;

        if (rowData == null)
        {
            rowData = new CubicacionRow
            {
                ItemId = currentItemId,
                Tipo = "MAT",
                Area = "General"
            };

            Cubicacion.Add(rowData);
        }

        ApplyMaterialToRow(rowData, selected);
        rowData.Cantidad = SumQtyRow(rowIndex);

        PaintCubicacionRow(rowIndex, rowData);
        NormalizeCubicacionGridRows();
        UpdateKpis(Cubicacion.Where(x => x.ItemId == currentItemId && !string.IsNullOrWhiteSpace(x.Codigo)).ToList());

        if (gridFixed != null && rowIndex < gridFixed.Rows.Count)
        {
            // Hist.: saltar a la primera celda de zona (Q1) de la grilla unificada.
            gridFixed.Focus();
            gridFixed.CurrentCell = gridFixed.Rows[rowIndex].Cells[QtyGlobalFromOffset(0)];
            EnsureQtyColumnVisible(0);
            gridFixed.BeginEdit(true);
        }
    }
}

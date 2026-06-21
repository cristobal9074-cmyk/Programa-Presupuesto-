using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class ItemizadoWorkspacePage : WorkspacePageBase, IItemizadoView
{
    private readonly ItemizadoPageDeps _deps;
    private readonly ItemizadoPresenter _presenter;
    private DataGridView gridItemizado = new();
    private DataGridView gridItemizadoCubicacionPreview = new();
    private Label lblItemizadoCubicacionPreviewTitle = new();
    private Label lblItemizadoCubicacionPreviewTotals = new();
    private int itemizadoDragRowIndex = -1;
    private string _filterMode = "Todos";
    private Label _lblSummary = null!;

    public override NavigationPage Page => NavigationPage.Itemizado;

    public ItemizadoWorkspacePage(ItemizadoPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        _presenter = new ItemizadoPresenter(deps.Services, deps.Session);
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        BuildUi();
    }

    public override void OnNavigatedTo()
    {
        LoadItemizadoGrid();
        ApplyPendingSelection();
    }

    private ItemizadoPageServices services => _deps.Services;
    private BudgetProjectSession projectSession => _deps.Session;

    public IReadOnlyList<ItemizadoEditableCell> ReadEditableRows()
    {
        if (!IsItemizadoGridReady() || gridItemizado.Columns.Count == 0)
            return Array.Empty<ItemizadoEditableCell>();

        var cells = new List<ItemizadoEditableCell>();
        for (int r = 0; r < gridItemizado.Rows.Count; r++)
        {
            if (gridItemizado.Rows[r].IsNewRow) continue;

            string id = Convert.ToString(gridItemizado.Rows[r].Cells["Id"].Value) ?? "";
            string itemCode = Convert.ToString(gridItemizado.Rows[r].Cells["Item"].Value) ?? "";
            string desc = Convert.ToString(gridItemizado.Rows[r].Cells["Descripcion"].Value) ?? "";
            string unidad = Convert.ToString(gridItemizado.Rows[r].Cells["Unidad"].Value) ?? "GL";
            decimal cant = r < _presenter.CountRows()
                ? (_presenter.GetRowAt(r)?.Cantidad ?? 1m)
                : 1m;

            cells.Add(new ItemizadoEditableCell(id, itemCode, desc, unidad, cant));
        }

        return cells;
    }

    public int SelectedRowIndex => SelectedRow(gridItemizado);

    private void PushUndoPoint(string reason, bool captureUiState = true)
    {
        _deps.Host.PushUndoPoint(reason);
    }

    private void ShowToast(string title, string message, ToastKind kind, int visibleMilliseconds = 4200)
    {
        _deps.Host.ShowToast(title, message, kind, visibleMilliseconds);
    }

    private void MarkProjectDirty(params string[] scopes)
    {
        _deps.Host.MarkProjectDirty(scopes);
    }

    private void ReportHandledException(Exception ex, string context, bool showUser = true)
    {
        _deps.Host.ReportError(ex, context, showUser);
    }

    private void ImportItemizadoFromExcel()
    {
        try
        {
            string? file = _deps.Host.PickItemizadoExcelFile();
            if (string.IsNullOrWhiteSpace(file)) return;

            (ItemizadoImportPlan? plan, string? error) importResult;
            try
            {
                importResult = _presenter.TryBuildImportPlan(file);
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException)
            {
                ShowToast("Importar itemizado", ex.Message, ToastKind.Warning, 7000);
                return;
            }

            if (!string.IsNullOrWhiteSpace(importResult.error))
            {
                ShowToast("Importar itemizado", importResult.error, ToastKind.Warning, 7000);
                return;
            }

            var plan = importResult.plan;
            if (plan == null) return;

            if (plan.RequiresReplaceConfirmation &&
                !_deps.Host.Confirm(
                    plan.ActionLabel,
                    _presenter.BuildReplaceConfirmationMessage(plan.CurrentRowCount, plan.ActionLabel)))
                return;

            PushUndoPoint("Importar itemizado desde Excel");
            _presenter.CommitReplace(plan.Rows);
            MarkProjectDirty("itemizado", "cubicacion", "qty_headers");
            LoadItemizadoGrid();
            ApplyPendingSelection();

            string detail = _presenter.BuildImportStatusMessage(plan.Partidas, plan.Titulos);
            _deps.Host.SetStatus($"Itemizado importado: {detail}.");
            ShowToast("Itemizado importado", detail, ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importar itemizado desde Excel", showUser: true);
        }
    }

    private void BuildUi()
    {
        var card = CleanCard("Itemizado", "Importa, ordena y revisa partidas antes de cubicar");
        Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));  // toolbar de acciones
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));  // filtros
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // grid
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));  // summary strip
        card.Controls.Add(root);
        root.BringToFront();

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 54,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 8, 0, 8),
            Margin = AppTheme.Pad(0)
        };

        var importar = ActionButton("Importar Excel", AppTheme.Green, AppTheme.OnPrimary, 148);
        var pegar = ActionButton("Pegar", AppTheme.Blue, AppTheme.OnPrimary, 90);
        var add = ActionButton("+ Partida", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var titulo = ActionButton("+ Titulo", AppTheme.Panel, AppTheme.Navy, 96);
        var otros = ActionButton("+ Otros", AppTheme.Panel, AppTheme.Navy, 90);
        var sep1 = ToolbarSeparator();
        var up = ActionButton("Subir", AppTheme.Panel, AppTheme.Navy, 86);
        var down = ActionButton("Bajar", AppTheme.Panel, AppTheme.Navy, 86);
        var sep2 = ToolbarSeparator();
        var del = ActionButton("Eliminar fila", AppTheme.Red, AppTheme.OnPrimary, 116);
        var clear = ActionButton("Vaciar todo", AppTheme.Panel, AppTheme.Red, 110);

        SetContextualToolTip(importar, "Importar partidas desde Excel (Ctrl+O)");
        SetContextualToolTip(pegar, "Pegar itemizado desde portapapeles (Ctrl+V) — detecta columnas automáticamente");
        SetContextualToolTip(add, "Agregar nueva partida asistida");
        SetContextualToolTip(titulo, "Insertar título de sección");
        SetContextualToolTip(otros, "Agregar línea 'Otros no mencionados'");
        SetContextualToolTip(up, "Mover partida seleccionada hacia arriba");
        SetContextualToolTip(down, "Mover partida seleccionada hacia abajo");
        SetContextualToolTip(del, "Eliminar partida seleccionada");
        SetContextualToolTip(clear, "Vaciar todo el itemizado");

        importar.Click += (_, _) => ImportItemizadoFromExcel();
        pegar.Click += (_, _) => PasteItemizadoFromClipboard();
        add.Click += (_, _) => AddAssistedPartidaFromDialog();
        titulo.Click += (_, _) => { PushUndoPoint("Agregar titulo de itemizado"); AddTituloItemizado(); };
        otros.Click += (_, _) => { PushUndoPoint("Agregar otros debajo"); AddItemizadoBelow("OTROS NO MENCIONADOS", "GL"); };
        up.Click += (_, _) => { PushUndoPoint("Mover partida"); MoveItemizado(-1); };
        down.Click += (_, _) => { PushUndoPoint("Mover partida"); MoveItemizado(1); };
        del.Click += (_, _) => { PushUndoPoint("Eliminar partida"); DeleteItemizado(); };
        clear.Click += (_, _) => { PushUndoPoint("Vaciar itemizado"); ClearItemizado(); };

        actions.Controls.AddRange(new Control[] { importar, pegar, add, titulo, otros, sep1, up, down, sep2, del, clear });
        root.Controls.Add(actions, 0, 0);
        root.Controls.Add(BuildFilterStrip(), 0, 1);

        gridItemizado = MakeGrid();
        gridItemizado.Dock = DockStyle.Fill;
        gridItemizado.AllowUserToAddRows = true;
        gridItemizado.AllowDrop = true;
        gridItemizado.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        gridItemizado.ScrollBars = ScrollBars.Both;
        gridItemizado.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        gridItemizado.CellBeginEdit += (_, e) =>
        {
            if (e.ColumnIndex < 0 || gridItemizado.Columns[e.ColumnIndex].Name != "Cubicar")
                PushUndoPoint("Editar itemizado", captureUiState: false);
        };
        gridItemizado.CellEndEdit += (_, _) => SaveItemizadoFromGrid();
        gridItemizado.CellContentClick += GridItemizado_CellContentClick;
        gridItemizado.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                GoToCubicacionFromItemizadoRow(e.RowIndex);
        };
        gridItemizado.MouseDown += GridItemizado_MouseDownForDragDrop;
        gridItemizado.MouseDown += GridItemizado_ShowContextMenu;
        gridItemizado.MouseMove += GridItemizado_MouseMoveForDragDrop;
        gridItemizado.DragOver += GridItemizado_DragOver;
        gridItemizado.DragDrop += GridItemizado_DragDrop;
        InstallItemizadoSmartPasteHook();
        root.Controls.Add(gridItemizado, 0, 2);
        root.Controls.Add(BuildSummaryStrip(), 0, 3);
        ConfigureItemizadoColumns();
        LoadItemizadoGrid();
        UpdateGridEmptyState(
            gridItemizado,
            "ItemizadoPrincipal",
            "Sin itemizado cargado",
            "Importa o crea partidas para comenzar a preparar la cubicacion.",
            "Importar",
            ImportItemizadoFromExcel);
        ApplyPendingSelection();
    }

    private void ApplyPendingSelection()
    {
        string? pendingId = projectSession.PendingItemizadoSelectionId;
        if (string.IsNullOrWhiteSpace(pendingId))
        {
            if (gridItemizado.Rows.Count > 0)
            {
                try
                {
                    gridItemizado.CurrentCell = gridItemizado.Rows[0].Cells["Descripcion"];
                    gridItemizado.Rows[0].Selected = true;
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Itemizado: selección inicial de celda: {ex.Message}"); }
            }
            return;
        }

        projectSession.PendingItemizadoSelectionId = null;
        for (int i = 0; i < gridItemizado.Rows.Count; i++)
        {
            if (gridItemizado.Rows[i].IsNewRow) continue;
            string id = Convert.ToString(gridItemizado.Rows[i].Cells["Id"].Value) ?? "";
            if (string.Equals(id, pendingId, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    gridItemizado.CurrentCell = gridItemizado.Rows[i].Cells["Descripcion"];
                    gridItemizado.Rows[i].Selected = true;
                    gridItemizado.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 2);
                }
                catch { }
                break;
            }
        }
    }

    private void ConfigureItemizadoColumns()
    {
        gridItemizado.Columns.Add("Id", "ID");
        gridItemizado.Columns.Add("Item", "Item");
        gridItemizado.Columns.Add("Descripcion", "Descripción");
        gridItemizado.Columns.Add("Unidad", "Ud.");
        gridItemizado.Columns.Add("Estado", "Estado");
        gridItemizado.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "Cubicar",
            HeaderText = "Acción",
            Text = "Cubicar",
            UseColumnTextForButtonValue = true,
            FlatStyle = FlatStyle.Flat
        });
        gridItemizado.Columns["Estado"].ReadOnly = true;
        gridItemizado.Columns["Estado"].ToolTipText = "Estado de completitud: correcto, en proceso, incompleto o vacio";
        gridItemizado.Columns["Estado"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        gridItemizado.Columns["Estado"].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        gridItemizado.Columns["Cubicar"].ReadOnly = true;
        gridItemizado.Columns["Cubicar"].ToolTipText = "Ir directo a Cubicación para esta partida";
        ProfessionalUiStyles.ApplyTableGrid(gridItemizado);
        ApplyFixedItemizadoGridLayout();
    }

    private void LoadItemizadoGrid()
    {
        if (!IsItemizadoGridReady()) return;

        gridItemizado.Rows.Clear();

        var gridState = _presenter.BuildGridState();
        var completion = gridState.Completion;

        int totalPartidas = 0, completadas = 0;

        foreach (var x in gridState.Rows)
        {
            var state = completion.GetState(x.Id);
            var detail = completion.GetDetail(x.Id);

            if (!x.EsTitulo)
            {
                totalPartidas++;
                if (state == PartidaCompletionState.Completed) completadas++;

                bool skip = _filterMode switch
                {
                    "Incompletos" => state == PartidaCompletionState.Completed || x.ExcluidoCubicacion,
                    "Pendientes"  => state != PartidaCompletionState.Empty,
                    _ => false
                };
                if (skip) continue;
            }

            int r = gridItemizado.Rows.Add(x.Id, x.Item, x.Descripcion, x.Unidad, FormatCompletionBadge(state, detail, x.EsTitulo, x.ExcluidoCubicacion), x.EsTitulo ? "" : "Cubicar");
            gridItemizado.Rows[r].Cells["Estado"].ToolTipText = FormatCompletionTooltip(state, detail, x.EsTitulo, x.ExcluidoCubicacion);
            if (x.EsTitulo) MarkTitleRow(gridItemizado.Rows[r]);
            if (!x.EsTitulo) ApplyPartidaStatusCellStyle(gridItemizado.Rows[r].Cells["Estado"], state, x.ExcluidoCubicacion);
        }

        UpdateGridEmptyState(
            gridItemizado,
            "ItemizadoPrincipal",
            "Sin itemizado cargado",
            "Importa o crea partidas para comenzar a preparar la cubicacion.",
            "Importar",
            ImportItemizadoFromExcel);

        UpdateSummaryStrip(totalPartidas, completadas);
    }

    private void UpdateSummaryStrip(int total, int completed)
    {
        if (_lblSummary == null || _lblSummary.IsDisposed) return;
        int pct = total > 0 ? (int)Math.Round(completed * 100.0 / total) : 0;
        decimal totalUf = projectSession.Cubicacion.Sum(x => x.UfTotal);
        _lblSummary.Text = $"{total} partidas   ·   {completed} completas   ·   {pct}% listo   ·   {totalUf:N3} UF cubicadas";
    }

    private void ApplyFixedItemizadoGridLayout()
    {
        if (!IsItemizadoGridReady()) return;

        gridItemizado.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        gridItemizado.RowHeadersVisible = false;
        gridItemizado.ColumnHeadersHeight = 36;
        gridItemizado.RowTemplate.Height = 34;

        gridItemizado.Columns["Id"].Visible = false;
        gridItemizado.Columns["Item"].Visible = true;
        gridItemizado.Columns["Descripcion"].Visible = true;
        gridItemizado.Columns["Unidad"].Visible = true;
        gridItemizado.Columns["Estado"].Visible = true;
        gridItemizado.Columns["Cubicar"].Visible = true;

        gridItemizado.Columns["Item"].DisplayIndex = 0;
        gridItemizado.Columns["Descripcion"].DisplayIndex = 1;
        gridItemizado.Columns["Unidad"].DisplayIndex = 2;
        gridItemizado.Columns["Estado"].DisplayIndex = 3;
        gridItemizado.Columns["Cubicar"].DisplayIndex = 4;

        gridItemizado.Columns["Item"].MinimumWidth = 108;
        gridItemizado.Columns["Descripcion"].MinimumWidth = 620;
        gridItemizado.Columns["Unidad"].MinimumWidth = 86;
        gridItemizado.Columns["Estado"].MinimumWidth = 190;
        gridItemizado.Columns["Cubicar"].MinimumWidth = 150;

        gridItemizado.Columns["Item"].Width = 110;
        gridItemizado.Columns["Descripcion"].Width = 760;
        gridItemizado.Columns["Unidad"].Width = 90;
        gridItemizado.Columns["Estado"].Width = 210;
        gridItemizado.Columns["Cubicar"].Width = 160;

        gridItemizado.Columns["Item"].FillWeight = 7;
        gridItemizado.Columns["Descripcion"].FillWeight = 61;
        gridItemizado.Columns["Unidad"].FillWeight = 7;
        gridItemizado.Columns["Estado"].FillWeight = 14;
        gridItemizado.Columns["Cubicar"].FillWeight = 11;

        gridItemizado.Columns["Item"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        gridItemizado.Columns["Unidad"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        gridItemizado.Columns["Cubicar"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        foreach (DataGridViewColumn column in gridItemizado.Columns)
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
    }

    private void SaveItemizadoFromGrid()
    {
        if (!IsItemizadoGridReady() || gridItemizado.Columns.Count == 0) return;

        _presenter.SyncFromView(ReadEditableRows());
        MarkProjectDirty("itemizado");
    }

    private bool IsItemizadoGridReady()
        => gridItemizado != null
           && !gridItemizado.IsDisposed
           && !gridItemizado.Disposing;

    private void GridItemizado_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (gridItemizado.Columns[e.ColumnIndex].Name == "Cubicar")
            GoToCubicacionFromItemizadoRow(e.RowIndex);
    }

    private void GoToCubicacionFromItemizadoRow(int rowIndex)
    {
        try
        {
            SaveItemizadoFromGrid();
            if (rowIndex < 0 || rowIndex >= gridItemizado.Rows.Count) return;
            if (gridItemizado.Rows[rowIndex].IsNewRow) return;

            string id = Convert.ToString(gridItemizado.Rows[rowIndex].Cells["Id"].Value) ?? "";
            if (string.IsNullOrWhiteSpace(id)) return;

            string? validation = _presenter.ValidateCubicacionNavigation(id);
            if (validation != null)
            {
                ShowToast("Itemizado", validation, ToastKind.Warning);
                return;
            }

            var navigation = _presenter.TryBuildCubicacionNavigation(id);
            if (navigation == null) return;

            _deps.Navigation.NavigateTo(
                AppRoute.Cubicacion,
                new CubicacionNavigationContext(navigation.ItemId));
            ShowToast("Partida abierta", $"Cubicación del ítem {navigation.ItemCode}: {ShortLabel(navigation.Description, 56)}", ToastKind.Success, 2600);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Ir de Itemizado a Cubicación", showUser: true);
        }
    }

    private void AddItemizadoBelow(string desc, string unidad)
    {
        SaveItemizadoFromGrid();
        var result = _presenter.AddBelow(SelectedRowIndex, desc, unidad);
        LoadItemizadoGrid();

        if (result.SelectedIndex >= 0 && result.SelectedIndex < gridItemizado.Rows.Count)
        {
            gridItemizado.CurrentCell = gridItemizado.Rows[result.SelectedIndex].Cells["Descripcion"];
            gridItemizado.Rows[result.SelectedIndex].Selected = true;
            gridItemizado.BeginEdit(true);
        }
    }

    private void AddTituloItemizado()
    {
        SaveItemizadoFromGrid();
        var result = _presenter.AddTitle();
        LoadItemizadoGrid();

        if (result.SelectedIndex >= 0 && result.SelectedIndex < gridItemizado.Rows.Count)
        {
            gridItemizado.CurrentCell = gridItemizado.Rows[result.SelectedIndex].Cells["Descripcion"];
            gridItemizado.Rows[result.SelectedIndex].Selected = true;
            gridItemizado.BeginEdit(true);
        }
    }

    private void MoveItemizado(int dir)
    {
        SaveItemizadoFromGrid();
        var result = _presenter.Move(SelectedRowIndex, dir);
        if (result.SelectedIndex < 0 || result.SelectedIndex >= _presenter.CountRows()) return;

        LoadItemizadoGrid();
        gridItemizado.CurrentCell = gridItemizado.Rows[result.SelectedIndex].Cells["Descripcion"];
        gridItemizado.Rows[result.SelectedIndex].Selected = true;
    }

    private void DeleteItemizado()
    {
        int row = SelectedRowIndex;
        var item = _presenter.GetRowAt(row);
        if (item == null) return;
        if (!_deps.Host.Confirm("Eliminar partida", _presenter.BuildDeleteConfirmationMessage(item.Descripcion)))
            return;

        var result = _presenter.DeleteAt(row);
        MarkProjectDirty("itemizado", "cubicacion", "qty_headers");
        LoadItemizadoGrid();

        if (result.SelectedIndex >= 0 && result.SelectedIndex < gridItemizado.Rows.Count)
        {
            gridItemizado.CurrentCell = gridItemizado.Rows[result.SelectedIndex].Cells["Descripcion"];
            gridItemizado.Rows[result.SelectedIndex].Selected = true;
        }
    }

    private void ClearItemizado()
    {
        if (_presenter.CountRows() == 0) return;

        if (!_deps.Host.Confirm("Vaciar itemizado", _presenter.BuildClearConfirmationMessage(), warning: true))
            return;

        _presenter.ClearAll();
        MarkProjectDirty("itemizado", "cubicacion", "qty_headers");
        LoadItemizadoGrid();
        _deps.Host.SetStatus("Itemizado vaciado.");
    }

    private void GridItemizado_MouseDownForDragDrop(object? sender, MouseEventArgs e)
    {
        itemizadoDragRowIndex = gridItemizado.HitTest(e.X, e.Y).RowIndex;
    }

    private void GridItemizado_ShowContextMenu(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right) return;
        var hit = gridItemizado.HitTest(e.X, e.Y);
        if (hit.RowIndex < 0) return;
        gridItemizado.ClearSelection();
        gridItemizado.Rows[hit.RowIndex].Selected = true;
        gridItemizado.CurrentCell = gridItemizado.Rows[hit.RowIndex].Cells[1];

        string? rowId = gridItemizado.Rows[hit.RowIndex].Cells["Id"].Value?.ToString();
        var row = projectSession.Itemizado.FirstOrDefault(r => r.Id == rowId);
        if (row == null || row.EsTitulo) return;

        var menu = new ContextMenuStrip();
        string label = row.ExcluidoCubicacion ? "Incluir en cubicación" : "Excluir de cubicación";
        menu.Items.Add(label, null, (_, _) =>
        {
            row.ExcluidoCubicacion = !row.ExcluidoCubicacion;
            LoadItemizadoGrid();
        });
        menu.Show(gridItemizado, e.Location);
    }

    private void GridItemizado_MouseMoveForDragDrop(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || itemizadoDragRowIndex < 0 || itemizadoDragRowIndex >= gridItemizado.Rows.Count) return;
        if (gridItemizado.Rows[itemizadoDragRowIndex].IsNewRow) return;
        gridItemizado.DoDragDrop(itemizadoDragRowIndex, DragDropEffects.Move);
    }

    private void GridItemizado_DragOver(object? sender, DragEventArgs e)
    {
        e.Effect = e.Data != null && e.Data.GetDataPresent(typeof(int)) ? DragDropEffects.Move : DragDropEffects.None;
    }

    private void GridItemizado_DragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data == null || !e.Data.GetDataPresent(typeof(int))) return;
        int from = (int)e.Data.GetData(typeof(int))!;
        Point point = gridItemizado.PointToClient(new Point(e.X, e.Y));
        int to = gridItemizado.HitTest(point.X, point.Y).RowIndex;
        if (to < 0) to = Math.Max(0, _presenter.CountRows() - 1);
        if (from == to) return;

        PushUndoPoint("Reordenar itemizado con drag-and-drop");
        SaveItemizadoFromGrid();
        var result = _presenter.MoveTo(from, to);
        MarkProjectDirty("itemizado");
        LoadItemizadoGrid();
        if (result.SelectedIndex >= 0 && result.SelectedIndex < gridItemizado.Rows.Count)
        {
            gridItemizado.CurrentCell = gridItemizado.Rows[result.SelectedIndex].Cells["Descripcion"];
            gridItemizado.Rows[result.SelectedIndex].Selected = true;
        }
        RefreshItemizadoCubicacionPreviewFromSelection();
        _deps.Host.SetStatus("Itemizado reordenado con drag-and-drop.");
    }

    private void RefreshItemizadoCubicacionPreviewFromSelection()
    {
        try
        {
            if (gridItemizadoCubicacionPreview == null || gridItemizadoCubicacionPreview.IsDisposed) return;
            if (gridItemizado == null || gridItemizado.IsDisposed || gridItemizado.Columns.Count == 0) return;

            int rowIndex = SelectedRow(gridItemizado);
            string id = "";
            if (rowIndex >= 0 && rowIndex < gridItemizado.Rows.Count && !gridItemizado.Rows[rowIndex].IsNewRow)
                id = Convert.ToString(gridItemizado.Rows[rowIndex].Cells["Id"].Value) ?? "";

            var item = projectSession.Itemizado.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            var rows = projectSession.Cubicacion.Where(x => string.Equals(x.ItemId, id, StringComparison.OrdinalIgnoreCase)).ToList();
            gridItemizadoCubicacionPreview.Rows.Clear();

            if (item == null || item.EsTitulo)
            {
                if (lblItemizadoCubicacionPreviewTitle != null) lblItemizadoCubicacionPreviewTitle.Text = "Split-view Cubicación";
                if (lblItemizadoCubicacionPreviewTotals != null) lblItemizadoCubicacionPreviewTotals.Text = "Selecciona una partida para previsualizar materiales, cantidades y UF.";
                return;
            }

            if (lblItemizadoCubicacionPreviewTitle != null)
                lblItemizadoCubicacionPreviewTitle.Text = $"{item.Item} · {ShortLabel(item.Descripcion, 52)}";

            decimal total = rows.Sum(x => x.UfTotal);
            decimal mat = rows.Sum(x => x.Cantidad * x.MatUf);
            decimal mo = rows.Sum(x => x.Cantidad * x.MoUf);
            if (lblItemizadoCubicacionPreviewTotals != null)
                lblItemizadoCubicacionPreviewTotals.Text = $"{rows.Count:N0} líneas · Mat {mat:N3} UF · MO {mo:N3} UF · Total {total:N3} UF";

            foreach (var r in rows.OrderBy(x => x.Codigo).ThenBy(x => x.Descripcion))
            {
                int idx = gridItemizadoCubicacionPreview.Rows.Add(r.Codigo, r.Descripcion, r.Unidad, r.Cantidad.ToString("N2"), r.UfTotal.ToString("N3"));
                gridItemizadoCubicacionPreview.Rows[idx].Cells["Descripcion"].ToolTipText = r.Descripcion;
            }

            if (rows.Count == 0)
                gridItemizadoCubicacionPreview.Rows.Add("-", "Sin cubicación todavía. Doble clic en la partida para cubicar.", "", "", "");
        }
        catch
        {
        }
    }

    private Control BuildItemizadoCubicacionPreviewPanel()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.PanelSoft,
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        lblItemizadoCubicacionPreviewTitle = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Split-view Cubicación",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true,
            BackColor = AppTheme.PanelSoft
        };
        root.Controls.Add(lblItemizadoCubicacionPreviewTitle, 0, 0);

        lblItemizadoCubicacionPreviewTotals = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Selecciona una partida para ver su cubicación en tiempo real.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = AppTheme.PanelSoft
        };
        root.Controls.Add(lblItemizadoCubicacionPreviewTotals, 0, 1);

        gridItemizadoCubicacionPreview = MakeGrid();
        gridItemizadoCubicacionPreview.Dock = DockStyle.Fill;
        gridItemizadoCubicacionPreview.ReadOnly = true;
        gridItemizadoCubicacionPreview.AllowUserToAddRows = false;
        gridItemizadoCubicacionPreview.Columns.Add("Codigo", "CÓDIGO");
        gridItemizadoCubicacionPreview.Columns.Add("Descripcion", "DESCRIPCIÓN");
        gridItemizadoCubicacionPreview.Columns.Add("Unidad", "UD");
        gridItemizadoCubicacionPreview.Columns.Add("Cantidad", "CANT");
        gridItemizadoCubicacionPreview.Columns.Add("Uf", "UF");
        gridItemizadoCubicacionPreview.Columns["Codigo"].Width = 85;
        gridItemizadoCubicacionPreview.Columns["Descripcion"].Width = 220;
        gridItemizadoCubicacionPreview.Columns["Unidad"].Width = 48;
        gridItemizadoCubicacionPreview.Columns["Cantidad"].Width = 70;
        gridItemizadoCubicacionPreview.Columns["Uf"].Width = 78;
        root.Controls.Add(gridItemizadoCubicacionPreview, 0, 2);
        return root;
    }

    private static int SelectedRow(DataGridView g) => g.CurrentRow?.Index ?? -1;

    private static void MarkTitleRow(DataGridViewRow row)
    {
        row.DefaultCellStyle.BackColor = AppTheme.InfoSoft;
        row.DefaultCellStyle.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
    }

    private static void ApplyPartidaStatusCellStyle(DataGridViewCell cell, PartidaCompletionState state, bool excluido = false)
    {
        cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        cell.Style.Font = AppTheme.Fonts.Micro(System.Drawing.FontStyle.Bold);
        if (excluido)
        {
            cell.Style.BackColor = AppTheme.PanelSoft;
            cell.Style.ForeColor = AppTheme.Muted;
            return;
        }
        cell.Style.BackColor = state switch
        {
            PartidaCompletionState.Completed => AppTheme.SuccessSoft,
            PartidaCompletionState.Incomplete => AppTheme.WarningSoft,
            _ => AppTheme.PanelSoft
        };
        cell.Style.ForeColor = state switch
        {
            PartidaCompletionState.Completed => AppTheme.Green,
            PartidaCompletionState.Incomplete => AppTheme.Amber,
            _ => AppTheme.Muted
        };
    }

    private static string FormatCompletionBadge(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup, bool excluido = false)
    {
        if (isGroup) return "";
        if (excluido) return "N/A";
        return state switch
        {
            PartidaCompletionState.Completed => "Listo",
            PartidaCompletionState.Incomplete => $"{detail.CompletedPct:F0}%",
            _ => "Pendiente"
        };
    }

    private static string FormatCompletionTooltip(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup, bool excluido = false)
    {
        if (excluido) return "Partida excluida de cubicacion.";
        string prefix = isGroup ? "Sección" : "Partida";
        return state switch
        {
            PartidaCompletionState.Completed => $"{prefix} completa ({detail.CompletedPartidas}/{detail.TotalPartidas} materiales cubicados).",
            PartidaCompletionState.Incomplete => $"{prefix} incompleta ({detail.CompletedPartidas}/{detail.TotalPartidas} materiales cubicados).",
            _ => $"{prefix} sin cubicación todavía."
        };
    }
    private Panel BuildFilterStrip()
    {
        var strip = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(8, 4, 8, 4)
        };
        strip.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Border);
            e.Graphics.DrawLine(pen, 0, strip.Height - 1, strip.Width, strip.Height - 1);
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0)
        };

        Button? activeBtn = null;

        Button MakeFilter(string label, string mode)
        {
            bool isActive = _filterMode == mode;
            var btn = new Button
            {
                Text = label,
                AutoSize = false,
                Width = label == "Mostrar todos" ? 112 : 104,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = isActive ? AppTheme.Qubi.Blue : AppTheme.Panel,
                ForeColor = isActive ? AppTheme.Qubi.OnPrimary : AppTheme.TextDark,
                Font = AppTheme.Fonts.Micro(FontStyle.Bold),
                Margin = AppTheme.Pad(0, 0, 6, 0),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = isActive ? AppTheme.Qubi.Blue : AppTheme.Border;
            btn.FlatAppearance.BorderSize = 1;
            if (isActive) activeBtn = btn;

            btn.Click += (_, _) =>
            {
                if (activeBtn != null)
                {
                    activeBtn.BackColor = AppTheme.Panel;
                    activeBtn.ForeColor = AppTheme.TextDark;
                    activeBtn.FlatAppearance.BorderColor = AppTheme.Border;
                }
                _filterMode = mode;
                btn.BackColor = AppTheme.Qubi.Blue;
                btn.ForeColor = AppTheme.Qubi.OnPrimary;
                btn.FlatAppearance.BorderColor = AppTheme.Qubi.Blue;
                activeBtn = btn;
                LoadItemizadoGrid();
            };
            return btn;
        }

        var btnTodos = MakeFilter("Mostrar todos", "Todos");
        var btnIncompletos = MakeFilter("Incompletos", "Incompletos");
        var btnPendientes = MakeFilter("Sin cubicar", "Pendientes");
        var sep = new Label
        {
            Text = "|",
            Width = 14,
            Height = 26,
            ForeColor = AppTheme.Border,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = AppTheme.Pad(0, 0, 6, 0)
        };
        var lblCount = new Label
        {
            AutoSize = false,
            Width = 220,
            Height = 26,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Text = "Filtra la lista por estado de avance"
        };

        flow.Controls.AddRange(new Control[] { btnTodos, btnIncompletos, btnPendientes, sep, lblCount });
        strip.Controls.Add(flow);
        return strip;
    }

    private Panel BuildSummaryStrip()
    {
        var strip = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(12, 0, 12, 0)
        };
        strip.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Border);
            e.Graphics.DrawLine(pen, 0, 0, strip.Width, 0);
        };

        _lblSummary = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Cargando resumen...",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent
        };
        strip.Controls.Add(_lblSummary);
        return strip;
    }

    // ─── UI Helpers ───────────────────────────────────────────────────────

    private static Panel CleanCard(string title, string subtitle = "")
    {
        var p = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(0)
        };
        p.Paint += (_, e) =>
        {
            if (p.Width <= 2 * AppTheme.SpaceMD + 8 || p.Height <= 2 * AppTheme.SpaceMD + 8)
                return;

            int headerHeight = 44;
            var header = new Rectangle(
                AppTheme.SpaceMD,
                AppTheme.SpaceMD,
                Math.Max(1, p.Width - 2 * AppTheme.SpaceMD),
                headerHeight);
            using var headerBg = new SolidBrush(AppTheme.Panel);
            e.Graphics.FillRectangle(headerBg, header);
            using var shadow = new SolidBrush(AppTheme.WithAlpha(Color.Black, 8));
            e.Graphics.FillRectangle(shadow, header.X, header.Bottom, Math.Max(1, header.Width), 3);
            using var titleFont = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Body(FontStyle.Bold), FontStyle.Bold);
            using var titleBrush = new SolidBrush(AppTheme.TextDark);
            e.Graphics.DrawString(title, titleFont, titleBrush, header.X + 14, header.Y + 10);
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                using var subFont = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Caption());
                using var subBrush = new SolidBrush(AppTheme.Muted);
                e.Graphics.DrawString(subtitle, subFont, subBrush, header.X + 14, header.Y + 28);
            }
            using var borderPen = new Pen(AppTheme.Border);
            var border = new Rectangle(
                AppTheme.SpaceMD,
                AppTheme.SpaceMD,
                Math.Max(1, p.Width - 2 * AppTheme.SpaceMD - 1),
                Math.Max(1, p.Height - 2 * AppTheme.SpaceMD - 1));
            e.Graphics.DrawRectangle(borderPen, border);
        };
        return p;
    }

    private static ModernActionButton ActionButtonWithIcon(string text, string iconGlyph, Color bg, Color fg, int width)
    {
        bool isGhost = bg == AppTheme.Panel;
        Color hover = isGhost
            ? (fg.ToArgb() == AppTheme.Red.ToArgb() ? AppTheme.ErrorSoft : AppTheme.InfoSoft)
            : AppTheme.Darken(bg, 0.08F);
        Color pressed = isGhost ? AppTheme.DisabledSurface
            : AppTheme.Darken(bg, 0.16F);
        Color border = isGhost ? AppTheme.Border : bg;
        Color hoverBorder = isGhost ? (fg.ToArgb() == AppTheme.Red.ToArgb() ? AppTheme.Red : AppTheme.Blue) : hover;

        var b = new ModernActionButton
        {
            Text = text,
            IconGlyph = iconGlyph,
            Width = width,
            Height = 32,
            BackColor = bg,
            ForeColor = fg,
            FlatStyle = FlatStyle.Flat,
            Margin = AppTheme.Pad(0, 0, 4, 0)
        };
        b.Configure(bg, fg, border, hover, hoverBorder, pressed, isGhost);
        return b;
    }

    private static Panel ToolbarSeparator()
    {
        return new Panel
        {
            Width = 1,
            Height = 28,
            BackColor = AppTheme.Border,
            Margin = AppTheme.Pad(4, 0, 8, 0)
        };
    }

    private void SetContextualToolTip(Control? control, string text)
    {
        if (control == null) return;
        var tip = new ToolTip { AutomaticDelay = 500, AutoPopDelay = 8000, InitialDelay = 500 };
        tip.SetToolTip(control, text);
    }

    private static DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = false,
            AllowUserToOrderColumns = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 32,
            RowTemplate = { Height = 30 },
            EnableHeadersVisualStyles = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            ReadOnly = false,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText,
            VirtualMode = false
        };
        g.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        g.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.Font = AppTheme.Fonts.Table();
        g.GridColor = AppTheme.BorderSoft;
        g.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.StandardTab = true;
        return g;
    }

    private void UpdateGridEmptyState(DataGridView grid, string key, string title, string subtitle, string actionLabel, Action? action)
    {
        if (grid.Parent != null)
        {
            string tag = $"EmptyState_{key}";
            foreach (Control control in grid.Parent.Controls.Cast<Control>().Where(c => Equals(c.Tag, tag)).ToList())
            {
                grid.Parent.Controls.Remove(control);
                control.Dispose();
            }
        }

        bool empty = grid.Rows.Count == 0 || (grid.Rows.Count == 1 && grid.Rows[0].IsNewRow);
        grid.Visible = !empty;
        if (!empty) return;

        grid.Visible = false;
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Tag = $"EmptyState_{key}"
        };
        panel.Paint += (_, e) =>
        {
            if (panel.Width < 260 || panel.Height < 120)
                return;

            int cx = panel.Width / 2;
            int cy = panel.Height / 2;
            using var titleFont = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Title(), FontStyle.Bold);
            using var subFont = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Body());
            using var titleBrush = new SolidBrush(AppTheme.Muted);
            using var subBrush = new SolidBrush(AppTheme.Border);
            var textRect = new RectangleF(Math.Max(16, cx - 220), Math.Max(12, cy - 56), Math.Min(440, panel.Width - 32), 72);
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
            e.Graphics.DrawString(title, titleFont, titleBrush, textRect, center);
            textRect.Y += 34;
            e.Graphics.DrawString(subtitle, subFont, subBrush, textRect, center);
        };
        if (!string.IsNullOrWhiteSpace(actionLabel) && action != null)
        {
            var btn = new Button
            {
                Text = actionLabel,
                Width = 140,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = AppTheme.Blue,
                ForeColor = AppTheme.OnPrimary,
                Font = AppTheme.Fonts.Table(FontStyle.Bold)
            };
            panel.Layout += (_, _) =>
            {
                btn.Location = new Point(
                    Math.Max(12, (panel.ClientSize.Width - btn.Width) / 2),
                    Math.Max(70, (panel.ClientSize.Height / 2) + 22));
            };
            btn.Click += (_, _) => action();
            panel.Controls.Add(btn);
        }
        grid.Parent?.Controls.Add(panel);
        panel.BringToFront();
    }

    private static string ShortLabel(string text, int max)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text.Length <= max ? text : text[..max] + "…";
    }

    private static bool DoCellPaste(DataGridView grid, string text, Action? afterPaste = null)
    {
        if (string.IsNullOrEmpty(text) || grid.CurrentCell == null) return false;

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n').ToList();
        while (lines.Count > 0 && string.IsNullOrEmpty(lines[^1]))
            lines.RemoveAt(lines.Count - 1);
        if (lines.Count == 0) return false;

        if (lines.Count == 1 && !lines[0].Contains('\t')) return false;

        int startRow = grid.CurrentCell.RowIndex;
        int startCol = grid.CurrentCell.ColumnIndex;
        int pasted = 0, skipped = 0;

        for (int r = 0; r < lines.Count; r++)
        {
            int targetRow = startRow + r;
            if (targetRow >= grid.RowCount) { skipped++; continue; }

            var cells = lines[r].Split('\t');
            for (int c = 0; c < cells.Length; c++)
            {
                int targetCol = startCol + c;
                if (targetCol >= grid.ColumnCount) { skipped++; continue; }

                var col = grid.Columns[targetCol];
                if (col.ReadOnly || !col.Visible) { skipped++; continue; }

                string val = cells[c].Trim();
                grid.Rows[targetRow].Cells[targetCol].Value = val;
                pasted++;
            }
        }

        if (pasted > 0)
        {
            afterPaste?.Invoke();
        }

        return pasted > 0;
    }
}

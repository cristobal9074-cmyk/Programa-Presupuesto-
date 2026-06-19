using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class ItemizadoWorkspacePage : WorkspacePageBase
{
    private readonly ItemizadoPageDeps _deps;
    private readonly CubicacionPresenter cubicacionPresenter;
    private DataGridView gridItemizado = new();
    private DataGridView gridItemizadoCubicacionPreview = new();
    private Label lblItemizadoCubicacionPreviewTitle = new();
    private Label lblItemizadoCubicacionPreviewTotals = new();
    private int itemizadoDragRowIndex = -1;
    private int itemizadoDropTargetIndex = -1;
    private System.Windows.Forms.Timer? itemizadoDragScrollTimer;
    private readonly PegarItemizadoUseCase _pegarItemizadoUseCase = new();
    private readonly ImportarItemizadoUseCase _importarItemizadoUseCase = new();

    public override NavigationPage Page => NavigationPage.Itemizado;

    public ItemizadoWorkspacePage(ItemizadoPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        cubicacionPresenter = new CubicacionPresenter(deps.Services, deps.Session);
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        BuildUi();
    }

    public override void OnNavigatedTo()
    {
        LoadItemizadoGrid();
        ApplyPendingSelection();
    }

    private AppServices services => _deps.Services;
    private BudgetProjectSession projectSession => _deps.Session;
    private List<ItemizadoRow> Itemizado => _deps.Session.Itemizado;
    private List<CubicacionRow> Cubicacion => _deps.Session.Cubicacion;
    private Dictionary<string, string[]> qtyHeadersByItem => _deps.Session.QtyHeadersByItem;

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
        _deps.Host.ReportError(ex, context);
    }

    private void Navigate(string pageKey)
    {
        if (Enum.TryParse<NavigationPage>(pageKey, out var page))
            _deps.Host.Navigate(page);
    }

    private void BuildUi()
    {
        var card = CleanCard("Itemizado", "Importa, ordena y revisa partidas antes de cubicar");
        Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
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

        var importar = ActionButtonWithIcon("Importar", "", AppTheme.Green, Color.White, 114);
        var pegar = ActionButtonWithIcon("Pegar", "", AppTheme.Blue, Color.White, 90);
        var add = ActionButtonWithIcon("Partida", "", AppTheme.Navy, Color.White, 104);
        var titulo = ActionButtonWithIcon("Título", "", Color.White, AppTheme.Navy, 92);
        var otros = ActionButtonWithIcon("Otros", "", Color.White, AppTheme.Navy, 88);
        var sep1 = ToolbarSeparator();
        var up = ActionButtonWithIcon("Subir", "", Color.White, AppTheme.Navy, 80);
        var down = ActionButtonWithIcon("Bajar", "", Color.White, AppTheme.Navy, 80);
        var sep2 = ToolbarSeparator();
        var del = ActionButtonWithIcon("Eliminar", "", AppTheme.Red, Color.White, 100);
        var clear = ActionButtonWithIcon("Vaciar", "", Color.White, AppTheme.Red, 86);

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
        gridItemizado.MouseMove += GridItemizado_MouseMoveForDragDrop;
        gridItemizado.DragOver += GridItemizado_DragOver;
        gridItemizado.DragDrop += GridItemizado_DragDrop;
        InstallItemizadoSmartPasteHook();
        root.Controls.Add(gridItemizado, 0, 1);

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

    private void ImportItemizadoFromExcel()
    {
        try
        {
            using var dlg = new OpenFileDialog
            {
                Filter = "Archivos Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|Todos los archivos (*.*)|*.*",
                Title = "Importar itemizado desde Excel"
            };
            if (dlg.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return;

            var table = ReadFirstXlsxSheet(dlg.FileName);
            var result = _importarItemizadoUseCase.Execute(table);
            if (!string.IsNullOrWhiteSpace(result.Error))
            {
                ShowToast("Importar itemizado", result.Error, ToastKind.Warning, 7000);
                return;
            }

            if (Itemizado.Count > 0)
            {
                var resp = MessageBox.Show(
                    $"Esto reemplazara el itemizado actual ({Itemizado.Count:N0} filas) y borrara la cubicacion asociada.\n\n¿Continuar?",
                    "Importar itemizado",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (resp != DialogResult.Yes) return;
            }

            PushUndoPoint("Importar itemizado desde Excel");
            Itemizado.Clear();
            Cubicacion.Clear();
            qtyHeadersByItem.Clear();
            Itemizado.AddRange(result.Rows);
            MarkProjectDirty("itemizado", "cubicacion", "qty_headers");
            LoadItemizadoGrid();
            ApplyPendingSelection();

            int partidas = result.Rows.Count(r => !r.EsTitulo);
            int titulos = result.Rows.Count(r => r.EsTitulo);
            string detail = titulos > 0
                ? $"{partidas:N0} partidas · {titulos:N0} titulos"
                : $"{partidas:N0} partidas";
            _deps.Host.SetStatus($"Itemizado importado: {detail}.");
            ShowToast("Itemizado importado", detail, ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importar itemizado desde Excel", showUser: true);
        }
    }

    private static List<List<string>> ReadFirstXlsxSheet(string fileName)
    {
        using var workbook = new ClosedXML.Excel.XLWorkbook(fileName);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new InvalidOperationException("No se encontro ninguna hoja en el Excel.");
        var range = worksheet.RangeUsed();
        if (range == null)
            return new List<List<string>>();

        var rows = new List<List<string>>();
        foreach (var rangeRow in range.RowsUsed())
        {
            var values = new List<string>();
            foreach (var cell in rangeRow.Cells(1, range.ColumnCount()))
                values.Add(cell.GetFormattedString().Trim());
            rows.Add(values);
        }

        return rows;
    }

    private void LoadItemizadoGrid()
    {
        if (!IsItemizadoGridReady()) return;

        gridItemizado.Columns.Clear();
        gridItemizado.Rows.Clear();
        gridItemizado.Columns.Add("Id", "ID");
        gridItemizado.Columns.Add("Item", "Item");
        gridItemizado.Columns.Add("Descripcion", "Descripción");
        gridItemizado.Columns.Add("Unidad", "Ud.");
        gridItemizado.Columns.Add("Estado", "Estado");
        var cubicarColumn = new DataGridViewButtonColumn
        {
            Name = "Cubicar",
            HeaderText = "Acción",
            Text = "Cubicar",
            UseColumnTextForButtonValue = true,
            FlatStyle = FlatStyle.Flat
        };
        gridItemizado.Columns.Add(cubicarColumn);
        gridItemizado.Columns["Estado"].ReadOnly = true;
        gridItemizado.Columns["Estado"].ToolTipText = "Estado de completitud: correcto, en proceso, incompleto o vacio";
        gridItemizado.Columns["Estado"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        gridItemizado.Columns["Estado"].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        gridItemizado.Columns["Cubicar"].ReadOnly = true;
        gridItemizado.Columns["Cubicar"].ToolTipText = "Ir directo a Cubicación para esta partida";

        ProfessionalUiStyles.ApplyTableGrid(gridItemizado);
        ApplyFixedItemizadoGridLayout();

        var completion = cubicacionPresenter.GetCompletion(Itemizado, Cubicacion);

        foreach (var x in Itemizado)
        {
            var state = completion.GetState(x.Id);
            var detail = completion.GetDetail(x.Id);
            int r = gridItemizado.Rows.Add(x.Id, x.Item, x.Descripcion, x.Unidad, FormatCompletionBadge(state, detail, x.EsTitulo), x.EsTitulo ? "" : "Cubicar");
            gridItemizado.Rows[r].Cells["Estado"].ToolTipText = FormatCompletionTooltip(state, detail, x.EsTitulo);
            if (x.EsTitulo) MarkTitleRow(gridItemizado.Rows[r]);
            ApplyPartidaStatusCellStyle(gridItemizado.Rows[r].Cells["Estado"], state);
        }

        UpdateGridEmptyState(
            gridItemizado,
            "ItemizadoPrincipal",
            "Sin itemizado cargado",
            "Importa o crea partidas para comenzar a preparar la cubicacion.",
            "Importar",
            ImportItemizadoFromExcel);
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

        for (int r = 0; r < gridItemizado.Rows.Count; r++)
        {
            if (gridItemizado.Rows[r].IsNewRow) continue;

            string id = Convert.ToString(gridItemizado.Rows[r].Cells["Id"].Value) ?? "";
            string itemCode = Convert.ToString(gridItemizado.Rows[r].Cells["Item"].Value) ?? "";
            string desc = Convert.ToString(gridItemizado.Rows[r].Cells["Descripcion"].Value) ?? "";
            string unidad = Convert.ToString(gridItemizado.Rows[r].Cells["Unidad"].Value) ?? "GL";
            decimal cant = r < Itemizado.Count ? Itemizado[r].Cantidad : 1m;

            if (string.IsNullOrWhiteSpace(desc) && string.IsNullOrWhiteSpace(itemCode))
                continue;

            if (r >= Itemizado.Count)
            {
                bool esTitulo = !string.IsNullOrWhiteSpace(itemCode) && !itemCode.Contains(".");
                string safeId = string.IsNullOrWhiteSpace(id)
                    ? (esTitulo ? itemCode.Replace(",", ".") : $"0.0.{r + 1:00000}")
                    : id;

                Itemizado.Add(new ItemizadoRow { Id = safeId, EsTitulo = esTitulo });
            }

            Itemizado[r].Id = string.IsNullOrWhiteSpace(id) ? Itemizado[r].Id : id;
            Itemizado[r].Item = itemCode.Trim();
            Itemizado[r].Descripcion = desc.Trim();
            Itemizado[r].Unidad = string.IsNullOrWhiteSpace(unidad) ? "GL" : unidad.Trim();
            Itemizado[r].Cantidad = cant;
        }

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

            var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            if (item == null || item.EsTitulo)
            {
                ShowToast("Itemizado", "Selecciona una partida, no un título, para cubicar.", ToastKind.Warning);
                return;
            }

            Navigate("Cubicacion");
            ShowToast("Partida abierta", $"Cubicación del ítem {item.Item}: {ShortLabel(item.Descripcion, 56)}", ToastKind.Success, 2600);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Ir de Itemizado a Cubicación", showUser: true);
        }
    }

    private void AddItemizadoBelow(string desc, string unidad)
    {
        SaveItemizadoFromGrid();
        var result = services.Itemizado.AddBelow(Itemizado, SelectedRow(gridItemizado), desc, unidad);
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
        var result = services.Itemizado.AddTitle(Itemizado);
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
        var result = services.Itemizado.Move(Itemizado, SelectedRow(gridItemizado), dir);
        if (result.SelectedIndex < 0 || result.SelectedIndex >= Itemizado.Count) return;

        LoadItemizadoGrid();
        gridItemizado.CurrentCell = gridItemizado.Rows[result.SelectedIndex].Cells["Descripcion"];
        gridItemizado.Rows[result.SelectedIndex].Selected = true;
    }

    private void DeleteItemizado()
    {
        int row = SelectedRow(gridItemizado);
        if (row < 0 || row >= Itemizado.Count) return;
        var x = Itemizado[row];
        if (MessageBox.Show($"¿Eliminar?\n\n{x.Descripcion}", "Eliminar partida", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        var result = services.Itemizado.DeleteAt(Itemizado, Cubicacion, qtyHeadersByItem, row);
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
        if (Itemizado.Count == 0) return;

        if (MessageBox.Show(
                "¿Vaciar todo el itemizado?\n\nEsto también eliminará la cubicación asociada.",
                "Vaciar itemizado",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        services.Itemizado.Clear(Itemizado, Cubicacion, qtyHeadersByItem);
        MarkProjectDirty("itemizado", "cubicacion", "qty_headers");
        LoadItemizadoGrid();
        _deps.Host.SetStatus("Itemizado vaciado.");
    }

    private void GridItemizado_MouseDownForDragDrop(object? sender, MouseEventArgs e)
    {
        itemizadoDragRowIndex = gridItemizado.HitTest(e.X, e.Y).RowIndex;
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
        if (to < 0) to = Itemizado.Count - 1;
        if (from == to) return;

        PushUndoPoint("Reordenar itemizado con drag-and-drop");
        SaveItemizadoFromGrid();
        var result = services.Itemizado.MoveTo(Itemizado, from, to);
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

            var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
            var rows = Cubicacion.Where(x => string.Equals(x.ItemId, id, StringComparison.OrdinalIgnoreCase)).ToList();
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
        row.DefaultCellStyle.BackColor = Color.FromArgb(232, 241, 255);
        row.DefaultCellStyle.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
    }

    private static void ApplyPartidaStatusCellStyle(DataGridViewCell cell, PartidaCompletionState state)
    {
        cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        cell.Style.Font = AppTheme.Fonts.Micro(System.Drawing.FontStyle.Bold);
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

    private static string FormatCompletionBadge(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup)
    {
        string icon = isGroup ? "▣" : "●";
        if (state == PartidaCompletionState.Empty && detail.TotalPartidas > 0)
            return $"{icon} {detail.CompletedPct:F0}%";
        return state switch
        {
            PartidaCompletionState.Completed => $"{icon} {detail.CompletedPct:F0}%",
            PartidaCompletionState.Incomplete => $"{icon} {detail.CompletedPct:F0}%",
            _ => $"{icon} —"
        };
    }

    private static string FormatCompletionTooltip(PartidaCompletionState state, PartidaCompletionDetail detail, bool isGroup)
    {
        string prefix = isGroup ? "Sección" : "Partida";
        return state switch
        {
            PartidaCompletionState.Completed => $"{prefix} completa ({detail.CompletedPartidas}/{detail.TotalPartidas} materiales cubicados).",
            PartidaCompletionState.Incomplete => $"{prefix} incompleta ({detail.CompletedPartidas}/{detail.TotalPartidas} materiales cubicados).",
            _ => $"{prefix} sin cubicación todavía."
        };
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
            using var shadow = new SolidBrush(Color.FromArgb(8, 0, 0, 0));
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
        bool isGhost = bg.R > 245 && bg.G > 245 && bg.B > 245;
        Color hover = isGhost
            ? (fg.ToArgb() == AppTheme.Red.ToArgb() ? Color.FromArgb(255, 245, 245) : Color.FromArgb(239, 246, 255))
            : Color.FromArgb(Math.Max(0, bg.R - 20), Math.Max(0, bg.G - 20), Math.Max(0, bg.B - 20));
        Color pressed = isGhost ? Color.FromArgb(225, 232, 240)
            : Color.FromArgb(Math.Max(0, bg.R - 40), Math.Max(0, bg.G - 40), Math.Max(0, bg.B - 40));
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
            BackgroundColor = Color.White,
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
            BackColor = Color.White,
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
                ForeColor = Color.White,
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

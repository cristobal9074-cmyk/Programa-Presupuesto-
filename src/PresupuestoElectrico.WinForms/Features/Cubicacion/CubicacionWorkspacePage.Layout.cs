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
    // Hist.: rediseño profesional de Cubicación.
    // - Una sola grilla con columnas congeladas (antes 3 grillas sincronizadas).
    // - Header compacto de una línea (antes 112px en dos filas).
    // - Toolbar agrupada con deshacer/rehacer y menú overflow.
    // - Fila de totales fija bajo la grilla.
    // - Footer con contador de filas y KPIs Mat/M.O./Total.
    private Panel? cubicacionTotalsPanel;
    private decimal[] cubicacionZoneTotals = Array.Empty<decimal>();
    private decimal cubicacionCantidadTotal;
    private decimal cubicacionMatTotal;
    private decimal cubicacionMoTotal;
    private decimal cubicacionTotalTotal;

    private void ShowCubicacion()
    {
        var mainLayout = BuildCubicacionRootLayout();
        workspace.Controls.Add(mainLayout);
        var left = BuildLeftPartidasPanel();
        mainLayout.Controls.Add(left, 0, 0);
        var center = BuildRightDetailPanel();
        mainLayout.Controls.Add(center, 1, 0);
        mainLayout.Controls.Add(BuildMaterialInfoPanel(), 2, 0);
        InitialPartidasLoad();

        gridFixed.SelectionChanged += (_, _) => UpdateMaterialInfoPanel();
    }

    private TableLayoutPanel BuildCubicacionRootLayout()
    {
        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(AppTheme.SpaceSM, AppTheme.SpaceSM, AppTheme.SpaceMD, AppTheme.SpaceSM)
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, _cubicacionLeftPanelWidth));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 256));
        cubicacionRootLayout = mainLayout;
        return mainLayout;
    }

    private Panel BuildLeftPartidasPanel()
    {
        var left = CleanCard("Partidas", $"{ProjectTitle()} / Cubicacion");
        left.Margin = AppTheme.Pad(0, 0, 8, 0);
        left.Padding = AppTheme.Pad(8, 54, 8, 10);
        cubicacionLeftCard = left;

        var leftLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        left.Controls.Add(leftLayout);
        leftLayout.BringToFront();

        var searchRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 8)
        };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        leftLayout.Controls.Add(searchRow, 0, 0);

        var search = new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "Buscar partida...",
            BorderStyle = BorderStyle.None,
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.BodySmall(),
            Margin = AppTheme.Pad(0, 0, 8, 0)
        };
        txtCubicacionSearch = search;
        search.TextChanged += (_, _) => LoadPartidasCubicacionGrid(search.Text);
        searchRow.Controls.Add(search, 0, 0);

        var itemDrop = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Margin = AppTheme.Pad(4, 0, 0, 0)
        };

        itemDrop.Items.Add("Todos");
        foreach (var it in Itemizado.Select(x => x.Item).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct())
            itemDrop.Items.Add(it);

        itemDrop.SelectedIndex = 0;
        itemDrop.SelectedIndexChanged += (_, _) =>
        {
            partidasItemFilter = itemDrop.SelectedIndex <= 0 ? "" : Convert.ToString(itemDrop.SelectedItem) ?? "";
            LoadPartidasCubicacionGrid(search.Text);
        };

        searchRow.Controls.Add(itemDrop, 1, 0);
        // Filtros rápidos eliminados — el árbol colapsable + búsqueda de texto reemplazan ese flujo.

        gridPartidas = MakeGrid();
        gridPartidas.Dock = DockStyle.Fill;
        gridPartidas.ReadOnly = true;
        gridPartidas.ScrollBars = ScrollBars.Vertical;
        gridPartidas.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        gridPartidas.BorderStyle = BorderStyle.None;
        gridPartidas.CellBorderStyle = DataGridViewCellBorderStyle.None;
        gridPartidas.ColumnHeadersVisible = false;
        gridPartidas.Font = AppTheme.Fonts.Caption(FontStyle.Regular);
        gridPartidas.DefaultCellStyle.Font = AppTheme.Fonts.Caption(FontStyle.Regular);
        gridPartidas.AlternatingRowsDefaultCellStyle.Font = AppTheme.Fonts.Caption(FontStyle.Regular);
        gridPartidas.SelectionChanged += (_, _) => SelectPartida();
        gridPartidas.CellClick += (_, e) => ToggleTitleCollapse(e.RowIndex);
        gridPartidas.CellPainting += OnPartidasCellPainting;
        gridPartidas.SizeChanged += (_, _) =>
        {
            if (gridPartidas.Columns.Contains("Descripcion"))
                AdjustPartidasColumnWidths();
        };
        leftLayout.Controls.Add(gridPartidas, 0, 2);
        ConfigurePartidasColumns();

        lblCubicacionLeftProgress = new Label
        {
            Text = "0/0 partidas",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        leftLayout.Controls.Add(lblCubicacionLeftProgress, 0, 3);

        return left;
    }

    private Panel BuildRightDetailPanel()
    {
        var right = CleanCard("Detalle de partida", "Materiales, zonas y costos de la partida seleccionada");
        right.Margin = AppTheme.Pad(0, 0, 0, 0);
        right.Padding = AppTheme.Pad(12, 54, 12, 8);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));  // header
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // toolbar
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));  // barra de fórmulas
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // grilla
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));   // panel medicion (oculto)
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));  // footer
        cubicacionDetailLayout = layout;
        right.Controls.Add(layout);
        layout.BringToFront();

        layout.Controls.Add(BuildDetailHeaderRow(), 0, 0);
        layout.Controls.Add(BuildDetailToolbar(), 0, 1);
        layout.Controls.Add(BuildCubicacionFormulaBar(), 0, 2);

        // Grilla unificada: identidad congelada, zonas y costos.
        // Los botones de paginacion legacy ya no existen: el modo virtual muestra todo con scroll.
        gridFixed = MakeCubicacionGrid();
        gridFixed.Dock = DockStyle.Fill;
        gridFixed.ScrollBars = ScrollBars.Both;
        gridFixed.Margin = AppTheme.Pad(0);
        ProfessionalUiStyles.ApplyExcelGrid(gridFixed);

        // Hist. PERF: con EditOnEnter, CADA clic en una celda dispara CellBeginEdit.
        // Antes aquí se creaba un punto de deshacer (serialización JSON completa del
        // proyecto), congelando la UI en cada clic y tragándose las primeras teclas.
        // Ahora solo se recuerda el valor original (barato); el punto de deshacer se
        // crea en CellEndEdit ÚNICAMENTE si el valor cambió, ANTES de escribir el
        // cambio al modelo (el modelo aún tiene el estado previo, así Ctrl+Z restaura igual).
        gridFixed.CellBeginEdit += (_, e) =>
        {
            if (e.ColumnIndex < 0 || e.ColumnIndex >= gridFixed.Columns.Count || e.RowIndex < 0) return;
            if (IsQtyGridColumn(e.ColumnIndex))
                editingQtyRow = e.RowIndex;
            else
                editingFixedRow = e.RowIndex;
            cubicacionEditOriginalValue = Convert.ToString(gridFixed.Rows[e.RowIndex].Cells[e.ColumnIndex].Value) ?? "";
        };

        gridFixed.CellEndEdit += (_, e) =>
        {
            if (e.ColumnIndex < 0 || e.ColumnIndex >= gridFixed.Columns.Count) return;
            bool qtyCell = IsQtyGridColumn(e.ColumnIndex);
            int r = qtyCell
                ? (editingQtyRow >= 0 ? editingQtyRow : e.RowIndex)
                : (editingFixedRow >= 0 ? editingFixedRow : e.RowIndex);
            if (qtyCell) editingQtyRow = -1; else editingFixedRow = -1;

            string newValue = Convert.ToString(gridFixed.Rows[r].Cells[e.ColumnIndex].Value) ?? "";

            // Sin cambios → no guardar, no recalcular, no crear punto de deshacer.
            // Esto hace que hacer clic y moverse por la grilla sea instantáneo.
            if (string.Equals(newValue, cubicacionEditOriginalValue, StringComparison.Ordinal))
            {
                cubicacionEditOriginalValue = "";
                return;
            }
            cubicacionEditOriginalValue = "";

            PushUndoPoint(qtyCell ? "Editar cantidad de cubicación" : "Editar cubicación",
                captureUiState: false, markDirty: false);

            if (gridFixed.Columns[e.ColumnIndex].Name == "Codigo")
            {
                string value = Convert.ToString(gridFixed.Rows[r].Cells["Codigo"].Value) ?? "";
                gridFixed.Rows[r].Cells["Codigo"].Value = value.Trim();
            }

            SaveSingleCubicacionVisualRow(r);
            ApplyCubicacionZoneVisibility();
            UpdateCubicacionFormulaBar();
        };

        // Edición de etiquetas de plano/zona: doble clic sobre el encabezado de la columna.
        gridFixed.ColumnHeaderMouseDoubleClick += (_, e) =>
        {
            if (e.ColumnIndex >= 0 && e.ColumnIndex < gridFixed.Columns.Count && IsQtyGridColumn(e.ColumnIndex))
                ShowZoneHeaderEditDialog(QtyOffsetFromGlobal(e.ColumnIndex));
        };

        gridFixed.Scroll += (_, e) =>
        {
            if (e.ScrollOrientation == ScrollOrientation.HorizontalScroll && cubicacionTotalsPanel != null && !cubicacionTotalsPanel.IsDisposed)
                cubicacionTotalsPanel.Invalidate();
        };
        gridFixed.ColumnWidthChanged += (_, _) =>
        {
            if (cubicacionTotalsPanel != null && !cubicacionTotalsPanel.IsDisposed)
                cubicacionTotalsPanel.Invalidate();
        };
        gridFixed.CellEnter += (_, _) => UpdateCubicacionFormulaBar();
        gridFixed.SelectionChanged += (_, _) => UpdateCubicacionFormulaBar();
        gridFixed.CellFormatting += CubicacionQoL_CellFormatting;
        gridFixed.CellToolTipTextNeeded += CubicacionQoL_CellToolTipTextNeeded;

        layout.Controls.Add(gridFixed, 0, 3);
        InstallCubicacionCommentHandlers();

        // Hist.: fila de totales (sumas por zona) eliminada a pedido del usuario.
        // Los totales de dinero siguen en el footer (Mat. / M.O. / Total partida).
        cubicacionTotalsPanel = null;

        layout.Controls.Add(BuildDetailFooter(), 0, 5);

        return right;
    }

    private TableLayoutPanel BuildDetailHeaderRow()
    {
        // Header compacto: partida, contexto y progreso en una sola linea.
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0, 0, 0, 4),
            Padding = AppTheme.Pad(0)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, header.Width - 1, header.Height - 1);
        };

        lblSelectedPartida = new Label
        {
            Text = "Sin partida seleccionada",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(14, 0, 8, 0),
            AutoEllipsis = true
        };
        header.Controls.Add(lblSelectedPartida, 0, 0);

        lblSuggestion = new Label
        {
            Text = "ML / Cant. disenador: - / Plantilla: -",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Blue,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(4, 0, 8, 0),
            AutoEllipsis = true
        };
        header.Controls.Add(lblSuggestion, 1, 0);

        lblCubicacionProgress = new Label
        {
            Text = "0/0 partidas",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleRight,
            Padding = AppTheme.Pad(4, 0, 8, 0),
            AutoEllipsis = true
        };
        header.Controls.Add(lblCubicacionProgress, 2, 0);

        var navFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(4, 8, 4, 8)
        };

        btnPrevPartida = new Button
        {
            Text = "◄",
            Width = 28,
            Dock = DockStyle.None,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.Navy,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 2, 0),
            TabStop = false
        };
        btnPrevPartida.FlatAppearance.BorderColor = AppTheme.Border;
        btnPrevPartida.FlatAppearance.MouseOverBackColor = AppTheme.LightBlue;
        btnPrevPartida.Click += (_, _) => NavigateCubicacionItem(-1);

        btnNextPartida = new Button
        {
            Text = "►",
            Width = 28,
            Dock = DockStyle.None,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.Navy,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(2, 0, 0, 0),
            TabStop = false
        };
        btnNextPartida.FlatAppearance.BorderColor = AppTheme.Border;
        btnNextPartida.FlatAppearance.MouseOverBackColor = AppTheme.LightBlue;
        btnNextPartida.Click += (_, _) => NavigateCubicacionItem(1);

        navFlow.Controls.Add(btnPrevPartida);
        navFlow.Controls.Add(btnNextPartida);
        header.Controls.Add(navFlow, 3, 0);

        return header;
    }

    private TableLayoutPanel BuildDetailToolbar()
    {
        // Toolbar compacta: acciones frecuentes visibles y secundarias en el menu.
        var actions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 4),
            Padding = AppTheme.Pad(0)
        };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // botones de acción
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // observación de la partida
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70)); // menú "Mas"

        var actionsFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0, 6, 0, 6)
        };

        var add = ActionButton("+ Material", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var apply = ActionButton("Plantilla", AppTheme.Panel, AppTheme.Navy, 88);
        var conjunto = ActionButton("Conjunto", AppTheme.Panel, AppTheme.Navy, 88);
        var dup = ActionButton("Duplicar", AppTheme.Panel, AppTheme.Navy, 88);
        var dupOnly = ActionButton("Solo material", AppTheme.Panel, AppTheme.Navy, 108);
        var repeat = ActionButton("Repetir", AppTheme.Panel, AppTheme.Navy, 82);
        var del = ActionButton("Eliminar", AppTheme.Panel, AppTheme.Red, 88);
        var undoBtn = ActionButton("↩", AppTheme.Panel, AppTheme.Navy, 42);
        var redoBtn = ActionButton("↪", AppTheme.Panel, AppTheme.Navy, 42);
        var variables = ActionButton("Variables", AppTheme.Panel, AppTheme.Navy, 92);
        btnCubicacionFocusMode = ActionButton("Foco", AppTheme.Panel, AppTheme.Navy, 72);
        btnCubicacionZonesMode = ActionButton("Vista zonas", AppTheme.Panel, AppTheme.Navy, 104);
        var goZone = ActionButton("Ir zona", AppTheme.Panel, AppTheme.Navy, 78);
        var btnZonasProyecto = ActionButton("⊞ Zonas", AppTheme.Panel, AppTheme.Navy, 88);
        var btnMatrizZonas = ActionButton("Matriz", AppTheme.Panel, AppTheme.Navy, 74);

        add.Click += (_, _) => { PushUndoPoint("Agregar material a cubicación"); AddEmptyMaterialToCurrent(); };
        apply.Click += (_, _) => ShowApplyTemplateDialog();
        conjunto.Click += (_, _) => ShowConjuntoBulkApplyDialog();
        dup.Click += (_, _) => { PushUndoPoint("Duplicar fila de cubicación"); DuplicateCurrentMaterial(); };
        dupOnly.Click += (_, _) => { PushUndoPoint("Duplicar solo material"); DuplicateCurrentMaterialOnly(); };
        repeat.Click += (_, _) => { PushUndoPoint("Repetir último material"); RepeatLastMaterial(); };
        del.Click += (_, _) => { PushUndoPoint("Eliminar material de cubicación"); DeleteCurrentMaterial(); };
        undoBtn.Click += (_, _) => UndoLastAction();
        redoBtn.Click += (_, _) => RedoLastAction();
        variables.Click += (_, _) => ShowQuantityVariablesDialog();
        btnCubicacionFocusMode.Click += (_, _) => ToggleCubicacionFocusMode();
        btnCubicacionZonesMode.Click += (_, _) => ToggleCubicacionZonesMode();
        goZone.Click += (_, _) => GoToCubicacionZoneDialog();
        btnZonasProyecto.Click += (_, _) => ShowZonasProyectoDialog();
        btnMatrizZonas.Click += (_, _) => ShowMatrizZonasDialog();

        SetCubicacionShortcutTooltips(add, apply, dup, dupOnly, repeat, del, variables, btnCubicacionFocusMode, btnCubicacionZonesMode, goZone);
        SetContextualToolTip(undoBtn, "Deshacer (Ctrl+Z)");
        SetContextualToolTip(redoBtn, "Rehacer (Ctrl+Y)");
        SetContextualToolTip(btnZonasProyecto, "Configurar las zonas del proyecto (se aplican a todas las partidas)");
        SetContextualToolTip(btnMatrizZonas, "Vista cruzada Partidas × Zonas — ver costo por zona de un vistazo");

        actionsFlow.Controls.Add(add);
        actionsFlow.Controls.Add(CubicacionToolbarSeparator());
        actionsFlow.Controls.Add(conjunto);
        actionsFlow.Controls.Add(dup);
        actionsFlow.Controls.Add(del);
        actionsFlow.Controls.Add(CubicacionToolbarSeparator());
        actionsFlow.Controls.Add(undoBtn);
        actionsFlow.Controls.Add(redoBtn);
        actions.Controls.Add(actionsFlow, 0, 0);

        // Hist.: en lugar del botón "Buscar", un campo editable de OBSERVACIÓN de la partida.
        // Se guarda en el ítem del itemizado y aparece en la columna OBSERVACIONES de Exportar.
        txtCubicacionObservacion = new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = "Observación de la partida (se exporta en OBSERVACIONES)…",
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(),
            Margin = AppTheme.Pad(6, 8, 6, 8)
        };
        SetContextualToolTip(txtCubicacionObservacion, "Observación de esta partida. Se guarda con el proyecto y aparece en la hoja de resumen de Exportar.");
        txtCubicacionObservacion.LostFocus += (_, _) => SaveCurrentPartidaObservacion();
        txtCubicacionObservacion.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                SaveCurrentPartidaObservacion();
                e.SuppressKeyPress = true;
            }
        };
        actions.Controls.Add(txtCubicacionObservacion, 1, 0);

        // Menu overflow: acciones secundarias que antes saturaban la barra.
        var overflow = ActionButton("···", AppTheme.Panel, AppTheme.Navy, 46);
        SetContextualToolTip(overflow, "Plantilla, Zonas, Matriz, Repetir, Modo foco, Copiar zona…");
        var overflowMenu = new ContextMenuStrip { Font = AppTheme.Fonts.Body() };
        overflowMenu.Items.Add("Aplicar plantilla", null, (_, _) => ShowApplyTemplateDialog());
        overflowMenu.Items.Add("⊞ Zonas del proyecto", null, (_, _) => ShowZonasProyectoDialog());
        overflowMenu.Items.Add("Matriz de zonas", null, (_, _) => ShowMatrizZonasDialog());
        overflowMenu.Items.Add(new ToolStripSeparator());
        overflowMenu.Items.Add("Circuitos", null, (_, _) => _deps.Navigation.Navigate(NavigationPage.CubicacionSC));
        overflowMenu.Items.Add(new ToolStripSeparator());
        overflowMenu.Items.Add("Repetir ultimo material", null, (_, _) => { PushUndoPoint("Repetir ultimo material"); RepeatLastMaterial(); });
        overflowMenu.Items.Add("Modo foco", null, (_, _) => ToggleCubicacionFocusMode());
        overflowMenu.Items.Add("Modo zonas", null, (_, _) => ToggleCubicacionZonesMode());
        overflowMenu.Items.Add(new ToolStripSeparator());
        overflowMenu.Items.Add("Copiar partida a otra", null, (_, _) => ShowCloneCubicacionDialog());
        overflowMenu.Items.Add("Copiar zona a otra partida", null, (_, _) => ShowCopyQtyZoneDialog());
        overflowMenu.Items.Add(new ToolStripSeparator());
        overflowMenu.Items.Add("Crear zonas por pisos", null, (_, _) => ShowBulkZoneNamesDialog());
        overflowMenu.Items.Add(new ToolStripSeparator());
        overflowMenu.Items.Add("Libro de medición", null, (_, _) =>
        {
            if (string.IsNullOrEmpty(currentItemId)) return;
            if (cubicacionMedicionPanel?.Visible == true && medicionItemId == currentItemId)
            { HideMedicionPanel(); }
            else
                ShowMedicionPanel(currentItemId);
        });
        overflow.Click += (_, _) => overflowMenu.Show(overflow, new Point(0, overflow.Height));
        overflow.Margin = AppTheme.Pad(0, 6, 0, 6);
        actions.Controls.Add(overflow, 2, 0);

        return actions;
    }

    private TableLayoutPanel BuildDetailFooter()
    {
        // Footer: contador de filas, atajos y KPIs.
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = AppTheme.PanelSoft,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));

        lblCubicacionPageInfo = new Label
        {
            Dock = DockStyle.Fill,
            Text = "0 filas",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(10, 0, 0, 0),
            AutoEllipsis = true
        };
        footer.Controls.Add(lblCubicacionPageInfo, 0, 0);

        var shortcutHint = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Ctrl+D duplica fila / Alt+Abajo-Arriba cambia partida / doble clic en zona para renombrar",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        SetCubicacionShortcutTooltips(shortcutHint);
        footer.Controls.Add(shortcutHint, 1, 0);

        lblKpiMat = FooterKpiLabel("Mat.");
        lblKpiMo = FooterKpiLabel("M.O.");
        lblKpiTotal = FooterKpiLabel("Total partida", emphasized: true);
        footer.Controls.Add(lblKpiMat, 2, 0);
        footer.Controls.Add(lblKpiMo, 3, 0);
        footer.Controls.Add(lblKpiTotal, 4, 0);

        return footer;
    }

    private void InitialPartidasLoad()
    {
        BuildMedicionPanel(cubicacionDetailLayout!);
        WireMedicionF4Key();

        LoadPartidasCubicacionGrid();
        var proyectoVm = services.ProyectoViewModel.Build(
            ProjectTitle(), currentClientName, currentLocation, UserDisplayName(), UserRole(),
            ProjectCurrencyLabel(), currentBudgetStatus, projectCreatedAt, projectModifiedAt,
            valorUfClp, tipoCambioUsdClp, gastosGeneralesPct, utilidadPct, metrosCuadrados,
            Itemizado, Materiales, Cubicacion);
        lblCubicacionLeftProgress.Text = $"0/{proyectoVm.Partidas:N0} partidas";

        int firstSub = 0;
        int requestedRow = -1;
        for (int i = 0; i < gridPartidas.Rows.Count; i++)
        {
            var id = Convert.ToString(gridPartidas.Rows[i].Cells["Id"].Value) ?? "";
            if (requestedRow < 0 && !string.IsNullOrWhiteSpace(currentItemId) && string.Equals(id, currentItemId, StringComparison.OrdinalIgnoreCase))
                requestedRow = i;
            if (id.Split('.').Length > 2 && firstSub == 0) firstSub = i;
        }

        if (gridPartidas.Rows.Count > 0)
        {
            int targetRow = requestedRow >= 0 ? requestedRow : firstSub;
            gridPartidas.CurrentCell = gridPartidas.Rows[targetRow].Cells["Descripcion"];
            gridPartidas.Rows[targetRow].Selected = true;
            try { gridPartidas.FirstDisplayedScrollingRowIndex = Math.Max(0, targetRow - 2); } catch { }
            SelectPartida();
        }
        else
        {
            currentItemId = "";
            UpdateHeaderBreadcrumbText();
            UpdateGridEmptyState(
                gridFixed,
                "CubicacionDetalle",
                "",
                "",
                "",
                null,
                forceVisible: false);
        }
    }


    private Control CubicacionToolbarSeparator()
    {
        var sep = new Panel
        {
            Width = 9,
            Height = AppTheme.Metrics.ButtonHeight,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(2, 4, 2, 4)
        };
        sep.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderSoft);
            int x = sep.Width / 2;
            e.Graphics.DrawLine(pen, x, 4, x, sep.Height - 4);
        };
        return sep;
    }


    private Label FooterKpiLabel(string title, bool emphasized = false)
    {
        var label = new Label
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(4, 6, 4, 6),
            BackColor = emphasized ? AppTheme.Navy : AppTheme.PanelSoft,
            ForeColor = emphasized ? AppTheme.OnPrimary : AppTheme.Navy,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            Text = $"{title} {FormatMoneyFromUf(0)}",
            BorderStyle = BorderStyle.None,
            Cursor = Cursors.Help,
            AutoEllipsis = true
        };

        if (emphasized)
        {
            label.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = AppTheme.RoundedRect(new Rectangle(0, 0, Math.Max(0, label.Width - 1), Math.Max(0, label.Height - 1)), AppTheme.Radius.Sm);
                using var pen = new Pen(AppTheme.WithAlpha(AppTheme.SidebarAccent, 72));
                e.Graphics.DrawPath(pen, path);
            };
        }

        SetContextualToolTip(label, CubicacionKpiHelpText(title));
        return label;
    }


    private void PaintCubicacionTotalsRow(Graphics g)
    {
        if (cubicacionTotalsPanel == null || gridFixed == null || gridFixed.IsDisposed) return;
        if (gridFixed.Columns.Count == 0) return;

        g.SmoothingMode = SmoothingMode.None;
        using var topPen = new Pen(AppTheme.Border);
        g.DrawLine(topPen, 0, 0, cubicacionTotalsPanel.Width, 0);

        var font = AppTheme.Fonts.Caption(FontStyle.Bold);
        var numberFont = AppTheme.Fonts.Monospace(AppTheme.FontTable, FontStyle.Bold);
        int panelH = cubicacionTotalsPanel.Height;

        foreach (DataGridViewColumn column in gridFixed.Columns)
        {
            Rectangle rect;
            try { rect = gridFixed.GetColumnDisplayRectangle(column.Index, false); }
            catch { continue; }
            if (rect.Width <= 0) continue;

            var cellRect = new Rectangle(rect.X, 0, rect.Width, panelH);
            string text = "";
            bool rightAlign = true;

            switch (column.Name)
            {
                case "Codigo":
                    text = "Totales";
                    rightAlign = false;
                    break;
                case "Descripcion":
                    text = "partida";
                    rightAlign = false;
                    break;
                case "Cantidad":
                    text = cubicacionCantidadTotal != 0m ? FormatQty(cubicacionCantidadTotal) : "";
                    break;
                case "Mat":
                    text = ConvertUfToProjectCurrency(cubicacionMatTotal).ToString(ProjectCurrencyNumberFormat());
                    break;
                case "Mo":
                    text = ConvertUfToProjectCurrency(cubicacionMoTotal).ToString(ProjectCurrencyNumberFormat());
                    break;
                case "Total":
                    text = ConvertUfToProjectCurrency(cubicacionTotalTotal).ToString(ProjectCurrencyNumberFormat());
                    break;
                default:
                    if (IsQtyGridColumn(column.Index))
                    {
                        int offset = QtyOffsetFromGlobal(column.Index);
                        decimal value = offset >= 0 && offset < cubicacionZoneTotals.Length ? cubicacionZoneTotals[offset] : 0m;
                        text = value != 0m ? FormatQty(value) : "";
                    }
                    break;
            }

            if (string.IsNullOrEmpty(text)) continue;

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                        (rightAlign ? TextFormatFlags.Right : TextFormatFlags.Left);
            var padded = Rectangle.Inflate(cellRect, -6, 0);
            TextRenderer.DrawText(g, text, column.Name == "Codigo" || column.Name == "Descripcion" ? font : numberFont, padded, AppTheme.Navy, flags);
        }
    }


    private void UpdateCubicacionTotals()
    {
        try
        {
            var rows = services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId, onlyWithCode: true);

            var zoneTotals = new decimal[QtyColumnCount];
            decimal cantidadTotal = 0m;

            foreach (var row in rows)
            {
                cantidadTotal += row.Cantidad;
                var expressions = NormalizeQtyExpressions(row.QtyExpressions);
                if (!expressions.Any(x => !string.IsNullOrWhiteSpace(x))) continue;

                var variables = BuildQuantityFormulaVariables(row.ItemId);
                for (int i = 0; i < expressions.Length && i < QtyColumnCount; i++)
                {
                    if (string.IsNullOrWhiteSpace(expressions[i])) continue;
                    var result = EvaluateQuantityFormulaSafe(expressions[i], variables, "Total por zona de cubicación");
                    if (result.Success) zoneTotals[i] += result.Value;
                }
            }

            var totals = services.BudgetCalculation.GetDirectCostTotals(rows);

            cubicacionZoneTotals = zoneTotals;
            cubicacionCantidadTotal = cantidadTotal;
            cubicacionMatTotal = totals.Material;
            cubicacionMoTotal = totals.ManoObra;
            cubicacionTotalTotal = totals.Total;

            if (cubicacionTotalsPanel != null && !cubicacionTotalsPanel.IsDisposed)
                cubicacionTotalsPanel.Invalidate();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Calcular totales de cubicación", showUser: false);
        }
    }


    private void ShowZoneHeaderEditDialog(int zoneOffset)
    {
        if (zoneOffset < 0 || zoneOffset >= QtyColumnCount) return;

        string currentLabel = "";
        var headers = GetQtyHeadersForCurrentItem();
        if (zoneOffset < headers.Length) currentLabel = headers[zoneOffset] ?? "";
        if (string.IsNullOrWhiteSpace(currentLabel)) currentLabel = DefaultQtyHeaderLabel(zoneOffset);

        using var dlg = new Form
        {
            Text = $"Etiqueta de plano/zona · columna {zoneOffset + 1}",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(440, 190),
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
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dlg.Controls.Add(root);

        root.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Nombre del plano o zona (ej.: Plano 1, LT-2A, Piso -1):",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var txt = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Body(),
            Text = currentLabel,
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark
        };
        root.Controls.Add(txt, 0, 1);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons, 0, 2);

        cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        ok.Click += (_, _) =>
        {
            PushUndoPoint("Editar etiqueta de plano/zona", captureUiState: false);
            SaveZoneHeaderLabel(zoneOffset, txt.Text);
            dlg.DialogResult = DialogResult.OK;
        };

        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;
        txt.SelectAll();
        dlg.ShowDialog(this);
    }


    private void SetCubicacionShortcutTooltips(params Control[] controls)
    {
        string help =
            "Atajos de cubicacion rapida:\n\n" +
            "Alt+Abajo / Alt+Arriba: cambia a partida siguiente/anterior sin salir del grid.\n" +
            "Alt+J / Alt+K: alternativa estilo Vim para bajar/subir partida.\n" +
            "Ctrl+D: duplica la fila actual de cubicacion.\n" +
            "F2: salta a la celda COD y entra en edicion.\n" +
            "Enter / Tab: avanza por las celdas de cantidad.\n" +
            "Doble clic en el encabezado de una zona: renombra el plano/zona.";

        foreach (var control in controls)
            SetContextualToolTip(control, help);
    }

    private void ApplyCubicacionLeftPanelWidth(SplitContainer split)
    {
        // V2.6: Cubicación ya no usa SplitContainer.
        // Método conservado solo para compatibilidad interna.
    }


    private Panel BuildMaterialInfoPanel()
    {
        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(8, 0, 0, 0)
        };
        card.Paint += (_, e) =>
        {
            var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
            AppTheme.DrawElevatedCard(e.Graphics, rect, AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(14, 12, 14, 14)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); // título
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // cuerpo

        var header = new Label
        {
            Text = "MATERIAL SELECCIONADO",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent
        };
        root.Controls.Add(header, 0, 0);

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 10,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0)
        };
        for (int i = 0; i < 10; i++)
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, i % 2 == 0 ? 18 : 28));

        Label MakeFieldLabel(string text) => new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Micro(),
            TextAlign = ContentAlignment.BottomLeft,
            BackColor = Color.Transparent
        };
        Label MakeValueLabel() => new Label
        {
            Text = "—",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent
        };

        body.Controls.Add(MakeFieldLabel("CÓDIGO"), 0, 0);
        lblRightCodigo = MakeValueLabel(); body.Controls.Add(lblRightCodigo, 0, 1);
        body.Controls.Add(MakeFieldLabel("DESCRIPCIÓN"), 0, 2);
        lblRightDescripcion = MakeValueLabel();
        lblRightDescripcion.Font = AppTheme.Fonts.Caption();
        lblRightDescripcion.Height = 36;
        body.Controls.Add(lblRightDescripcion, 0, 3);
        body.Controls.Add(MakeFieldLabel("UNIDAD"), 0, 4);
        lblRightUnidad = MakeValueLabel(); body.Controls.Add(lblRightUnidad, 0, 5);
        body.Controls.Add(MakeFieldLabel("CANTIDAD"), 0, 6);
        lblRightCantidad = MakeValueLabel(); body.Controls.Add(lblRightCantidad, 0, 7);

        var divider = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Border, Height = 1, Margin = AppTheme.Pad(0, 4, 0, 4) };
        body.Controls.Add(divider, 0, 8);

        var kpiPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 4, 0, 0)
        };
        kpiPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        kpiPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        kpiPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        Panel MakeKpiBlock(string label, ref Label valueLabel, bool primary = false)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = primary ? AppTheme.Qubi.Blue : AppTheme.Bg, Padding = AppTheme.Pad(8, 4, 8, 4) };
            p.Paint += (_, e) =>
            {
                var r2 = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
                using var path = AppTheme.RoundedRect(r2, AppTheme.Radius.Sm);
                using var b = new SolidBrush(primary ? AppTheme.Qubi.Blue : AppTheme.Bg);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(b, path);
                if (!primary)
                {
                    using var pen = new Pen(AppTheme.Border);
                    e.Graphics.DrawPath(pen, path);
                }
            };
            var lbl = new Label { Text = label, Dock = DockStyle.Top, Height = 14, ForeColor = primary ? AppTheme.WithAlpha(AppTheme.OnPrimary, 180) : AppTheme.Muted, Font = AppTheme.Fonts.Micro(), BackColor = Color.Transparent };
            var val = new Label { Text = "—", Dock = DockStyle.Fill, ForeColor = primary ? AppTheme.OnPrimary : AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, BackColor = Color.Transparent };
            p.Controls.Add(val);
            p.Controls.Add(lbl);
            valueLabel = val;
            return p;
        }

        kpiPanel.Controls.Add(MakeKpiBlock("MATERIALES", ref lblRightMat), 0, 0);
        kpiPanel.Controls.Add(MakeKpiBlock("MANO DE OBRA", ref lblRightMo), 0, 1);
        kpiPanel.Controls.Add(MakeKpiBlock("TOTAL FILA", ref lblRightTotal, primary: true), 0, 2);
        body.Controls.Add(kpiPanel, 0, 9);

        root.Controls.Add(body, 0, 1);
        card.Controls.Add(root);
        return card;
    }

    private void UpdateMaterialInfoPanel()
    {
        try
        {
            if (gridFixed == null || gridFixed.IsDisposed || gridFixed.Columns.Count == 0) return;
            if (gridFixed.SelectedRows.Count == 0 || gridFixed.CurrentRow == null) return;

            var row = gridFixed.CurrentRow;
            string GetCell(string col) => gridFixed.Columns.Contains(col)
                ? Convert.ToString(row.Cells[col].Value) ?? "—"
                : "—";

            string OrDash(string s) => string.IsNullOrWhiteSpace(s) ? "—" : s;
            lblRightCodigo.Text      = OrDash(GetCell("Codigo"));
            lblRightDescripcion.Text = OrDash(GetCell("Descripcion"));
            lblRightUnidad.Text      = OrDash(GetCell("Unidad"));
            lblRightCantidad.Text    = OrDash(GetCell("Cantidad"));
            lblRightMat.Text         = OrDash(GetCell("Mat"));
            lblRightMo.Text          = OrDash(GetCell("Mo"));
            lblRightTotal.Text       = OrDash(GetCell("Total"));
        }
        catch { }
    }

    private Label BoxBand(string text, Color bg, Color fg, float size)
    {
        var l = new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            BackColor = bg,
            ForeColor = fg,
            Font = AppTheme.Fonts.FromLegacySize(size, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(18, 0, 0, 0)
        };
        l.Paint += (_, e) => DrawBorder(l, e.Graphics);
        return l;
    }
}

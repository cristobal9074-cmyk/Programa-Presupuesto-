using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private Panel BuildApuProPage()
    {
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = BudgetSurface,
            Padding = AppTheme.Pad(AppTheme.SpaceSM)
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 430));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var left = CleanCard("APU PROFESIONAL", "Partidas, recursos, rendimiento y precio unitario");
        var gridPartidasApu = MakeGrid();
        gridPartidasApu.Dock = DockStyle.Fill;
        gridPartidasApu.ReadOnly = true;
        gridPartidasApu.Columns.Add("ItemId", "ID");
        gridPartidasApu.Columns["ItemId"].Visible = false;
        gridPartidasApu.Columns.Add("Item", "ITEM");
        gridPartidasApu.Columns.Add("Descripcion", "PARTIDA");
        gridPartidasApu.Columns.Add("Unidad", "UD");
        gridPartidasApu.Columns.Add("Estado", "ESTADO");
        gridPartidasApu.Columns["Item"].Width = 64;
        gridPartidasApu.Columns["Descripcion"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        gridPartidasApu.Columns["Descripcion"].FillWeight = 100;
        gridPartidasApu.Columns["Descripcion"].MinimumWidth = 150;
        gridPartidasApu.Columns["Unidad"].Width = 42;
        gridPartidasApu.Columns["Estado"].Width = 86;
        ProfessionalUiStyles.ApplyTableGrid(gridPartidasApu);

        // Hist. APU automático: barra de acciones masivas sobre la lista de partidas.
        var leftHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.White };
        leftHost.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        leftHost.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var bulkBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White, WrapContents = false, Margin = AppTheme.Pad(0) };
        var btnGenerarApus = ActionButton("Generar APUs", AppTheme.Navy, Color.White, 130);
        var btnPreciosApus = ActionButton("Precios catálogo", Color.White, AppTheme.Navy, 138);
        var apuTips = new ToolTip();
        apuTips.SetToolTip(btnGenerarApus, "Crea el APU de todas las partidas con cubicación de una vez. Los APUs editados a mano no se tocan.");
        apuTips.SetToolTip(btnPreciosApus, "Re-vincula los recursos de todos los APUs al precio vigente del catálogo de materiales.");
        bulkBar.Controls.Add(btnGenerarApus);
        bulkBar.Controls.Add(btnPreciosApus);
        leftHost.Controls.Add(bulkBar, 0, 0);
        leftHost.Controls.Add(gridPartidasApu, 0, 1);
        left.Controls.Add(leftHost);
        leftHost.BringToFront();

        var rightHost = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.Bg };
        EnableDoubleBuffer(page);
        EnableDoubleBuffer(left);
        EnableDoubleBuffer(rightHost);
        EnableDoubleBuffer(gridPartidasApu);
        page.Controls.Add(left, 0, 0);
        page.Controls.Add(rightHost, 1, 0);

        bool reloadingPartidas = false;
        string loadedItemId = "";

        void ReloadPartidas(string? selectedItemId = null)
        {
            reloadingPartidas = true;
            BeginSmoothUpdate(gridPartidasApu);
            try
            {
                gridPartidasApu.Rows.Clear();
                var apuMode = BudgetSettings.ParseApuMode(ProjectInfo.ApuCostingMode);
                var doubleRisk = BudgetEngine.DetectDoubleCountingRisk(Cubicacion, Apus, apuMode)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var item in Itemizado.Where(x => !x.EsTitulo).ToList())
                {
                    var apu = GetApuByItemId(item.Id, createIfMissing: false);
                    string estado = apu == null ? "Sin APU" : GetApuProfessionalStatus(apu);
                    if (doubleRisk.Contains(item.Id))
                        estado = "⚠ Mat/MO ignorados";
                    int rowIndex = gridPartidasApu.Rows.Add(item.Id, item.Item, item.Descripcion, item.Unidad, estado);
                    var row = gridPartidasApu.Rows[rowIndex];
                    bool isDoubleCount = doubleRisk.Contains(item.Id);
                    row.DefaultCellStyle.ForeColor = isDoubleCount ? AppTheme.Amber
                        : estado == "OK" ? AppTheme.Green
                        : estado.Contains("Falta", StringComparison.OrdinalIgnoreCase) ? AppTheme.Red
                        : AppTheme.Orange;
                    if (!string.IsNullOrWhiteSpace(selectedItemId) && string.Equals(selectedItemId, item.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        row.Selected = true;
                        gridPartidasApu.CurrentCell = row.Cells["Item"];
                    }
                }
            }
            finally
            {
                EndSmoothUpdate(gridPartidasApu);
                reloadingPartidas = false;
            }
        }

        void LoadSelected()
        {
            if (reloadingPartidas) return;
            if (gridPartidasApu.CurrentRow == null || gridPartidasApu.CurrentRow.IsNewRow) return;
            string itemId = Convert.ToString(gridPartidasApu.CurrentRow.Cells["ItemId"].Value) ?? "";
            if (string.IsNullOrWhiteSpace(itemId)) return;
            if (string.Equals(loadedItemId, itemId, StringComparison.OrdinalIgnoreCase) && rightHost.Controls.Count > 0)
                return;

            loadedItemId = itemId;
            currentItemId = itemId;
            ShowApuEditorForItem(rightHost, itemId, () => ReloadPartidas(itemId));
        }

        btnGenerarApus.Click += (_, _) =>
        {
            PushUndoPoint("Generar APUs del proyecto");
            var (creados, regenerados, omitidos) = GenerateApusFromCubicacionBulk();
            ReloadPartidas(currentItemId);
            if (!string.IsNullOrWhiteSpace(loadedItemId))
                ShowApuEditorForItem(rightHost, loadedItemId, () => ReloadPartidas(loadedItemId), forceRefresh: true);
            ShowToast(
                creados + regenerados > 0 ? "APUs generados" : "Sin partidas que generar",
                $"{creados} creados · {regenerados} regenerados desde cubicación · {omitidos} manuales respetados.",
                creados + regenerados > 0 ? ToastKind.Success : ToastKind.Info);
        };
        btnPreciosApus.Click += (_, _) =>
        {
            PushUndoPoint("Actualizar precios de APUs desde catálogo");
            RefreshApuPricesFromCatalog(notify: true);
            ReloadPartidas(currentItemId);
            if (!string.IsNullOrWhiteSpace(loadedItemId))
                ShowApuEditorForItem(rightHost, loadedItemId, () => ReloadPartidas(loadedItemId), forceRefresh: true);
        };

        gridPartidasApu.SelectionChanged += (_, _) => LoadSelected();
        // Nivel 2: al entrar a la página, los APUs toman el precio vigente del catálogo.
        RefreshApuPricesFromCatalog(notify: false);
        ReloadPartidas(currentItemId);

        if (!string.IsNullOrWhiteSpace(currentItemId))
        {
            foreach (DataGridViewRow row in gridPartidasApu.Rows)
            {
                if (string.Equals(Convert.ToString(row.Cells["ItemId"].Value), currentItemId, StringComparison.OrdinalIgnoreCase))
                {
                    row.Selected = true;
                    gridPartidasApu.CurrentCell = row.Cells["Item"];
                    break;
                }
            }
        }

        if (gridPartidasApu.Rows.Count > 0 && gridPartidasApu.CurrentRow == null)
            gridPartidasApu.CurrentCell = gridPartidasApu.Rows[0].Cells["Item"];

        LoadSelected();
        return page;
    }

    private void ShowApuEditorForItem(Panel host, string itemId, Action refreshPartidas, bool forceRefresh = false)
    {
        if (!forceRefresh
            && string.Equals(Convert.ToString(host.Tag), itemId, StringComparison.OrdinalIgnoreCase)
            && host.Controls.Count > 0)
            return;

        BeginSmoothUpdate(host);
        host.Tag = itemId;
        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, itemId, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            var emptyState = CleanCard("APU", "Seleccione una partida válida.");
            host.Controls.Clear();
            host.Controls.Add(emptyState);
            EndSmoothUpdate(host);
            return;
        }

        var apu = GetApuByItemId(itemId, createIfMissing: true)!;
        apu.ItemId = item.Id;
        if (string.IsNullOrWhiteSpace(apu.Descripcion)) apu.Descripcion = item.Descripcion;
        if (string.IsNullOrWhiteSpace(apu.Unidad)) apu.Unidad = item.Unidad;
        if (apu.CantidadPartida <= 0m) apu.CantidadPartida = item.Cantidad <= 0m ? 1m : item.Cantidad;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(0),
            Margin = AppTheme.Pad(0)
        };
        // Hist.: alturas escaladas por DPI; en 125%/150% las etiquetas quedaban tapadas
        // por los cuadros de texto y la fila de botones se cortaba.
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(50) + ScDpi(52) * 3 + 14));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(40) + ScDpi(58) * 4 + 12));
        EnableDoubleBuffer(root);

        var header = CleanCard("APU DE PARTIDA", $"{item.Item} / {item.Descripcion}");
        header.Padding = AppTheme.Pad(12, ScDpi(50), 12, 8);
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 8, RowCount = 3, BackColor = Color.White, Padding = AppTheme.Pad(0, 4, 0, 0) };
        for (int i = 0; i < 8; i++) fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5F));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(52)));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(52)));
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(52)));
        header.Controls.Add(fields);
        fields.BringToFront();

        var txtCantidad = ApuText(apu.CantidadPartida);
        var txtRendimiento = ApuText(apu.Rendimiento <= 0m ? 1m : apu.Rendimiento);
        var txtCuadrilla = ApuText(apu.CuadrillaBase);
        var txtHh = ApuText(apu.HHUnitarias);
        var txtValorHh = ApuText(apu.ValorHHUf);
        var txtMerma = ApuText(apu.MermaPct);
        var txtHerr = ApuText(apu.HerramientasPct);
        var txtTransporte = ApuText(apu.TransportePct);
        var txtImp = ApuText(apu.ImprevistosAlzaPct);
        var txtFuente = ApuText(apu.FuentePrecio);
        var txtProveedor = ApuText(apu.Proveedor);
        var txtFecha = ApuText(apu.FechaPrecio == DateTime.MinValue ? DateTime.Today.ToString("yyyy-MM-dd") : apu.FechaPrecio.ToString("yyyy-MM-dd"));
        var cboEstado = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.BodySmall() };
        cboEstado.Items.AddRange(new object[] { "OK", "Falta precio", "Revisar rendimiento" });
        cboEstado.SelectedItem = string.IsNullOrWhiteSpace(apu.Estado) ? "OK" : apu.Estado;
        if (cboEstado.SelectedIndex < 0) cboEstado.SelectedIndex = 0;

        AddApuField(fields, "Partida", new Label { Text = $"{item.Item} · {item.Unidad}", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.Navy }, 0, 0);
        AddApuField(fields, "Cantidad", txtCantidad, 1, 0);
        AddApuField(fields, "Rendimiento", txtRendimiento, 2, 0);
        AddApuField(fields, "Cuadrilla", txtCuadrilla, 3, 0);
        AddApuField(fields, "HH/u", txtHh, 4, 0);
        AddApuField(fields, "Valor HH UF", txtValorHh, 5, 0);
        AddApuField(fields, "Estado", cboEstado, 6, 0);
        AddApuField(fields, "Fecha precio", txtFecha, 7, 0);
        AddApuField(fields, "Merma %", txtMerma, 0, 1);
        AddApuField(fields, "Herramientas %", txtHerr, 1, 1);
        AddApuField(fields, "Transporte %", txtTransporte, 2, 1);
        AddApuField(fields, "Imprevistos %", txtImp, 3, 1);
        AddApuField(fields, "Fuente precio", txtFuente, 4, 1);
        fields.SetColumnSpan(txtFuente.Parent!, 2);
        AddApuField(fields, "Proveedor", txtProveedor, 6, 1);
        fields.SetColumnSpan(txtProveedor.Parent!, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White, Padding = AppTheme.Pad(0, 6, 0, 0) };
        var btnGuardar = ApuButton("Guardar APU", AppTheme.Navy, Color.White);
        var btnDesdeCub = ApuButton("Crear desde cubicacion", AppTheme.Blue, Color.White);
        var btnEliminar = ApuButton("Eliminar APU", AppTheme.Red, Color.White);
        var btnRefrescar = ApuButton("Actualizar", Color.FromArgb(240, 245, 252), AppTheme.Navy);
        actions.Controls.AddRange(new Control[] { btnGuardar, btnDesdeCub, btnEliminar, btnRefrescar });
        fields.Controls.Add(actions, 0, 2);
        fields.SetColumnSpan(actions, 8);

        root.Controls.Add(header, 0, 0);

        var tabs = new TabControl { Dock = DockStyle.Fill, Font = AppTheme.Fonts.Body(), Padding = new Point(12, 5) };
        var gridMat = CreateApuResourceGrid(false);
        var gridMo = CreateApuMoGrid();
        var gridOtros = CreateApuResourceGrid(true);
        tabs.TabPages.Add(CreateApuTab("Materiales", gridMat));
        tabs.TabPages.Add(CreateApuTab("Mano de obra", gridMo));
        tabs.TabPages.Add(CreateApuTab("Otros costos", gridOtros));
        root.Controls.Add(tabs, 0, 1);

        LoadApuResourceRows(gridMat, apu.Recursos.Where(x => x.Tipo == ApuTipoRecurso.MAT));
        LoadApuMoRows(gridMo, apu.Recursos.Where(x => x.Tipo == ApuTipoRecurso.MO || x.Tipo == ApuTipoRecurso.HH));
        LoadApuResourceRows(gridOtros, apu.Recursos.Where(x => x.Tipo == ApuTipoRecurso.EQ || x.Tipo == ApuTipoRecurso.HERR || x.Tipo == ApuTipoRecurso.SC || x.Tipo == ApuTipoRecurso.TR), showTipo: true);

        var summaryHost = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Bg };
        root.Controls.Add(summaryHost, 0, 2);

        void SaveApu(bool refreshUi)
        {
            PushUndoPoint("Editar APU profesional", captureUiState: false);
            apu.ItemId = item.Id;
            apu.Descripcion = item.Descripcion;
            apu.Unidad = item.Unidad;
            apu.CantidadPartida = ParseDecimalSafe(txtCantidad.Text, item.Cantidad <= 0m ? 1m : item.Cantidad);
            apu.Rendimiento = ParseDecimalSafe(txtRendimiento.Text, 1m);
            apu.CuadrillaBase = txtCuadrilla.Text.Trim();
            apu.HHUnitarias = ParseDecimalSafe(txtHh.Text, 0m);
            apu.ValorHHUf = ParseDecimalSafe(txtValorHh.Text, 0m);
            apu.MermaPct = ParseDecimalSafe(txtMerma.Text, 0m);
            apu.HerramientasPct = ParseDecimalSafe(txtHerr.Text, 3m);
            apu.TransportePct = ParseDecimalSafe(txtTransporte.Text, 0m);
            apu.ImprevistosAlzaPct = ParseDecimalSafe(txtImp.Text, 2m);
            apu.FuentePrecio = txtFuente.Text.Trim();
            apu.Proveedor = txtProveedor.Text.Trim();
            apu.FechaPrecio = DateTime.TryParse(txtFecha.Text, out DateTime date) ? date : DateTime.Today;
            apu.Estado = Convert.ToString(cboEstado.SelectedItem) ?? "OK";
            apu.Recursos = new List<ApuRecursoRow>();
            apu.Recursos.AddRange(ReadApuResourceGrid(gridMat, ApuTipoRecurso.MAT));
            apu.Recursos.AddRange(ReadApuMoGrid(gridMo, apu.ValorHHUf));
            apu.Recursos.AddRange(ReadApuResourceGrid(gridOtros, null));
            apu.Estado = GetApuProfessionalStatus(apu);
            if (cboEstado.Items.Contains(apu.Estado)) cboEstado.SelectedItem = apu.Estado;

            Apus.RemoveAll(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            Apus.Add(apu);
            MarkProjectDirty("apu");
            status.Text = $"APU actualizado / {item.Item} / Precio unitario venta {FormatApuUf(CalculateApuSaleUnitUf(apu))}";
            refreshPartidas();
            if (refreshUi) ShowApuEditorForItem(host, item.Id, refreshPartidas, forceRefresh: true);
            else RenderApuSummary(summaryHost, apu);
        }

        btnGuardar.Click += (_, _) => SaveApu(refreshUi: false);
        btnRefrescar.Click += (_, _) => { SaveApu(refreshUi: false); RenderApuSummary(summaryHost, apu); };
        btnEliminar.Click += (_, _) =>
        {
            if (MessageBox.Show("¿Eliminar el APU de esta partida?", "Eliminar APU", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            PushUndoPoint("Eliminar APU profesional");
            Apus.RemoveAll(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            MarkProjectDirty("apu");
            refreshPartidas();
            ShowApuEditorForItem(host, item.Id, refreshPartidas, forceRefresh: true);
        };
        btnDesdeCub.Click += (_, _) =>
        {
            PushUndoPoint("Crear APU profesional desde cubicacion");
            // Hist.: lógica compartida con la generación masiva y la sincronización automática.
            var nuevo = BuildApuDesdeCubicacion(item);
            Apus.RemoveAll(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            Apus.Add(nuevo);
            RefreshApuPricesFromCatalogCore();
            MarkProjectDirty("apu");
            refreshPartidas();
            ShowApuEditorForItem(host, item.Id, refreshPartidas, forceRefresh: true);
        };

        gridMat.CellEndEdit += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));
        gridMo.CellEndEdit += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));
        gridOtros.CellEndEdit += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));
        txtCantidad.TextChanged += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));
        txtHerr.TextChanged += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));
        txtMerma.TextChanged += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));
        txtTransporte.TextChanged += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));
        txtImp.TextChanged += (_, _) => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros));

        RenderApuSummary(summaryHost, apu);
        host.Controls.Clear();
        host.Controls.Add(root);
        EndSmoothUpdate(host);
    }

    private ApuRow? GetApuByItemId(string itemId, bool createIfMissing)
    {
        var apu = Apus.FirstOrDefault(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
        if (apu != null || !createIfMissing) return apu;
        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, itemId, StringComparison.OrdinalIgnoreCase));
        if (item == null) return null;
        apu = services.Apu.CrearDesdeItem(item);
        Apus.Add(apu);
        InvalidateFinalReviewCache("apu");
        return apu;
    }

    private TextBox ApuText(object? value) => new()
    {
        Dock = DockStyle.Fill,
        Text = value switch
        {
            decimal d => d.ToString("0.####", CultureInfo.CurrentCulture),
            DateTime dt => dt.ToString("yyyy-MM-dd"),
            _ => Convert.ToString(value) ?? ""
        },
        Font = AppTheme.Fonts.BodySmall(),
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = AppTheme.PanelSoft,
        ForeColor = AppTheme.TextDark,
        Margin = AppTheme.Pad(0)
    };

    private Button ApuButton(string text, Color back, Color fore) => new()
    {
        Text = text,
        Height = ScDpi(30),
        Width = ScDpi(Math.Max(120, text.Length * 8 + 24)),
        BackColor = back,
        ForeColor = fore,
        FlatStyle = FlatStyle.Flat,
        Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
        Margin = AppTheme.Pad(AppTheme.SpaceXS)
    };

    private void AddApuField(TableLayoutPanel table, string label, Control editor, int col, int row)
    {
        // Etiqueta arriba + editor abajo, ambos escalados por DPI para que nunca se solapen.
        var box = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(4, 2, 6, 4), Margin = AppTheme.Pad(0) };
        box.Controls.Add(editor);
        editor.Dock = DockStyle.Bottom;
        editor.Height = ScDpi(26);
        box.Controls.Add(new Label { Text = label, Dock = DockStyle.Top, Height = ScDpi(18), Font = AppTheme.Fonts.Micro(FontStyle.Bold), ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true, UseMnemonic = false });
        table.Controls.Add(box, col, row);
    }

    private TabPage CreateApuTab(string title, DataGridView grid)
    {
        var tab = new TabPage(title) { BackColor = Color.White, Padding = AppTheme.Pad(AppTheme.SpaceSM) };
        tab.Controls.Add(grid);
        return tab;
    }

    private DataGridView CreateApuResourceGrid(bool includeTipo)
    {
        var g = MakeGrid();
        g.Dock = DockStyle.Fill;
        g.ReadOnly = false;
        g.AllowUserToAddRows = true;
        g.AllowUserToDeleteRows = true;
        g.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        if (includeTipo)
        {
            var tipo = new DataGridViewComboBoxColumn { Name = "Tipo", HeaderText = "TIPO", Width = 86, DataSource = new[] { "EQ", "HERR", "SC", "TR" } };
            g.Columns.Add(tipo);
        }
        g.Columns.Add("Codigo", "CÓDIGO");
        g.Columns.Add("Descripcion", "DESCRIPCIÓN");
        g.Columns.Add("Unidad", "UD");
        g.Columns.Add("Consumo", "CONSUMO");
        g.Columns.Add("Precio", "PRECIO UF");
        g.Columns.Add("Merma", "MERMA %");
        g.Columns.Add("Total", "TOTAL UF");
        g.Columns.Add("Fuente", "FUENTE");
        g.Columns.Add("Fecha", "FECHA");
        g.Columns.Add("Proveedor", "PROVEEDOR");
        var estado = new DataGridViewComboBoxColumn { Name = "Estado", HeaderText = "ESTADO", Width = 130, DataSource = new[] { "OK", "Falta precio", "Revisar rendimiento" } };
        g.Columns.Add(estado);
        g.Columns["Codigo"].Width = 100;
        g.Columns["Descripcion"].Width = 260;
        g.Columns["Unidad"].Width = 60;
        g.Columns["Consumo"].Width = 85;
        g.Columns["Precio"].Width = 85;
        g.Columns["Merma"].Width = 75;
        g.Columns["Total"].Width = 90;
        g.Columns["Fuente"].Width = 140;
        g.Columns["Fecha"].Width = 90;
        g.Columns["Proveedor"].Width = 135;
        g.Columns["Total"].ReadOnly = true;
        g.CellEndEdit += (_, _) => UpdateApuGridTotals(g, includeTipo);
        g.RowsRemoved += (_, _) => UpdateApuGridTotals(g, includeTipo);
        InstallApuResourceGridPasteHook(g, includeTipo);
        return g;
    }

    private DataGridView CreateApuMoGrid()
    {
        var g = MakeGrid();
        g.Dock = DockStyle.Fill;
        g.ReadOnly = false;
        g.AllowUserToAddRows = true;
        g.AllowUserToDeleteRows = true;
        g.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        g.Columns.Add("Cuadrilla", "CUADRILLA");
        g.Columns.Add("Descripcion", "DESCRIPCIÓN");
        g.Columns.Add("Unidad", "UD");
        g.Columns.Add("HH", "HH/u");
        g.Columns.Add("ValorHH", "VALOR HH UF");
        g.Columns.Add("Total", "TOTAL UF");
        g.Columns.Add("Fuente", "FUENTE");
        g.Columns.Add("Fecha", "FECHA");
        g.Columns.Add("Proveedor", "PROVEEDOR");
        var estado = new DataGridViewComboBoxColumn { Name = "Estado", HeaderText = "ESTADO", Width = 130, DataSource = new[] { "OK", "Falta precio", "Revisar rendimiento" } };
        g.Columns.Add(estado);
        g.Columns["Cuadrilla"].Width = 150;
        g.Columns["Descripcion"].Width = 270;
        g.Columns["Unidad"].Width = 60;
        g.Columns["HH"].Width = 80;
        g.Columns["ValorHH"].Width = 95;
        g.Columns["Total"].Width = 90;
        g.Columns["Fuente"].Width = 140;
        g.Columns["Fecha"].Width = 90;
        g.Columns["Proveedor"].Width = 135;
        g.Columns["Total"].ReadOnly = true;
        g.CellEndEdit += (_, _) => UpdateApuMoGridTotals(g);
        g.RowsRemoved += (_, _) => UpdateApuMoGridTotals(g);
        InstallApuMoGridPasteHook(g);
        return g;
    }

    private void LoadApuResourceRows(DataGridView grid, IEnumerable<ApuRecursoRow> rows, bool showTipo = false)
    {
        grid.Rows.Clear();
        foreach (var r in rows)
        {
            int index = showTipo
                ? grid.Rows.Add(r.Tipo.ToString(), r.CodigoMaterial, r.Descripcion, r.Unidad, FormatApuNumber(r.Rendimiento), FormatApuNumber(r.PrecioUf), FormatApuNumber(r.MermaPct), FormatApuNumber(r.CostoUnitUf), r.FuentePrecio, FormatApuDate(r.FechaPrecio), r.Proveedor, SafeApuEstado(r.Estado))
                : grid.Rows.Add(r.CodigoMaterial, r.Descripcion, r.Unidad, FormatApuNumber(r.Rendimiento), FormatApuNumber(r.PrecioUf), FormatApuNumber(r.MermaPct), FormatApuNumber(r.CostoUnitUf), r.FuentePrecio, FormatApuDate(r.FechaPrecio), r.Proveedor, SafeApuEstado(r.Estado));
            PaintApuResourceRow(grid.Rows[index], SafeApuEstado(r.Estado));
        }
    }

    private void LoadApuMoRows(DataGridView grid, IEnumerable<ApuRecursoRow> rows)
    {
        grid.Rows.Clear();
        foreach (var r in rows)
        {
            int index = grid.Rows.Add(r.Cuadrilla, r.Descripcion, string.IsNullOrWhiteSpace(r.Unidad) ? "HH" : r.Unidad, FormatApuNumber(r.HHUnitarias), FormatApuNumber(r.ValorHHUf > 0m ? r.ValorHHUf : r.PrecioUf), FormatApuNumber(r.CostoUnitUf), r.FuentePrecio, FormatApuDate(r.FechaPrecio), r.Proveedor, SafeApuEstado(r.Estado));
            PaintApuResourceRow(grid.Rows[index], SafeApuEstado(r.Estado));
        }
    }

    private List<ApuRecursoRow> ReadApuResourceGrid(DataGridView grid, ApuTipoRecurso? forcedType)
    {
        var rows = new List<ApuRecursoRow>();
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            string descripcion = CellText(row, "Descripcion");
            string codigo = CellText(row, "Codigo");
            if (string.IsNullOrWhiteSpace(descripcion) && string.IsNullOrWhiteSpace(codigo)) continue;
            var tipo = forcedType ?? ParseApuTipo(CellText(row, "Tipo"));
            var recurso = new ApuRecursoRow
            {
                Tipo = tipo,
                CodigoMaterial = codigo,
                Descripcion = descripcion,
                Unidad = CellText(row, "Unidad"),
                Rendimiento = ParseDecimalSafe(CellText(row, "Consumo"), 0m),
                PrecioUf = ParseDecimalSafe(CellText(row, "Precio"), 0m),
                MermaPct = ParseDecimalSafe(CellText(row, "Merma"), 0m),
                FuentePrecio = CellText(row, "Fuente"),
                FechaPrecio = DateTime.TryParse(CellText(row, "Fecha"), out DateTime dt) ? dt : DateTime.Today,
                Proveedor = CellText(row, "Proveedor"),
                Estado = SafeApuEstado(CellText(row, "Estado"))
            };
            if (recurso.PrecioUf <= 0m) recurso.Estado = "Falta precio";
            if (recurso.Rendimiento <= 0m) recurso.Estado = "Revisar rendimiento";
            rows.Add(recurso);
        }
        return rows;
    }

    private List<ApuRecursoRow> ReadApuMoGrid(DataGridView grid, decimal defaultValorHh)
    {
        var rows = new List<ApuRecursoRow>();
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            string descripcion = CellText(row, "Descripcion");
            string cuadrilla = CellText(row, "Cuadrilla");
            if (string.IsNullOrWhiteSpace(descripcion) && string.IsNullOrWhiteSpace(cuadrilla)) continue;
            decimal hh = ParseDecimalSafe(CellText(row, "HH"), 0m);
            decimal valorHh = ParseDecimalSafe(CellText(row, "ValorHH"), defaultValorHh);
            var recurso = new ApuRecursoRow
            {
                Tipo = ApuTipoRecurso.MO,
                Cuadrilla = cuadrilla,
                Descripcion = descripcion,
                Unidad = string.IsNullOrWhiteSpace(CellText(row, "Unidad")) ? "HH" : CellText(row, "Unidad"),
                Rendimiento = hh,
                RendHH = hh,
                PrecioUf = valorHh,
                ValorHHUf = valorHh,
                FuentePrecio = CellText(row, "Fuente"),
                FechaPrecio = DateTime.TryParse(CellText(row, "Fecha"), out DateTime dt) ? dt : DateTime.Today,
                Proveedor = CellText(row, "Proveedor"),
                Estado = SafeApuEstado(CellText(row, "Estado"))
            };
            if (recurso.ValorHHUf <= 0m) recurso.Estado = "Falta precio";
            if (recurso.Rendimiento <= 0m) recurso.Estado = "Revisar rendimiento";
            rows.Add(recurso);
        }
        return rows;
    }

    private void UpdateApuGridTotals(DataGridView grid, bool includeTipo)
    {
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            decimal consumo = ParseDecimalSafe(CellText(row, "Consumo"), 0m);
            decimal precio = ParseDecimalSafe(CellText(row, "Precio"), 0m);
            decimal merma = ParseDecimalSafe(CellText(row, "Merma"), 0m);
            decimal total = consumo * precio;
            total += total * merma / 100m;
            row.Cells["Total"].Value = FormatApuNumber(total);
            string estado = precio <= 0m ? "Falta precio" : consumo <= 0m ? "Revisar rendimiento" : SafeApuEstado(CellText(row, "Estado"));
            row.Cells["Estado"].Value = estado;
            PaintApuResourceRow(row, estado);
        }
    }

    private void UpdateApuMoGridTotals(DataGridView grid)
    {
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            decimal hh = ParseDecimalSafe(CellText(row, "HH"), 0m);
            decimal valor = ParseDecimalSafe(CellText(row, "ValorHH"), 0m);
            row.Cells["Total"].Value = FormatApuNumber(hh * valor);
            string estado = valor <= 0m ? "Falta precio" : hh <= 0m ? "Revisar rendimiento" : SafeApuEstado(CellText(row, "Estado"));
            row.Cells["Estado"].Value = estado;
            PaintApuResourceRow(row, estado);
        }
    }

    private void RenderApuSummary(Panel host, ApuRow apu)
    {
        BeginSmoothUpdate(host);
        host.Controls.Clear();
        var card = CleanCard("RESUMEN APU PROFESIONAL", "Costo tecnico y politicas comerciales del proyecto");
        card.Padding = AppTheme.Pad(12, ScDpi(40), 12, 8);
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 4, BackColor = Color.White, Padding = AppTheme.Pad(4, 4, 4, 4) };
        for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        card.Controls.Add(grid);
        grid.BringToFront();

        decimal directo = apu.CostoDirectoUf;
        decimal gg = directo * gastosGeneralesPct / 100m;
        decimal utilidad = (directo + gg) * utilidadPct / 100m;
        decimal unitVenta = directo + gg + utilidad;
        decimal totalVenta = unitVenta * (apu.CantidadPartida <= 0m ? 1m : apu.CantidadPartida);

        grid.Controls.Add(ApuSummaryBox("Materiales", apu.CostoMaterialUf), 0, 0);
        grid.Controls.Add(ApuSummaryBox("Mano obra", apu.CostoMoUf + apu.CostoHhUf), 1, 0);
        grid.Controls.Add(ApuSummaryBox("Equipos", apu.CostoEquipoUf), 2, 0);
        grid.Controls.Add(ApuSummaryBox("Subcontratos", apu.CostoScUf), 3, 0);
        grid.Controls.Add(ApuSummaryBox("Herramientas", apu.HerramientasCalculadoUf), 0, 1);
        grid.Controls.Add(ApuSummaryBox("Transporte", apu.TransporteUf), 1, 1);
        grid.Controls.Add(ApuSummaryBox("Merma", apu.MermaUf), 2, 1);
        grid.Controls.Add(ApuSummaryBox("Costo directo", directo), 3, 1);
        grid.Controls.Add(ApuSummaryBox($"GG {gastosGeneralesPct:0.#}%", gg), 0, 2);
        grid.Controls.Add(ApuSummaryBox($"Utilidad {utilidadPct:0.#}%", utilidad), 1, 2);
        grid.Controls.Add(ApuSummaryBox("P. unit venta", unitVenta), 2, 2);
        grid.Controls.Add(ApuSummaryBox("Total partida", totalVenta), 3, 2);
        grid.Controls.Add(ApuSummaryBox("Fuente", apu.FuentePrecio, false), 0, 3);
        grid.Controls.Add(ApuSummaryBox("Estado", GetApuProfessionalStatus(apu), false), 1, 3);

        host.Controls.Add(card);
        EndSmoothUpdate(host);
    }

    private Panel ApuSummaryBox(string title, object value, bool money = true)
    {
        // Título y valor van en una tabla de 2 filas (alto fijo el título, el resto el valor),
        // así nunca se solapan aunque el cuadro tenga poco alto.
        var panel = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceXS), Padding = AppTheme.Pad(4, 4, 4, 4), BackColor = Color.FromArgb(249, 251, 254) };
        panel.Paint += (_, e) => DrawCleanCard(panel, e.Graphics);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));

        var lblTitle = new Label { Text = AppTheme.ToDisplaySentenceCase(title), Dock = DockStyle.Fill, Font = AppTheme.Fonts.Caption(FontStyle.Bold), ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, Margin = Padding.Empty };
        var lblValue = new Label { Text = money ? FormatApuUf(Convert.ToDecimal(value, CultureInfo.InvariantCulture)) : Convert.ToString(value) ?? "", Dock = DockStyle.Fill, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.Navy, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, Margin = Padding.Empty };

        layout.Controls.Add(lblTitle, 0, 0);
        layout.Controls.Add(lblValue, 0, 1);
        panel.Controls.Add(layout);
        return panel;
    }

    private ApuRow BuildTemporaryApu(ApuRow baseApu, TextBox txtCantidad, TextBox txtRendimiento, TextBox txtCuadrilla, TextBox txtHh, TextBox txtValorHh, TextBox txtMerma, TextBox txtHerr, TextBox txtTransporte, TextBox txtImp, TextBox txtFuente, TextBox txtProveedor, TextBox txtFecha, ComboBox cboEstado, DataGridView gridMat, DataGridView gridMo, DataGridView gridOtros)
    {
        var tmp = new ApuRow
        {
            ItemId = baseApu.ItemId,
            Descripcion = baseApu.Descripcion,
            Unidad = baseApu.Unidad,
            CantidadPartida = ParseDecimalSafe(txtCantidad.Text, baseApu.CantidadPartida <= 0m ? 1m : baseApu.CantidadPartida),
            Rendimiento = ParseDecimalSafe(txtRendimiento.Text, 1m),
            CuadrillaBase = txtCuadrilla.Text,
            HHUnitarias = ParseDecimalSafe(txtHh.Text, 0m),
            ValorHHUf = ParseDecimalSafe(txtValorHh.Text, 0m),
            MermaPct = ParseDecimalSafe(txtMerma.Text, 0m),
            HerramientasPct = ParseDecimalSafe(txtHerr.Text, 3m),
            TransportePct = ParseDecimalSafe(txtTransporte.Text, 0m),
            ImprevistosAlzaPct = ParseDecimalSafe(txtImp.Text, 2m),
            FuentePrecio = txtFuente.Text,
            Proveedor = txtProveedor.Text,
            FechaPrecio = DateTime.TryParse(txtFecha.Text, out DateTime dt) ? dt : DateTime.Today,
            Estado = Convert.ToString(cboEstado.SelectedItem) ?? "OK"
        };
        tmp.Recursos.AddRange(ReadApuResourceGrid(gridMat, ApuTipoRecurso.MAT));
        tmp.Recursos.AddRange(ReadApuMoGrid(gridMo, tmp.ValorHHUf));
        tmp.Recursos.AddRange(ReadApuResourceGrid(gridOtros, null));
        return tmp;
    }

    private decimal CalculateApuSaleUnitUf(ApuRow apu)
    {
        decimal directo = apu.CostoDirectoUf;
        decimal gg = directo * gastosGeneralesPct / 100m;
        decimal utilidad = (directo + gg) * utilidadPct / 100m;
        return directo + gg + utilidad;
    }

    private string GetApuProfessionalStatus(ApuRow? apu)
    {
        if (apu == null || apu.Recursos == null || apu.Recursos.Count == 0) return "Falta precio";
        if (apu.Recursos.Any(r => r.PrecioBaseUf <= 0m || string.Equals(r.Estado, "Falta precio", StringComparison.OrdinalIgnoreCase))) return "Falta precio";
        if (apu.Recursos.Any(r => r.Rendimiento <= 0m || string.Equals(r.Estado, "Revisar rendimiento", StringComparison.OrdinalIgnoreCase))) return "Revisar rendimiento";
        return "OK";
    }

    private void PaintApuResourceRow(DataGridViewRow row, string estado)
    {
        row.DefaultCellStyle.ForeColor = estado == "OK" ? AppTheme.TextDark : estado.Contains("Falta", StringComparison.OrdinalIgnoreCase) ? AppTheme.Red : AppTheme.Orange;
    }

    private string CellText(DataGridViewRow row, string columnName)
    {
        var grid = row.DataGridView;
        if (grid == null || !grid.Columns.Contains(columnName)) return "";
        return Convert.ToString(row.Cells[columnName].Value) ?? "";
    }

    private static ApuTipoRecurso ParseApuTipo(string text)
    {
        if (Enum.TryParse(text, ignoreCase: true, out ApuTipoRecurso tipo)) return tipo;
        return ApuTipoRecurso.EQ;
    }

    private static string SafeApuEstado(string? estado)
    {
        if (string.Equals(estado, "Falta precio", StringComparison.OrdinalIgnoreCase)) return "Falta precio";
        if (string.Equals(estado, "Revisar rendimiento", StringComparison.OrdinalIgnoreCase)) return "Revisar rendimiento";
        return "OK";
    }

    private decimal ParseDecimalSafe(string? text, decimal fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        text = text.Trim().Replace("UF", "", StringComparison.OrdinalIgnoreCase).Replace(" ", "");
        if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.CurrentCulture, out decimal value)) return value;
        if (decimal.TryParse(text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out value)) return value;
        if (decimal.TryParse(text.Replace('.', ','), NumberStyles.Any, CultureInfo.GetCultureInfo("es-CL"), out value)) return value;
        return fallback;
    }

    private string FormatApuNumber(decimal value) => value.ToString("0.####", CultureInfo.CurrentCulture);
    private string FormatApuUf(decimal value) => value.ToString("N3", CultureInfo.CurrentCulture) + " UF";
    private string FormatApuDate(DateTime date) => date == DateTime.MinValue ? DateTime.Today.ToString("yyyy-MM-dd") : date.ToString("yyyy-MM-dd");
}

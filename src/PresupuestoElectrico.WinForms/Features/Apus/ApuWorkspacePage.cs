using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class ApuWorkspacePage : WorkspacePageBase
{
    private const int WM_SETREDRAW = 11;
    private readonly ApuPageDeps _deps;
    private readonly int _dpiScaling;

    private DataGridView _gridPartidasApu = null!;
    private Panel _rightHost = null!;
    private Action<string?>? _reloadPartidas;
    private Action? _loadSelected;
    private bool _reloadingPartidas;

    private string loadedItemId = "";
    private BudgetProjectSession Project => _deps.Session;
    private ApuPageServices Services => _deps.Services;

    public override NavigationPage Page => NavigationPage.HojaCosto;

    public ApuWorkspacePage(ApuPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        _dpiScaling = (int)Math.Round(g.DpiY);
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        Controls.Add(BuildApuProPage());
    }

    public override void OnNavigatedTo()
    {
        RefreshApuPricesFromCatalog(notify: false);
        _reloadPartidas?.Invoke(loadedItemId);
        _loadSelected?.Invoke();
    }

    private int ScDpi(int px) => _dpiScaling == 96 ? px : (int)Math.Round(px * _dpiScaling / 96.0);

    private void PushUndoPoint(string reason, bool captureUiState = true) => _deps.Host.PushUndoPoint(reason);
    private void ShowToast(string title, string message, ToastKind kind, int visibleMs = 4200) => _deps.Host.ShowToast(title, message, kind, visibleMs);
    private void MarkProjectDirty(params string[] scopes) => _deps.Host.MarkProjectDirty(scopes);
    private void SetStatus(string text) => _deps.Host.SetStatus(text);

    // ── Main page ───────────────────────────────────────────────────────────

    private Panel BuildApuProPage()
    {
        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = BudgetUi.Surface,
            Padding = AppTheme.Pad(AppTheme.SpaceSM)
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 430));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var left = CleanCard("APU PROFESIONAL", "Partidas, recursos, rendimiento y precio unitario");
        _gridPartidasApu = MakeGrid();
        _gridPartidasApu.Dock = DockStyle.Fill;
        _gridPartidasApu.ReadOnly = true;
        _gridPartidasApu.Columns.Add("ItemId", "ID");
        _gridPartidasApu.Columns["ItemId"].Visible = false;
        _gridPartidasApu.Columns.Add("Item", "ITEM");
        _gridPartidasApu.Columns.Add("Descripcion", "PARTIDA");
        _gridPartidasApu.Columns.Add("Unidad", "UD");
        _gridPartidasApu.Columns.Add("Estado", "ESTADO");
        _gridPartidasApu.Columns["Item"].Width = 64;
        _gridPartidasApu.Columns["Descripcion"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _gridPartidasApu.Columns["Descripcion"].FillWeight = 100;
        _gridPartidasApu.Columns["Descripcion"].MinimumWidth = 150;
        _gridPartidasApu.Columns["Unidad"].Width = 42;
        _gridPartidasApu.Columns["Estado"].Width = 86;
        ProfessionalUiStyles.ApplyTableGrid(_gridPartidasApu);

        var leftHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = AppTheme.Panel };
        leftHost.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        leftHost.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var bulkBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = AppTheme.Panel, WrapContents = false, Margin = AppTheme.Pad(0) };
        var btnGenerarApus  = ActionButton("Generar APUs", AppTheme.Navy, AppTheme.OnPrimary, 130);
        var btnPreciosApus  = ActionButton("Precios catalogo", AppTheme.Panel, AppTheme.Navy, 138);
        var btnCargarPlant  = ActionButton("Cargar plantilla", AppTheme.Panel, AppTheme.Navy, 138);
        var apuTips = new ToolTip();
        apuTips.SetToolTip(btnGenerarApus, "Crea el APU de todas las partidas con cubicacion de una vez. Los APUs editados a mano no se tocan.");
        apuTips.SetToolTip(btnPreciosApus, "Re-vincula los recursos de todos los APUs al precio vigente del catalogo de materiales.");
        apuTips.SetToolTip(btnCargarPlant, "Carga una plantilla de recursos APU desde la biblioteca global.");
        bulkBar.Controls.Add(btnGenerarApus);
        bulkBar.Controls.Add(btnPreciosApus);
        bulkBar.Controls.Add(btnCargarPlant);
        leftHost.Controls.Add(bulkBar, 0, 0);
        leftHost.Controls.Add(_gridPartidasApu, 0, 1);
        left.Controls.Add(leftHost);
        leftHost.BringToFront();

        _rightHost = new SmoothPanel { Dock = DockStyle.Fill, BackColor = AppTheme.Bg };
        EnableDoubleBuffer(page);
        EnableDoubleBuffer(left);
        EnableDoubleBuffer(_rightHost);
        EnableDoubleBuffer(_gridPartidasApu);
        page.Controls.Add(left, 0, 0);
        page.Controls.Add(_rightHost, 1, 0);

        void ReloadPartidas(string? selectedItemId = null)
        {
            _reloadingPartidas = true;
            _gridPartidasApu.SuspendLayout();
            try
            {
                _gridPartidasApu.Rows.Clear();
                var apuMode = BudgetSettings.ParseApuMode(Project.ProjectInfo.ApuCostingMode);
                var doubleRisk = BudgetEngine.DetectDoubleCountingRisk(Project.Cubicacion, Project.Apus, apuMode)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var item in Project.Itemizado.Where(x => !x.EsTitulo).ToList())
                {
                    var apu = GetApuByItemId(item.Id, createIfMissing: false);
                    string estado = apu == null ? "Sin APU" : GetApuProfessionalStatus(apu);
                    if (doubleRisk.Contains(item.Id))
                        estado = "⚠ Mat/MO ignorados";
                    int rowIndex = _gridPartidasApu.Rows.Add(item.Id, item.Item, item.Descripcion, item.Unidad, estado);
                    var row = _gridPartidasApu.Rows[rowIndex];
                    bool isDoubleCount = doubleRisk.Contains(item.Id);
                    row.DefaultCellStyle.ForeColor = isDoubleCount ? AppTheme.Amber
                        : estado == "OK" ? AppTheme.Green
                        : estado.Contains("Falta", StringComparison.OrdinalIgnoreCase) ? AppTheme.Red
                        : AppTheme.Orange;
                    if (!string.IsNullOrWhiteSpace(selectedItemId) && string.Equals(selectedItemId, item.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        row.Selected = true;
                        _gridPartidasApu.CurrentCell = row.Cells["Item"];
                    }
                }
            }
            finally
            {
                _gridPartidasApu.ResumeLayout(true);
                _reloadingPartidas = false;
            }
        }

        void LoadSelected()
        {
            if (_reloadingPartidas) return;
            if (_gridPartidasApu.CurrentRow == null || _gridPartidasApu.CurrentRow.IsNewRow) return;
            string itemId = Convert.ToString(_gridPartidasApu.CurrentRow.Cells["ItemId"].Value) ?? "";
            if (string.IsNullOrWhiteSpace(itemId)) return;
            if (string.Equals(loadedItemId, itemId, StringComparison.OrdinalIgnoreCase) && _rightHost.Controls.Count > 0)
                return;

            loadedItemId = itemId;
            ShowApuEditorForItem(_rightHost, itemId, () => ReloadPartidas(itemId));
        }

        btnGenerarApus.Click += (_, _) =>
        {
            PushUndoPoint("Generar APUs del proyecto");
            var (creados, regenerados, omitidos) = GenerateApusFromCubicacionBulk();
            ReloadPartidas(loadedItemId);
            if (!string.IsNullOrWhiteSpace(loadedItemId))
                ShowApuEditorForItem(_rightHost, loadedItemId, () => ReloadPartidas(loadedItemId), forceRefresh: true);
            ShowToast(
                creados + regenerados > 0 ? "APUs generados" : "Sin partidas que generar",
                $"{creados} creados · {regenerados} regenerados desde cubicacion · {omitidos} manuales respetados.",
                creados + regenerados > 0 ? ToastKind.Success : ToastKind.Info);
        };
        btnPreciosApus.Click += (_, _) =>
        {
            PushUndoPoint("Actualizar precios de APUs desde catalogo");
            RefreshApuPricesFromCatalog(notify: true);
            ReloadPartidas(loadedItemId);
            if (!string.IsNullOrWhiteSpace(loadedItemId))
                ShowApuEditorForItem(_rightHost, loadedItemId, () => ReloadPartidas(loadedItemId), forceRefresh: true);
        };
        btnCargarPlant.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(loadedItemId))
            {
                ShowToast("Cargar plantilla", "Seleccione primero una partida del listado.", ToastKind.Info);
                return;
            }
            var tmpl = PickApuTemplate();
            if (tmpl == null) return;
            PushUndoPoint("Cargar plantilla APU");
            var apu = GetApuByItemId(loadedItemId, createIfMissing: true)!;
            ApplyTemplateToApu(apu, tmpl);
            ShowApuEditorForItem(_rightHost, loadedItemId, () => ReloadPartidas(loadedItemId), forceRefresh: true);
            ReloadPartidas(loadedItemId);
            ShowToast("Plantilla cargada", $"Se aplicó '{tmpl.Nombre}' al APU de la partida seleccionada.", ToastKind.Success);
        };

        _gridPartidasApu.SelectionChanged += (_, _) => LoadSelected();
        RefreshApuPricesFromCatalog(notify: false);
        ReloadPartidas(loadedItemId);

        if (_gridPartidasApu.Rows.Count > 0 && _gridPartidasApu.CurrentRow == null)
            _gridPartidasApu.CurrentCell = _gridPartidasApu.Rows[0].Cells["Item"];

        LoadSelected();
        _reloadPartidas = ReloadPartidas;
        _loadSelected = LoadSelected;
        return page;
    }

    // ── APU editor ──────────────────────────────────────────────────────────

    private void ShowApuEditorForItem(Panel hostPanel, string itemId, Action refreshPartidas, bool forceRefresh = false)
    {
        if (!forceRefresh
            && string.Equals(Convert.ToString(hostPanel.Tag), itemId, StringComparison.OrdinalIgnoreCase)
            && hostPanel.Controls.Count > 0)
            return;

        hostPanel.SuspendLayout();
        hostPanel.Tag = itemId;
        var item = Project.Itemizado.FirstOrDefault(x => string.Equals(x.Id, itemId, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            var emptyState = CleanCard("APU", "Seleccione una partida valida.");
            hostPanel.Controls.Clear();
            hostPanel.Controls.Add(emptyState);
            hostPanel.ResumeLayout(true);
            return;
        }

        var apu = GetApuByItemId(itemId, createIfMissing: true)!;
        apu.ItemId = item.Id;
        apu.CondicionesLaborales ??= new ApuCondicionesLaboralesRow();
        ApuLaborEngine.SyncCalendarioFromProject(apu.CondicionesLaborales, Project.LaborDaySettings);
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(50) + ScDpi(52) * 3 + 14));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(40) + ScDpi(58) * 4 + 12));
        EnableDoubleBuffer(root);

        var header = CleanCard("APU DE PARTIDA", $"{item.Item} / {item.Descripcion}");
        header.Padding = AppTheme.Pad(12, ScDpi(50), 12, 8);
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 8, RowCount = 3, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(0, 4, 0, 0) };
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

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(0, 6, 0, 0) };
        var btnGuardar     = ApuButton("Guardar APU", AppTheme.Navy, AppTheme.OnPrimary);
        var btnDesdeCub    = ApuButton("Crear desde cubicacion", AppTheme.Blue, AppTheme.OnPrimary);
        var btnEliminar    = ApuButton("Eliminar APU", AppTheme.Red, AppTheme.OnPrimary);
        var btnRefrescar   = ApuButton("Actualizar", AppTheme.PanelSoft, AppTheme.Navy);
        var btnGuardarPlnt = ApuButton("Guardar como plantilla", AppTheme.PanelSoft, AppTheme.Navy);
        actions.Controls.AddRange(new Control[] { btnGuardar, btnDesdeCub, btnEliminar, btnRefrescar, btnGuardarPlnt });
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
        var (laborHost, laborBindings) = BuildApuLaborTab(apu);
        tabs.TabPages.Add(CreateApuTab("Condiciones MO", laborHost));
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
            apu.FechaPrecio = DateTime.TryParse(txtFecha.Text, out DateTime dt) ? dt : DateTime.Today;
            apu.Estado = Convert.ToString(cboEstado.SelectedItem) ?? "OK";
            apu.Recursos = new List<ApuRecursoRow>();
            apu.Recursos.AddRange(ReadApuResourceGrid(gridMat, ApuTipoRecurso.MAT));
            apu.Recursos.AddRange(ReadApuMoGrid(gridMo, apu.ValorHHUf));
            apu.Recursos.AddRange(ReadApuResourceGrid(gridOtros, null));
            ReadLaborBindings(laborBindings, apu);
            ApuLaborEngine.EnsureRendimientoEstimado(apu);
            apu.Estado = GetApuProfessionalStatus(apu);
            if (cboEstado.Items.Contains(apu.Estado)) cboEstado.SelectedItem = apu.Estado;

            Project.Apus.RemoveAll(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            Project.Apus.Add(apu);
            MarkProjectDirty("apu");
            SetStatus($"APU actualizado / {item.Item} / Precio unitario venta {FormatApuUf(CalculateApuSaleUnitUf(apu))}");
            refreshPartidas();
            if (refreshUi) ShowApuEditorForItem(hostPanel, item.Id, refreshPartidas, forceRefresh: true);
            else RenderApuSummary(summaryHost, apu);
        }

        btnGuardar.Click += (_, _) => SaveApu(refreshUi: false);
        btnRefrescar.Click += (_, _) => { SaveApu(refreshUi: false); RenderApuSummary(summaryHost, apu); };
        btnGuardarPlnt.Click += (_, _) =>
        {
            SaveApu(refreshUi: false);
            SaveApuAsTemplate(apu);
        };
        btnEliminar.Click += (_, _) =>
        {
            if (MessageBox.Show("¿Eliminar el APU de esta partida?", "Eliminar APU", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            PushUndoPoint("Eliminar APU profesional");
            Project.Apus.RemoveAll(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            MarkProjectDirty("apu");
            refreshPartidas();
            ShowApuEditorForItem(hostPanel, item.Id, refreshPartidas, forceRefresh: true);
        };
        btnDesdeCub.Click += (_, _) =>
        {
            PushUndoPoint("Crear APU profesional desde cubicacion");
            var nuevo = ApuFromCubicacionService.BuildFromCubicacion(item, Project.Cubicacion, Services.Apu);
            Project.Apus.RemoveAll(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            Project.Apus.Add(nuevo);
            ApuFromCubicacionService.RefreshPricesFromCatalog(
                Project.Apus, Project.Materiales, Project.ProjectInfo.PreciosCongelados);
            MarkProjectDirty("apu");
            refreshPartidas();
            ShowApuEditorForItem(hostPanel, item.Id, refreshPartidas, forceRefresh: true);
        };

        Action livePreview = () => RenderApuSummary(summaryHost, BuildTemporaryApu(apu, txtCantidad, txtRendimiento, txtCuadrilla, txtHh, txtValorHh, txtMerma, txtHerr, txtTransporte, txtImp, txtFuente, txtProveedor, txtFecha, cboEstado, gridMat, gridMo, gridOtros, laborBindings));
        gridMat.CellEndEdit += (_, _) => livePreview();
        gridMo.CellEndEdit += (_, _) => livePreview();
        gridOtros.CellEndEdit += (_, _) => livePreview();
        txtCantidad.TextChanged += (_, _) => livePreview();
        txtHerr.TextChanged += (_, _) => livePreview();
        txtMerma.TextChanged += (_, _) => livePreview();
        txtTransporte.TextChanged += (_, _) => livePreview();
        txtImp.TextChanged += (_, _) => livePreview();

        RenderApuSummary(summaryHost, apu);
        hostPanel.Controls.Clear();
        hostPanel.Controls.Add(root);
        hostPanel.ResumeLayout(true);
    }

    // ── Data access ─────────────────────────────────────────────────────────

    private ApuRow? GetApuByItemId(string itemId, bool createIfMissing)
    {
        var apu = Project.Apus.FirstOrDefault(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
        if (apu != null || !createIfMissing) return apu;
        var item = Project.Itemizado.FirstOrDefault(x => string.Equals(x.Id, itemId, StringComparison.OrdinalIgnoreCase));
        if (item == null) return null;
        apu = _deps.Services.Apu.CrearDesdeItem(item);
        Project.Apus.Add(apu);
        return apu;
    }

    // ── Auto methods ────────────────────────────────────────────────────────

    private (int Creados, int Regenerados, int Omitidos) GenerateApusFromCubicacionBulk()
    {
        var result = ApuFromCubicacionService.GenerateBulk(
            Project.Itemizado, Project.Apus, Project.Cubicacion, Services.Apu);
        ApuFromCubicacionService.RefreshPricesFromCatalog(
            Project.Apus, Project.Materiales, Project.ProjectInfo.PreciosCongelados);
        return result;
    }

    private void RefreshApuPricesFromCatalog(bool notify)
    {
        if (Project.ProjectInfo.PreciosCongelados)
        {
            if (notify)
                ShowToast("Precios congelados",
                    "Este presupuesto tiene precios congelados. Actualiza desde Materiales con revisión antes/después.",
                    ToastKind.Warning);
            return;
        }

        int cambios = ApuFromCubicacionService.RefreshPricesFromCatalog(
            Project.Apus, Project.Materiales, preciosCongelados: false);
        if (notify)
            ShowToast(
                cambios > 0 ? "Precios de APU actualizados" : "APUs ya al dia",
                cambios > 0
                    ? $"{cambios} recursos tomaron el precio vigente del catalogo de materiales."
                    : "Todos los recursos ya tienen el precio vigente del catalogo.",
                ToastKind.Success);
    }

    // ── UI helpers ──────────────────────────────────────────────────────────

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
        var box = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(4, 2, 6, 4), Margin = AppTheme.Pad(0) };
        box.Controls.Add(editor);
        editor.Dock = DockStyle.Bottom;
        editor.Height = ScDpi(26);
        box.Controls.Add(new Label { Text = label, Dock = DockStyle.Top, Height = ScDpi(18), Font = AppTheme.Fonts.Micro(FontStyle.Bold), ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true, UseMnemonic = false });
        table.Controls.Add(box, col, row);
    }

    private TabPage CreateApuTab(string title, Control content)
    {
        var tab = new TabPage(title) { BackColor = AppTheme.Panel, Padding = AppTheme.Pad(AppTheme.SpaceSM) };
        content.Dock = DockStyle.Fill;
        tab.Controls.Add(content);
        return tab;
    }

    private TabPage CreateApuTab(string title, DataGridView grid) => CreateApuTab(title, (Control)grid);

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
        g.Columns.Add("Codigo", "CODIGO");
        g.Columns.Add("Descripcion", "DESCRIPCION");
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
        g.Columns.Add("Descripcion", "DESCRIPCION");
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

    // ── Summary ─────────────────────────────────────────────────────────────

    private void RenderApuSummary(Panel hostPanel, ApuRow apu)
    {
        hostPanel.SuspendLayout();
        hostPanel.Controls.Clear();
        var card = CleanCard("RESUMEN APU PROFESIONAL", "Costo tecnico y politicas comerciales del proyecto");
        card.Padding = AppTheme.Pad(12, ScDpi(40), 12, 8);
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 4, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(4, 4, 4, 4) };
        for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
        card.Controls.Add(grid);
        grid.BringToFront();

        decimal gastosGeneralesPct = Project.ProjectInfo.GastosGeneralesPct;
        decimal utilidadPct = Project.ProjectInfo.UtilidadPct;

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
        grid.Controls.Add(ApuSummaryBox("Factor MO", ApuLaborEngine.FactorCompuesto(apu.CondicionesLaborales), money: false), 2, 3);
        var desv = ApuLaborEngine.DesviacionRendimientoPct(apu.CondicionesLaborales);
        grid.Controls.Add(ApuSummaryBox("Desv. rend.", desv.HasValue ? $"{desv.Value:0.#}%" : "—", money: false), 3, 3);

        hostPanel.Controls.Add(card);
        hostPanel.ResumeLayout(true);
    }

    private Panel ApuSummaryBox(string title, object value, bool money = true)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Margin = AppTheme.Pad(AppTheme.SpaceXS), Padding = AppTheme.Pad(4, 4, 4, 4), BackColor = AppTheme.PanelSoft };
        panel.Paint += (_, e) =>
        {
            AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        };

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

    // ── Calculation ─────────────────────────────────────────────────────────

    private ApuRow BuildTemporaryApu(ApuRow baseApu, TextBox txtCantidad, TextBox txtRendimiento, TextBox txtCuadrilla, TextBox txtHh, TextBox txtValorHh, TextBox txtMerma, TextBox txtHerr, TextBox txtTransporte, TextBox txtImp, TextBox txtFuente, TextBox txtProveedor, TextBox txtFecha, ComboBox cboEstado, DataGridView gridMat, DataGridView gridMo, DataGridView gridOtros, ApuLaborBindings? laborBindings)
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
            Estado = Convert.ToString(cboEstado.SelectedItem) ?? "OK",
            CondicionesLaborales = baseApu.CondicionesLaborales ?? new ApuCondicionesLaboralesRow()
        };
        tmp.Recursos.AddRange(ReadApuResourceGrid(gridMat, ApuTipoRecurso.MAT));
        tmp.Recursos.AddRange(ReadApuMoGrid(gridMo, tmp.ValorHHUf));
        tmp.Recursos.AddRange(ReadApuResourceGrid(gridOtros, null));
        if (laborBindings != null) ReadLaborBindings(laborBindings, tmp);
        return tmp;
    }

    private decimal CalculateApuSaleUnitUf(ApuRow apu)
        => ApuFromCubicacionService.CalculateSaleUnitUf(
            apu,
            Project.ProjectInfo.GastosGeneralesPct,
            Project.ProjectInfo.UtilidadPct);

    private string GetApuProfessionalStatus(ApuRow? apu)
        => ApuFromCubicacionService.GetProfessionalStatus(apu);

    // ── Formatting ──────────────────────────────────────────────────────────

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

    // ── Infrastructure helpers ──────────────────────────────────────────────

    private Panel CleanCard(string title, string subtitle = "")
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };
        p.Paint += (_, e) =>
        {
            AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, p.Width - 1, p.Height - 1), AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };

        var lbl = new Label
        {
            Text = title,
            Location = new Point(18, 14),
            AutoSize = false,
            Size = new Size(320, 22),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            AutoEllipsis = true
        };
        p.Controls.Add(lbl);

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle,
                Location = new Point(18, 36),
                AutoSize = false,
                Size = new Size(320, 18),
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted,
                BackColor = AppTheme.Panel,
                AutoEllipsis = true
            };
            p.Controls.Add(sub);
            p.Resize += (_, _) =>
            {
                lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
                sub.Width = Math.Max(80, p.ClientSize.Width - 36);
            };
        }
        else
        {
            p.Resize += (_, _) => lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
        }
        return p;
    }

    private DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderSoft,
            ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            Font = AppTheme.Fonts.Table(),
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };

        g.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersDefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;

        g.DefaultCellStyle.BackColor = AppTheme.Panel;
        g.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        g.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.AlternatingRowsDefaultCellStyle.BackColor = AppTheme.GridAlt;

        return g;
    }

    private Button ActionButton(string text, Color back, Color fore, int width)
    {
        return new Button
        {
            Text = text,
            Width = width,
            Height = 30,
            BackColor = back,
            ForeColor = fore,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter
        };
    }

    private static void EnableDoubleBuffer(Control control)
    {
        try
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(control, true, null);
        }
        catch { }
    }

    // ── Excel paste ─────────────────────────────────────────────────────────

    private void InstallExcelPasteHook(DataGridView grid, Action? afterPaste = null)
    {
        grid.KeyDown += (_, e) =>
        {
            if (!e.Control || e.KeyCode != Keys.V) return;
            if (grid.CurrentCell == null || grid.IsCurrentCellInEditMode) return;

            try
            {
                if (!Clipboard.ContainsText()) return;
                string text = Clipboard.GetText();
                if (DoCellPaste(grid, text, afterPaste))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            }
            catch (Exception ex)
            {
                _deps.Host.ReportError(ex, "Pegado multi-celda");
            }
        };
    }

    private bool DoCellPaste(DataGridView grid, string text, Action? afterPaste = null)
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
            string suffix = skipped > 0 ? $" · {skipped} celdas omitidas" : "";
            ShowToast("Pegado Excel", $"{pasted} celdas pegadas{suffix}", ToastKind.Success);
        }

        return pasted > 0;
    }

    private void InstallApuResourceGridPasteHook(DataGridView grid, bool includeTipo)
    {
        InstallExcelPasteHook(grid, () => UpdateApuGridTotals(grid, includeTipo));
    }

    private void InstallApuMoGridPasteHook(DataGridView grid)
    {
        InstallExcelPasteHook(grid, () => UpdateApuMoGridTotals(grid));
    }

    // ── Plantillas APU ──────────────────────────────────────────────────────

    private ApuTemplateRow? PickApuTemplate()
    {
        var templates = Services.Templates.GetAll();
        if (templates.Count == 0)
        {
            ShowToast("Biblioteca vacía", "No hay plantillas guardadas. Guarde un APU como plantilla primero.", ToastKind.Info);
            return null;
        }

        ApuTemplateRow? selected = null;
        var dlg = new Form
        {
            Text = "Cargar plantilla APU",
            Size = new System.Drawing.Size(540, 420),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Font = AppTheme.Fonts.Body(),
            BackColor = AppTheme.Panel
        };

        var txtSearch = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Buscar plantilla…", Font = AppTheme.Fonts.Body(), Margin = AppTheme.Pad(8) };
        var lstTemplates = new ListBox { Dock = DockStyle.Fill, Font = AppTheme.Fonts.Body(), BackColor = AppTheme.PanelSoft };
        var btnOk     = new Button { Text = "Cargar", DialogResult = DialogResult.OK, Width = 100, Height = 34, BackColor = AppTheme.Navy, ForeColor = AppTheme.OnPrimary, FlatStyle = FlatStyle.Flat };
        var btnCancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = 100, Height = 34, FlatStyle = FlatStyle.Flat };

        var pnlButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8) };
        pnlButtons.Controls.AddRange(new Control[] { btnOk, btnCancel });

        void PopulateList(string filter)
        {
            lstTemplates.Items.Clear();
            var results = string.IsNullOrWhiteSpace(filter) ? templates : (IReadOnlyList<ApuTemplateRow>)Services.Templates.Search(filter);
            foreach (var t in results)
                lstTemplates.Items.Add($"{(string.IsNullOrWhiteSpace(t.Categoria) ? "" : t.Categoria + " · ")}{t.Nombre}  [{t.Unidad}]");
            lstTemplates.Tag = results;
        }
        PopulateList("");

        txtSearch.TextChanged += (_, _) => PopulateList(txtSearch.Text);
        lstTemplates.DoubleClick += (_, _) => { if (lstTemplates.SelectedIndex >= 0) dlg.DialogResult = DialogResult.OK; };

        var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8) };
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.Controls.Add(txtSearch, 0, 0);
        content.Controls.Add(lstTemplates, 0, 1);
        dlg.Controls.Add(content);
        dlg.Controls.Add(pnlButtons);
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(ParentForm) == DialogResult.OK && lstTemplates.SelectedIndex >= 0)
        {
            var list = (IReadOnlyList<ApuTemplateRow>)lstTemplates.Tag!;
            if (lstTemplates.SelectedIndex < list.Count)
                selected = list[lstTemplates.SelectedIndex];
        }
        dlg.Dispose();
        return selected;
    }

    private static void ApplyTemplateToApu(ApuRow apu, ApuTemplateRow template)
    {
        var opts = new System.Text.Json.JsonSerializerOptions
        {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };
        try
        {
            var recursos = System.Text.Json.JsonSerializer.Deserialize<List<ApuRecursoRow>>(template.JsonRecursos, opts);
            apu.Recursos = recursos ?? new List<ApuRecursoRow>();
        }
        catch
        {
            apu.Recursos = new List<ApuRecursoRow>();
        }
    }

    private void SaveApuAsTemplate(ApuRow apu)
    {
        string defaultName = string.IsNullOrWhiteSpace(apu.Descripcion) ? "Nueva plantilla" : apu.Descripcion;
        var dlg = new Form
        {
            Text = "Guardar como plantilla",
            Size = new System.Drawing.Size(440, 230),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            Font = AppTheme.Fonts.Body(),
            BackColor = AppTheme.Panel
        };

        var txtNombre    = new TextBox { Dock = DockStyle.Fill, Text = defaultName, Font = AppTheme.Fonts.Body() };
        var txtCategoria = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Ej: Alumbrado, Fuerza, TTEE…", Font = AppTheme.Fonts.Body() };
        var btnOk     = new Button { Text = "Guardar", DialogResult = DialogResult.OK, Width = 100, Height = 34, BackColor = AppTheme.Navy, ForeColor = AppTheme.OnPrimary, FlatStyle = FlatStyle.Flat };
        var btnCancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Width = 100, Height = 34, FlatStyle = FlatStyle.Flat };

        var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = AppTheme.Pad(16) };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        form.Controls.Add(new Label { Text = "Nombre", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, 0);
        form.Controls.Add(txtNombre, 1, 0);
        form.Controls.Add(new Label { Text = "Categoría", Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, 1);
        form.Controls.Add(txtCategoria, 1, 1);

        var pnlButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8) };
        pnlButtons.Controls.AddRange(new Control[] { btnOk, btnCancel });

        dlg.Controls.Add(form);
        dlg.Controls.Add(pnlButtons);
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(ParentForm) != DialogResult.OK)
        {
            dlg.Dispose();
            return;
        }

        string nombre    = txtNombre.Text.Trim();
        string categoria = txtCategoria.Text.Trim();
        dlg.Dispose();

        if (string.IsNullOrWhiteSpace(nombre))
        {
            ShowToast("Nombre requerido", "Ingrese un nombre para la plantilla.", ToastKind.Warning);
            return;
        }

        var opts = new System.Text.Json.JsonSerializerOptions
        {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };
        var template = new ApuTemplateRow
        {
            Nombre       = nombre,
            Categoria    = categoria,
            Descripcion  = apu.Descripcion,
            Unidad       = apu.Unidad,
            JsonRecursos = System.Text.Json.JsonSerializer.Serialize(apu.Recursos, opts)
        };
        Services.Templates.Save(template);
        ShowToast("Plantilla guardada", $"'{nombre}' quedó disponible en la biblioteca global.", ToastKind.Success);
    }
}

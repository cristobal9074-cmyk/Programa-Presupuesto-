using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private DataGridView gridOrdenesCambio = new();
    private DataGridView gridOrdenCambioDetalle = new();
    private Label lblOrdenCambioResumen = new();

    private sealed class OcPartidaOption
    {
        public ItemizadoRow Item { get; }
        public OcPartidaOption(ItemizadoRow item) => Item = item;
        public override string ToString()
        {
            string code = string.IsNullOrWhiteSpace(Item.Item) ? Item.Id : Item.Item;
            string desc = string.IsNullOrWhiteSpace(Item.Descripcion) ? "Partida sin descripción" : Item.Descripcion;
            return $"{code} · {desc}";
        }
    }

    private void ShowOrdenesCambio()
    {
        RecalculateAllChangeOrders();

        var card = CleanCard("GESTIÓN DE CAMBIOS / ÓRDENES DE CAMBIO", "Control de adicionales sobre presupuesto aprobado: número OC, estado, partidas afectadas y delta de costo");
        workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.White,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 54F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));
        card.Controls.Add(root);
        root.BringToFront();

        lblOrdenCambioResumen = new Label
        {
            Dock = DockStyle.Fill,
            Text = BuildOrdenesCambioResumenText(),
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.White
        };
        root.Controls.Add(lblOrdenCambioResumen, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.White,
            Padding = AppTheme.Pad(0, 4, 0, 4)
        };
        var nueva = ActionButton("+ Nueva OC", AppTheme.Navy, Color.White, 130);
        var agregar = ActionButton("+ Partida cambiada", Color.White, AppTheme.Navy, 170);
        var editarLinea = ActionButton("Editar línea", Color.White, AppTheme.Navy, 120);
        var estado = ActionButton("Cambiar estado", Color.White, AppTheme.Navy, 145);
        var eliminar = ActionButton("Eliminar", Color.White, AppTheme.Red, 105);
        var refrescar = ActionButton("Recalcular", Color.White, AppTheme.Navy, 120);
        nueva.Click += (_, _) => CreateChangeOrderDialog();
        agregar.Click += (_, _) => AddOrEditChangeOrderLineDialog(SelectedChangeOrder(), null);
        editarLinea.Click += (_, _) => AddOrEditChangeOrderLineDialog(SelectedChangeOrder(), SelectedChangeOrderLine());
        estado.Click += (_, _) => ChangeSelectedChangeOrderStatusDialog();
        eliminar.Click += (_, _) => DeleteSelectedChangeOrderOrLine();
        refrescar.Click += (_, _) => { RecalculateAllChangeOrders(); RefreshOrdenesCambioViews(); };
        actions.Controls.Add(nueva);
        actions.Controls.Add(agregar);
        actions.Controls.Add(editarLinea);
        actions.Controls.Add(estado);
        actions.Controls.Add(eliminar);
        actions.Controls.Add(refrescar);
        root.Controls.Add(actions, 0, 1);

        gridOrdenesCambio = MakeGrid();
        gridOrdenesCambio.Dock = DockStyle.Fill;
        gridOrdenesCambio.ReadOnly = true;
        gridOrdenesCambio.AllowUserToAddRows = false;
        gridOrdenesCambio.AllowUserToDeleteRows = false;
        gridOrdenesCambio.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        gridOrdenesCambio.MultiSelect = false;
        gridOrdenesCambio.Columns.Add("Numero", "OC");
        gridOrdenesCambio.Columns.Add("Estado", "ESTADO");
        gridOrdenesCambio.Columns.Add("Titulo", "TÍTULO");
        gridOrdenesCambio.Columns.Add("Lineas", "PARTIDAS");
        gridOrdenesCambio.Columns.Add("DeltaCosto", "DELTA COSTO UF");
        gridOrdenesCambio.Columns.Add("DeltaVenta", "DELTA VENTA UF");
        gridOrdenesCambio.Columns.Add("Fecha", "FECHA");
        gridOrdenesCambio.Columns.Add("Id", "ID");
        gridOrdenesCambio.Columns[0].Width = 90;
        gridOrdenesCambio.Columns[1].Width = 120;
        gridOrdenesCambio.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        gridOrdenesCambio.Columns[3].Width = 85;
        gridOrdenesCambio.Columns[4].Width = 135;
        gridOrdenesCambio.Columns[5].Width = 135;
        gridOrdenesCambio.Columns[6].Width = 135;
        gridOrdenesCambio.Columns[7].Visible = false;
        gridOrdenesCambio.SelectionChanged += (_, _) => RefreshOrdenCambioDetalleGrid();
        gridOrdenesCambio.CellDoubleClick += (_, _) => ChangeSelectedChangeOrderStatusDialog();
        root.Controls.Add(gridOrdenesCambio, 0, 2);

        gridOrdenCambioDetalle = MakeGrid();
        gridOrdenCambioDetalle.Dock = DockStyle.Fill;
        gridOrdenCambioDetalle.ReadOnly = true;
        gridOrdenCambioDetalle.AllowUserToAddRows = false;
        gridOrdenCambioDetalle.AllowUserToDeleteRows = false;
        gridOrdenCambioDetalle.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        gridOrdenCambioDetalle.MultiSelect = false;
        gridOrdenCambioDetalle.Columns.Add("Item", "ÍTEM");
        gridOrdenCambioDetalle.Columns.Add("Descripcion", "PARTIDA CAMBIADA");
        gridOrdenCambioDetalle.Columns.Add("Tipo", "TIPO");
        gridOrdenCambioDetalle.Columns.Add("Base", "COSTO BASE UF");
        gridOrdenCambioDetalle.Columns.Add("Delta", "DELTA UF");
        gridOrdenCambioDetalle.Columns.Add("Nuevo", "COSTO NUEVO UF");
        gridOrdenCambioDetalle.Columns.Add("Nota", "NOTA");
        gridOrdenCambioDetalle.Columns.Add("Id", "ID");
        gridOrdenCambioDetalle.Columns[0].Width = 100;
        gridOrdenCambioDetalle.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        gridOrdenCambioDetalle.Columns[2].Width = 130;
        gridOrdenCambioDetalle.Columns[3].Width = 120;
        gridOrdenCambioDetalle.Columns[4].Width = 105;
        gridOrdenCambioDetalle.Columns[5].Width = 120;
        gridOrdenCambioDetalle.Columns[6].Width = 260;
        gridOrdenCambioDetalle.Columns[7].Visible = false;
        gridOrdenCambioDetalle.CellDoubleClick += (_, _) => AddOrEditChangeOrderLineDialog(SelectedChangeOrder(), SelectedChangeOrderLine());
        root.Controls.Add(gridOrdenCambioDetalle, 0, 3);

        RefreshOrdenesCambioViews();
    }

    private string BuildOrdenesCambioResumenText()
    {
        int total = OrdenesCambio.Count;
        int aprobadas = OrdenesCambio.Count(x => NormalizeChangeOrderStatus(x.Estado) == "Aprobada");
        int pendientes = OrdenesCambio.Count(x => NormalizeChangeOrderStatus(x.Estado) is "Borrador" or "En revisión" or "Enviada");
        decimal deltaCosto = OrdenesCambio.Sum(x => x.DeltaCostoUf);
        decimal deltaVentaAprobada = OrdenesCambio.Where(x => NormalizeChangeOrderStatus(x.Estado) == "Aprobada").Sum(x => x.DeltaVentaUf);

        return $"Estado presupuesto: {currentBudgetStatus}  ·  OC totales: {total:N0}  ·  Pendientes: {pendientes:N0}  ·  Aprobadas: {aprobadas:N0}\n" +
               $"Delta costo total: {deltaCosto:N3} UF  ·  Delta venta aprobado: {deltaVentaAprobada:N3} UF  ·  Las OC quedan guardadas en el proyecto y salen en Excel/PDF.";
    }

    private void RefreshOrdenesCambioViews()
    {
        RecalculateAllChangeOrders();
        RefreshOrdenesCambioGrid();
        RefreshOrdenCambioDetalleGrid();
        if (lblOrdenCambioResumen != null && !lblOrdenCambioResumen.IsDisposed)
            lblOrdenCambioResumen.Text = BuildOrdenesCambioResumenText();
        UpdateBudgetStatusBar();
    }

    private void RefreshOrdenesCambioGrid()
    {
        if (gridOrdenesCambio == null || gridOrdenesCambio.IsDisposed) return;
        string selectedId = SelectedChangeOrder()?.Id ?? "";
        gridOrdenesCambio.Rows.Clear();

        foreach (var oc in OrdenesCambio.OrderByDescending(x => x.FechaCreacion))
        {
            int idx = gridOrdenesCambio.Rows.Add(
                oc.Numero,
                NormalizeChangeOrderStatus(oc.Estado),
                oc.Titulo,
                oc.Lineas?.Count ?? 0,
                oc.DeltaCostoUf.ToString("N3"),
                oc.DeltaVentaUf.ToString("N3"),
                oc.FechaCreacion == default ? "Sin fecha" : oc.FechaCreacion.ToString("dd/MM/yyyy HH:mm"),
                oc.Id);
            gridOrdenesCambio.Rows[idx].Cells[1].Style.ForeColor = ChangeOrderStatusColor(oc.Estado);
            gridOrdenesCambio.Rows[idx].Cells[1].Style.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
            if (oc.DeltaVentaUf < 0)
                gridOrdenesCambio.Rows[idx].Cells[5].Style.ForeColor = AppTheme.Red;
            else if (oc.DeltaVentaUf > 0)
                gridOrdenesCambio.Rows[idx].Cells[5].Style.ForeColor = AppTheme.Green;
        }

        if (!string.IsNullOrWhiteSpace(selectedId))
        {
            foreach (DataGridViewRow row in gridOrdenesCambio.Rows)
            {
                if (Convert.ToString(row.Cells["Id"].Value) == selectedId)
                {
                    row.Selected = true;
                    gridOrdenesCambio.CurrentCell = row.Cells[0];
                    break;
                }
            }
        }
    }

    private void RefreshOrdenCambioDetalleGrid()
    {
        if (gridOrdenCambioDetalle == null || gridOrdenCambioDetalle.IsDisposed) return;
        gridOrdenCambioDetalle.Rows.Clear();
        var oc = SelectedChangeOrder();
        if (oc == null) return;

        foreach (var line in (oc.Lineas ?? new List<ChangeOrderLineRow>()).OrderBy(x => x.Item).ThenBy(x => x.DescripcionPartida))
        {
            int idx = gridOrdenCambioDetalle.Rows.Add(
                string.IsNullOrWhiteSpace(line.Item) ? "—" : line.Item,
                line.DescripcionPartida,
                line.TipoCambio,
                line.CostoBaseUf.ToString("N3"),
                line.DeltaCostoUf.ToString("N3"),
                line.CostoNuevoUf.ToString("N3"),
                line.Nota,
                line.Id);
            if (line.DeltaCostoUf < 0)
                gridOrdenCambioDetalle.Rows[idx].Cells[4].Style.ForeColor = AppTheme.Red;
            else if (line.DeltaCostoUf > 0)
                gridOrdenCambioDetalle.Rows[idx].Cells[4].Style.ForeColor = AppTheme.Green;
        }
    }

    private ChangeOrderRow? SelectedChangeOrder()
    {
        if (gridOrdenesCambio?.CurrentRow == null) return OrdenesCambio.OrderByDescending(x => x.FechaCreacion).FirstOrDefault();
        string id = Convert.ToString(gridOrdenesCambio.CurrentRow.Cells["Id"].Value) ?? "";
        return OrdenesCambio.FirstOrDefault(x => x.Id == id) ?? OrdenesCambio.OrderByDescending(x => x.FechaCreacion).FirstOrDefault();
    }

    private ChangeOrderLineRow? SelectedChangeOrderLine()
    {
        var oc = SelectedChangeOrder();
        if (oc == null || gridOrdenCambioDetalle?.CurrentRow == null) return null;
        string id = Convert.ToString(gridOrdenCambioDetalle.CurrentRow.Cells["Id"].Value) ?? "";
        return oc.Lineas.FirstOrDefault(x => x.Id == id);
    }

    private void CreateChangeOrderDialog()
    {
        if (!string.Equals(NormalizeBudgetStatus(currentBudgetStatus), "Aprobado", StringComparison.OrdinalIgnoreCase))
        {
            var resp = MessageBox.Show(
                "El flujo formal de OC se recomienda sobre un presupuesto APROBADO.\n\nPuedes crear la OC igual como borrador, pero quedará registrada con el estado actual del presupuesto.\n\n¿Crear OC de todos modos?",
                "Crear orden de cambio",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (resp != DialogResult.Yes) return;
        }

        var cost = GetCostBreakdown();
        string numero = NextChangeOrderNumber();

        using var form = new Form
        {
            Text = "Nueva orden de cambio",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(620, 390),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = Color.White
        };

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        form.Controls.Add(table);

        Label L(string text) => new Label { Dock = DockStyle.Fill, Text = text, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        var txtNumero = new MaterialTextBox { Dock = DockStyle.Fill, Text = numero, BorderStyle = BorderStyle.None, MaxLength = 30 };
        var txtTitulo = new MaterialTextBox { Dock = DockStyle.Fill, Text = "Cambio de obra", BorderStyle = BorderStyle.None, MaxLength = 120 };
        var txtNota = new TextBox { Dock = DockStyle.Fill, Multiline = true, BorderStyle = BorderStyle.FixedSingle, Text = "Indicar motivo, instrucción de terreno, RFI, plano revisado o solicitud del cliente.", Font = AppTheme.Fonts.Body() };
        var lblBase = new Label { Dock = DockStyle.Fill, Text = $"Base: {FormatMoneyFromUf(cost.Venta)} · Estado presupuesto: {currentBudgetStatus}", ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.Body(), TextAlign = ContentAlignment.MiddleLeft };

        table.Controls.Add(L("Número OC"), 0, 0); table.Controls.Add(txtNumero, 1, 0);
        table.Controls.Add(L("Título"), 0, 1); table.Controls.Add(txtTitulo, 1, 1);
        table.Controls.Add(L("Presupuesto base"), 0, 2); table.Controls.Add(lblBase, 1, 2);
        table.Controls.Add(L("Nota inicial"), 0, 3);
        table.Controls.Add(txtNota, 1, 3);
        table.SetRowSpan(txtNota, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White, WrapContents = false, Padding = AppTheme.Pad(0, 8, 0, 0) };
        var ok = ActionButton("Crear OC", AppTheme.Navy, Color.White, 110);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
        ok.Click += (_, _) => { form.DialogResult = DialogResult.OK; form.Close(); };
        cancel.Click += (_, _) => { form.DialogResult = DialogResult.Cancel; form.Close(); };
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
        table.Controls.Add(buttons, 0, 5); table.SetColumnSpan(buttons, 2);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(this) != DialogResult.OK) return;

        string cleanNumber = string.IsNullOrWhiteSpace(txtNumero.Text) ? numero : txtNumero.Text.Trim();
        if (OrdenesCambio.Any(x => string.Equals(x.Numero, cleanNumber, StringComparison.OrdinalIgnoreCase)))
            cleanNumber = NextChangeOrderNumber();

        PushUndoPoint("Crear orden de cambio");
        var oc = new ChangeOrderRow
        {
            Numero = cleanNumber,
            Titulo = string.IsNullOrWhiteSpace(txtTitulo.Text) ? "Orden de cambio" : txtTitulo.Text.Trim(),
            Estado = "Borrador",
            FechaCreacion = DateTime.Now,
            FechaModificacion = DateTime.Now,
            CreadoPor = UserDisplayName(),
            PresupuestoBaseEstado = currentBudgetStatus,
            PresupuestoBaseFecha = projectModifiedAt == default ? DateTime.Now : projectModifiedAt,
            CostoBaseUf = cost.Directo,
            VentaBaseUf = cost.Venta,
            GastosGeneralesPct = gastosGeneralesPct,
            UtilidadPct = utilidadPct,
            Nota = txtNota.Text.Trim()
        };
        oc.Historial.Add(new ChangeOrderHistoryRow
        {
            EstadoAnterior = "",
            EstadoNuevo = "Borrador",
            Fecha = DateTime.Now,
            Usuario = UserDisplayName(),
            Nota = "Creación de orden de cambio. " + oc.Nota
        });
        OrdenesCambio.Add(oc);
        MarkProjectDirty("ordenes_cambio");
        RefreshOrdenesCambioViews();
        status.Text = $"OC creada: {oc.Numero}";
    }

    private void AddOrEditChangeOrderLineDialog(ChangeOrderRow? oc, ChangeOrderLineRow? existing)
    {
        if (oc == null)
        {
            MessageBox.Show("Primero crea o selecciona una orden de cambio.", "Orden de cambio", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var partidas = Itemizado.Where(x => !x.EsTitulo).Select(x => new OcPartidaOption(x)).ToList();
        if (partidas.Count == 0)
        {
            MessageBox.Show("No hay partidas en el itemizado para asociar a la OC.", "Orden de cambio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var form = new Form
        {
            Text = existing == null ? "Agregar partida cambiada" : "Editar partida cambiada",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(720, 510),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = Color.White
        };

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 10, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 8; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        form.Controls.Add(table);

        Label L(string text) => new Label { Dock = DockStyle.Fill, Text = text, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        var cboPartida = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboPartida.Items.AddRange(partidas.Cast<object>().ToArray());
        var cboTipo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboTipo.Items.AddRange(new object[] { "Modificación", "Adición", "Eliminación", "Reubicación", "Cambio de especificación" });
        var txtCantBase = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ReadOnly = true };
        var txtCantNueva = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None };
        var txtCostoBase = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ReadOnly = true };
        var txtDelta = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None };
        var txtCostoNuevo = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None };
        var txtNota = new TextBox { Dock = DockStyle.Fill, Multiline = true, BorderStyle = BorderStyle.FixedSingle, Font = AppTheme.Fonts.Body() };

        table.Controls.Add(L("Partida"), 0, 0); table.Controls.Add(cboPartida, 1, 0);
        table.Controls.Add(L("Tipo de cambio"), 0, 1); table.Controls.Add(cboTipo, 1, 1);
        table.Controls.Add(L("Cantidad base"), 0, 2); table.Controls.Add(txtCantBase, 1, 2);
        table.Controls.Add(L("Cantidad nueva"), 0, 3); table.Controls.Add(txtCantNueva, 1, 3);
        table.Controls.Add(L("Costo base UF"), 0, 4); table.Controls.Add(txtCostoBase, 1, 4);
        table.Controls.Add(L("Delta costo UF"), 0, 5); table.Controls.Add(txtDelta, 1, 5);
        table.Controls.Add(L("Costo nuevo UF"), 0, 6); table.Controls.Add(txtCostoNuevo, 1, 6);
        table.Controls.Add(L("Nota / respaldo"), 0, 7); table.Controls.Add(txtNota, 1, 7); table.SetRowSpan(txtNota, 2);

        void LoadPartidaValues(ItemizadoRow item)
        {
            decimal qty = item.Cantidad;
            decimal baseCost = Cubicacion.Where(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase)).Sum(x => x.UfTotal);
            txtCantBase.Text = qty.ToString("N3");
            if (string.IsNullOrWhiteSpace(txtCantNueva.Text)) txtCantNueva.Text = qty.ToString("N3");
            txtCostoBase.Text = baseCost.ToString("N3");
            if (string.IsNullOrWhiteSpace(txtDelta.Text)) txtDelta.Text = "0";
            if (string.IsNullOrWhiteSpace(txtCostoNuevo.Text)) txtCostoNuevo.Text = baseCost.ToString("N3");
        }

        cboPartida.SelectedIndexChanged += (_, _) =>
        {
            if (cboPartida.SelectedItem is OcPartidaOption opt)
                LoadPartidaValues(opt.Item);
        };
        txtDelta.TextChanged += (_, _) =>
        {
            decimal baseCost = ParseDecimal(txtCostoBase.Text);
            decimal delta = ParseDecimal(txtDelta.Text);
            txtCostoNuevo.Text = (baseCost + delta).ToString("N3");
        };

        if (existing != null)
        {
            var match = partidas.FirstOrDefault(x => x.Item.Id == existing.ItemId) ?? partidas.FirstOrDefault();
            cboPartida.SelectedItem = match;
            cboTipo.SelectedItem = existing.TipoCambio;
            if (cboTipo.SelectedIndex < 0) cboTipo.SelectedIndex = 0;
            txtCantBase.Text = existing.CantidadBase.ToString("N3");
            txtCantNueva.Text = existing.CantidadNueva.ToString("N3");
            txtCostoBase.Text = existing.CostoBaseUf.ToString("N3");
            txtDelta.Text = existing.DeltaCostoUf.ToString("N3");
            txtCostoNuevo.Text = existing.CostoNuevoUf.ToString("N3");
            txtNota.Text = existing.Nota;
        }
        else
        {
            cboPartida.SelectedIndex = 0;
            cboTipo.SelectedIndex = 0;
        }

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White, WrapContents = false, Padding = AppTheme.Pad(0, 8, 0, 0) };
        var ok = ActionButton("Guardar línea", AppTheme.Navy, Color.White, 130);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
        ok.Click += (_, _) => { form.DialogResult = DialogResult.OK; form.Close(); };
        cancel.Click += (_, _) => { form.DialogResult = DialogResult.Cancel; form.Close(); };
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
        table.Controls.Add(buttons, 0, 9); table.SetColumnSpan(buttons, 2);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(this) != DialogResult.OK) return;
        if (cboPartida.SelectedItem is not OcPartidaOption selected) return;

        decimal baseUf = ParseDecimal(txtCostoBase.Text);
        decimal deltaUf = ParseDecimal(txtDelta.Text);
        decimal nuevoUf = ParseDecimal(txtCostoNuevo.Text);
        if (Math.Abs((double)nuevoUf) > 0.0001 && Math.Abs((double)(nuevoUf - baseUf - deltaUf)) > 0.01)
            deltaUf = nuevoUf - baseUf;
        else
            nuevoUf = baseUf + deltaUf;

        PushUndoPoint(existing == null ? "Agregar línea OC" : "Editar línea OC");
        var line = existing ?? new ChangeOrderLineRow();
        line.ItemId = selected.Item.Id;
        line.Item = string.IsNullOrWhiteSpace(selected.Item.Item) ? selected.Item.Id : selected.Item.Item;
        line.DescripcionPartida = selected.Item.Descripcion;
        line.TipoCambio = Convert.ToString(cboTipo.SelectedItem) ?? "Modificación";
        line.CantidadBase = ParseDecimal(txtCantBase.Text);
        line.CantidadNueva = ParseDecimal(txtCantNueva.Text);
        line.CostoBaseUf = baseUf;
        line.CostoNuevoUf = nuevoUf;
        line.DeltaCostoUf = deltaUf;
        line.Nota = txtNota.Text.Trim();

        if (existing == null)
            oc.Lineas.Add(line);

        oc.FechaModificacion = DateTime.Now;
        RecalculateChangeOrder(oc);
        MarkProjectDirty("ordenes_cambio");
        RefreshOrdenesCambioViews();
        status.Text = $"{oc.Numero}: línea actualizada.";
    }

    private void ChangeSelectedChangeOrderStatusDialog()
    {
        var oc = SelectedChangeOrder();
        if (oc == null)
        {
            MessageBox.Show("Selecciona una OC para cambiar su estado.", "Orden de cambio", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var form = new Form
        {
            Text = "Cambiar estado OC",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(600, 380),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = Color.White
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        form.Controls.Add(layout);

        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"{oc.Numero} · {oc.Titulo}", ForeColor = AppTheme.Navy, Font = AppTheme.Fonts.Title(FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var cbo = new ComboBox { Dock = DockStyle.Left, Width = 230, DropDownStyle = ComboBoxStyle.DropDownList };
        cbo.Items.AddRange(ChangeOrderStatuses().Cast<object>().ToArray());
        cbo.SelectedItem = NormalizeChangeOrderStatus(oc.Estado);
        if (cbo.SelectedIndex < 0) cbo.SelectedIndex = 0;
        layout.Controls.Add(cbo, 0, 1);
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Nota del cambio de estado", ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.Body(FontStyle.Bold), TextAlign = ContentAlignment.BottomLeft }, 0, 2);
        var txtNota = new TextBox { Dock = DockStyle.Fill, Multiline = true, BorderStyle = BorderStyle.FixedSingle, Text = $"Cambio de estado desde {NormalizeChangeOrderStatus(oc.Estado)}.", Font = AppTheme.Fonts.Body() };
        layout.Controls.Add(txtNota, 0, 3);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White, WrapContents = false, Padding = AppTheme.Pad(0, 8, 0, 0) };
        var ok = ActionButton("Guardar estado", AppTheme.Navy, Color.White, 140);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
        ok.Click += (_, _) => { form.DialogResult = DialogResult.OK; form.Close(); };
        cancel.Click += (_, _) => { form.DialogResult = DialogResult.Cancel; form.Close(); };
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 4);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(this) != DialogResult.OK) return;
        string next = NormalizeChangeOrderStatus(Convert.ToString(cbo.SelectedItem));
        if (string.Equals(next, NormalizeChangeOrderStatus(oc.Estado), StringComparison.OrdinalIgnoreCase)) return;

        PushUndoPoint("Cambiar estado OC");
        string previous = NormalizeChangeOrderStatus(oc.Estado);
        oc.Estado = next;
        oc.FechaModificacion = DateTime.Now;
        oc.Historial.Add(new ChangeOrderHistoryRow
        {
            EstadoAnterior = previous,
            EstadoNuevo = next,
            Fecha = DateTime.Now,
            Usuario = UserDisplayName(),
            Nota = string.IsNullOrWhiteSpace(txtNota.Text) ? "Sin nota registrada." : txtNota.Text.Trim()
        });
        MarkProjectDirty("ordenes_cambio");
        RefreshOrdenesCambioViews();
        status.Text = $"{oc.Numero}: estado {next}.";
    }

    private void DeleteSelectedChangeOrderOrLine()
    {
        var oc = SelectedChangeOrder();
        if (oc == null) return;
        var line = SelectedChangeOrderLine();

        if (line != null && gridOrdenCambioDetalle.Focused)
        {
            if (MessageBox.Show("¿Eliminar la partida cambiada seleccionada?", "Eliminar línea OC", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            PushUndoPoint("Eliminar línea OC");
            oc.Lineas.Remove(line);
            oc.FechaModificacion = DateTime.Now;
            RecalculateChangeOrder(oc);
        }
        else
        {
            if (MessageBox.Show($"¿Eliminar la orden de cambio {oc.Numero}?", "Eliminar OC", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            PushUndoPoint("Eliminar OC");
            OrdenesCambio.Remove(oc);
        }

        MarkProjectDirty("ordenes_cambio");
        RefreshOrdenesCambioViews();
    }

    private string[] ChangeOrderStatuses()
    {
        return new[] { "Borrador", "En revisión", "Enviada", "Aprobada", "Rechazada" };
    }

    private string NormalizeChangeOrderStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return "Borrador";
        string normalized = RemoveAccents(status.Trim()).ToUpperInvariant();
        if (normalized.Contains("RECHAZ")) return "Rechazada";
        if (normalized.Contains("APROB")) return "Aprobada";
        if (normalized.Contains("ENVIA")) return "Enviada";
        if (normalized.Contains("REVISION") || normalized.Contains("REVIS")) return "En revisión";
        return "Borrador";
    }

    private Color ChangeOrderStatusColor(string status)
    {
        return NormalizeChangeOrderStatus(status) switch
        {
            "Aprobada" => AppTheme.Green,
            "Rechazada" => AppTheme.Red,
            "Enviada" => AppTheme.Blue,
            "En revisión" => AppTheme.Orange,
            _ => AppTheme.Muted
        };
    }

    private string NextChangeOrderNumber()
    {
        int max = 0;
        foreach (var oc in OrdenesCambio)
        {
            string number = oc.Numero ?? "";
            var digits = new string(number.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, out int n)) max = Math.Max(max, n);
        }
        return $"OC-{max + 1:000}";
    }

    private void RecalculateAllChangeOrders()
    {
        foreach (var oc in OrdenesCambio)
            RecalculateChangeOrder(oc);
    }

    private void RecalculateChangeOrder(ChangeOrderRow oc)
    {
        if (oc.Lineas == null) oc.Lineas = new List<ChangeOrderLineRow>();
        oc.Estado = NormalizeChangeOrderStatus(oc.Estado);
        oc.DeltaCostoUf = oc.Lineas.Sum(x => x.DeltaCostoUf);
        oc.GastosGeneralesPct = oc.GastosGeneralesPct <= 0 ? gastosGeneralesPct : oc.GastosGeneralesPct;
        oc.UtilidadPct = oc.UtilidadPct <= 0 ? utilidadPct : oc.UtilidadPct;
        oc.DeltaGastosGeneralesUf = oc.DeltaCostoUf * oc.GastosGeneralesPct / 100m;
        decimal subtotal = oc.DeltaCostoUf + oc.DeltaGastosGeneralesUf;
        oc.DeltaUtilidadUf = subtotal * oc.UtilidadPct / 100m;
        oc.DeltaVentaUf = subtotal + oc.DeltaUtilidadUf;
        if (oc.FechaCreacion == default) oc.FechaCreacion = DateTime.Now;
        if (oc.FechaModificacion == default) oc.FechaModificacion = oc.FechaCreacion;
        if (string.IsNullOrWhiteSpace(oc.CreadoPor)) oc.CreadoPor = UserDisplayName();
        if (oc.Historial == null) oc.Historial = new List<ChangeOrderHistoryRow>();
        if (oc.Historial.Count == 0)
        {
            oc.Historial.Add(new ChangeOrderHistoryRow
            {
                EstadoAnterior = "",
                EstadoNuevo = oc.Estado,
                Fecha = oc.FechaCreacion,
                Usuario = oc.CreadoPor,
                Nota = "Registro inicial de OC."
            });
        }
    }

    private void AppendChangeOrdersPdfLines(List<string> lines)
    {
        RecalculateAllChangeOrders();
        if (OrdenesCambio.Count == 0) return;

        lines.Add("");
        lines.Add("ORDENES DE CAMBIO");
        foreach (var oc in OrdenesCambio.OrderBy(x => x.Numero).Take(20))
        {
            lines.Add($"- {oc.Numero} | {NormalizeChangeOrderStatus(oc.Estado)} | {ShortLabel(oc.Titulo, 45)} | Delta venta {oc.DeltaVentaUf:N3} UF | {oc.Lineas.Count:N0} partidas");
        }
    }

    private void ExportClosedXmlOrdenesCambio(XLWorkbook wb)
    {
        RecalculateAllChangeOrders();

        var ws = wb.Worksheets.Add("OrdenesCambio");
        PrepareClosedXmlSheet(ws);
        AddSheetTitle(ws, "GESTIÓN DE CAMBIOS / ÓRDENES DE CAMBIO", 12);
        int headerRow = 3;
        SetHeaderRow(ws, headerRow, new[] { "OC", "TÍTULO", "ESTADO", "FECHA", "CREADO POR", "ESTADO BASE", "COSTO BASE UF", "VENTA BASE UF", "DELTA COSTO UF", "GG UF", "UTILIDAD UF", "DELTA VENTA UF", "NOTA", "ID" });
        int row = headerRow + 1;
        foreach (var oc in OrdenesCambio.OrderBy(x => x.Numero))
        {
            ws.Cell(row, 1).Value = oc.Numero;
            ws.Cell(row, 2).Value = oc.Titulo;
            ws.Cell(row, 3).Value = NormalizeChangeOrderStatus(oc.Estado);
            ws.Cell(row, 4).SetValue(oc.FechaCreacion);
            ws.Cell(row, 5).Value = oc.CreadoPor;
            ws.Cell(row, 6).Value = oc.PresupuestoBaseEstado;
            ws.Cell(row, 7).SetValue(D(oc.CostoBaseUf));
            ws.Cell(row, 8).SetValue(D(oc.VentaBaseUf));
            ws.Cell(row, 9).SetValue(D(oc.DeltaCostoUf));
            ws.Cell(row, 10).SetValue(D(oc.DeltaGastosGeneralesUf));
            ws.Cell(row, 11).SetValue(D(oc.DeltaUtilidadUf));
            ws.Cell(row, 12).SetValue(D(oc.DeltaVentaUf));
            ws.Cell(row, 13).Value = oc.Nota;
            ws.Cell(row, 14).Value = oc.Id;
            row++;
        }
        StyleClosedXmlTable(ws, headerRow, 1, Math.Max(row - 1, headerRow), 14, "tbl_ordenes_cambio");
        ws.Range(headerRow + 1, 7, Math.Max(row - 1, headerRow + 1), 12).Style.NumberFormat.Format = UfExcelFormat();
        ws.Column(4).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
        ws.Column(13).Width = 55;
        ws.Column(13).Style.Alignment.WrapText = true;
        ws.Column(14).Hide();
        ws.SheetView.FreezeRows(headerRow);

        var detail = wb.Worksheets.Add("OC_Detalle");
        PrepareClosedXmlSheet(detail);
        AddSheetTitle(detail, "DETALLE DE PARTIDAS CAMBIADAS", 12);
        SetHeaderRow(detail, headerRow, new[] { "OC", "ESTADO OC", "ITEM", "PARTIDA", "TIPO CAMBIO", "CANT. BASE", "CANT. NUEVA", "COSTO BASE UF", "COSTO NUEVO UF", "DELTA COSTO UF", "NOTA", "ID LÍNEA" });
        row = headerRow + 1;
        foreach (var oc in OrdenesCambio.OrderBy(x => x.Numero))
        {
            foreach (var line in oc.Lineas)
            {
                detail.Cell(row, 1).Value = oc.Numero;
                detail.Cell(row, 2).Value = NormalizeChangeOrderStatus(oc.Estado);
                detail.Cell(row, 3).Value = line.Item;
                detail.Cell(row, 4).Value = line.DescripcionPartida;
                detail.Cell(row, 5).Value = line.TipoCambio;
                detail.Cell(row, 6).SetValue(D(line.CantidadBase));
                detail.Cell(row, 7).SetValue(D(line.CantidadNueva));
                detail.Cell(row, 8).SetValue(D(line.CostoBaseUf));
                detail.Cell(row, 9).SetValue(D(line.CostoNuevoUf));
                detail.Cell(row, 10).SetValue(D(line.DeltaCostoUf));
                detail.Cell(row, 11).Value = line.Nota;
                detail.Cell(row, 12).Value = line.Id;
                row++;
            }
        }
        StyleClosedXmlTable(detail, headerRow, 1, Math.Max(row - 1, headerRow), 12, "tbl_oc_detalle");
        detail.Range(headerRow + 1, 8, Math.Max(row - 1, headerRow + 1), 10).Style.NumberFormat.Format = UfExcelFormat();
        detail.Range(headerRow + 1, 6, Math.Max(row - 1, headerRow + 1), 7).Style.NumberFormat.Format = "#,##0.000";
        detail.Column(4).Width = 42;
        detail.Column(11).Width = 55;
        detail.Column(11).Style.Alignment.WrapText = true;
        detail.Column(12).Hide();
        detail.SheetView.FreezeRows(headerRow);

        var hist = wb.Worksheets.Add("OC_Historial");
        PrepareClosedXmlSheet(hist);
        AddSheetTitle(hist, "HISTORIAL DE ESTADOS OC", 8);
        SetHeaderRow(hist, headerRow, new[] { "OC", "FECHA", "ANTERIOR", "NUEVO", "USUARIO", "NOTA", "ID OC", "ID" });
        row = headerRow + 1;
        foreach (var oc in OrdenesCambio.OrderBy(x => x.Numero))
        {
            foreach (var h in oc.Historial.OrderBy(x => x.Fecha))
            {
                hist.Cell(row, 1).Value = oc.Numero;
                hist.Cell(row, 2).SetValue(h.Fecha);
                hist.Cell(row, 3).Value = string.IsNullOrWhiteSpace(h.EstadoAnterior) ? "—" : h.EstadoAnterior;
                hist.Cell(row, 4).Value = h.EstadoNuevo;
                hist.Cell(row, 5).Value = h.Usuario;
                hist.Cell(row, 6).Value = h.Nota;
                hist.Cell(row, 7).Value = oc.Id;
                hist.Cell(row, 8).Value = h.Id;
                row++;
            }
        }
        StyleClosedXmlTable(hist, headerRow, 1, Math.Max(row - 1, headerRow), 8, "tbl_oc_historial");
        hist.Column(2).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
        hist.Column(6).Width = 55;
        hist.Column(6).Style.Alignment.WrapText = true;
        hist.Column(7).Hide();
        hist.Column(8).Hide();
        hist.SheetView.FreezeRows(headerRow);
    }
}

using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class OrdenesCambioWorkspacePage : WorkspacePageBase
{
    private readonly OrdenesCambioPageDeps _deps;
    private readonly DataGridView _grid = new();

    private BudgetProjectSession Session => _deps.Session;
    public override NavigationPage Page => NavigationPage.OrdenesCambio;

    public OrdenesCambioWorkspacePage(OrdenesCambioPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        BuildUi();
        RefreshGrid();
    }

    public override void OnNavigatedTo() => RefreshGrid();

    private void BuildUi()
    {
        var outer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(16)
        };
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        Controls.Add(outer);

        var title = new Label
        {
            Text = "Órdenes de cambio",
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            AutoSize = true,
            Margin = AppTheme.Pad(0, 0, 0, 4)
        };
        outer.Controls.Add(title, 0, 0);

        var bar = BuildToolbar();
        outer.Controls.Add(bar, 0, 1);

        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0)
        };
        outer.Controls.Add(card, 0, 2);

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.RowHeadersVisible = false;
        _grid.BackgroundColor = AppTheme.Panel;
        _grid.GridColor = AppTheme.Border;
        _grid.BorderStyle = BorderStyle.None;
        _grid.DefaultCellStyle.BackColor = AppTheme.Panel;
        _grid.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        _grid.DefaultCellStyle.SelectionBackColor = AppTheme.Navy;
        _grid.DefaultCellStyle.SelectionForeColor = AppTheme.OnPrimary;
        _grid.AlternatingRowsDefaultCellStyle.BackColor = AppTheme.GridAlt;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.Muted;
        _grid.EnableHeadersVisualStyles = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.CellDoubleClick += (_, _) => EditarOrden();

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Numero",       HeaderText = "N°",             FillWeight = 60  });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Titulo",        HeaderText = "TÍTULO",         FillWeight = 200 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Estado",        HeaderText = "ESTADO",         FillWeight = 80  });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha",         HeaderText = "FECHA",          FillWeight = 90  });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CreadoPor",     HeaderText = "CREADA POR",     FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CostoBaseUf",   HeaderText = "COSTO BASE UF",  FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DeltaCostoUf",  HeaderText = "DELTA COSTO UF", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DeltaVentaUf",  HeaderText = "DELTA VENTA UF", FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nota",          HeaderText = "NOTA",           FillWeight = 160 });

        for (int i = 5; i <= 7; i++)
            _grid.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        card.Controls.Add(_grid);
    }

    private FlowLayoutPanel BuildToolbar()
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            WrapContents = false,
            Padding = AppTheme.Pad(0, 4, 0, 6),
            BackColor = AppTheme.Bg
        };

        bar.Controls.Add(MakeBtn("+ Nueva OC", NuevaOrden, primary: true));
        bar.Controls.Add(MakeBtn("Editar…",    EditarOrden, primary: false));
        bar.Controls.Add(MakeBtn("Eliminar",   EliminarOrden, danger: true));

        return bar;
    }

    private static Button MakeBtn(string text, Action action, bool primary = false, bool danger = false)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Height = AppTheme.Metrics.ButtonHeight,
            Margin = AppTheme.Pad(0, 0, 6, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = danger ? AppTheme.Red : primary ? AppTheme.Navy : AppTheme.Panel,
            ForeColor = danger || primary ? AppTheme.OnPrimary : AppTheme.TextDark
        };
        btn.FlatAppearance.BorderColor = AppTheme.Border;
        btn.Click += (_, _) => action();
        return btn;
    }

    private void RefreshGrid()
    {
        _grid.Rows.Clear();
        foreach (var oc in Session.OrdenesCambio.OrderByDescending(x => x.FechaCreacion))
        {
            int idx = _grid.Rows.Add(
                oc.Numero,
                oc.Titulo,
                oc.Estado,
                oc.FechaCreacion.ToString("dd/MM/yyyy"),
                oc.CreadoPor,
                oc.CostoBaseUf.ToString("N3"),
                FormatDelta(oc.DeltaCostoUf),
                FormatDelta(oc.DeltaVentaUf),
                oc.Nota);

            if (oc.DeltaVentaUf > 0)
                _grid.Rows[idx].Cells["DeltaVentaUf"].Style.ForeColor = AppTheme.Green;
            else if (oc.DeltaVentaUf < 0)
                _grid.Rows[idx].Cells["DeltaVentaUf"].Style.ForeColor = AppTheme.Red;
        }

        _deps.Host.SetStatus($"Órdenes de cambio: {Session.OrdenesCambio.Count}");
    }

    private static string FormatDelta(decimal v) =>
        v == 0 ? "—" : (v > 0 ? "+" : "") + v.ToString("N3");

    private void NuevaOrden()
    {
        int next = Session.OrdenesCambio.Count + 1;
        var oc = new ChangeOrderRow
        {
            Numero = $"OC-{next:D3}",
            Titulo = $"Orden de cambio {next}",
            Estado = "Borrador",
            CreadoPor = _deps.Host.UserDisplayName(),
            FechaCreacion = AppClock.Now,
            FechaModificacion = AppClock.Now
        };

        if (!ShowEditDialog(oc, isNew: true)) return;

        _deps.Host.PushUndoPoint($"Nueva OC: {oc.Numero}");
        Session.OrdenesCambio.Add(oc);
        Session.MarkDirty("ordenesCambio");
        _deps.Host.MarkProjectDirty("ordenesCambio");
        RefreshGrid();
        _deps.Host.ShowToast("Orden de cambio creada", $"{oc.Numero} — {oc.Titulo}", ToastKind.Success);
    }

    private void EditarOrden()
    {
        var oc = SelectedOrder();
        if (oc == null) return;

        if (!ShowEditDialog(oc, isNew: false)) return;

        oc.FechaModificacion = AppClock.Now;
        Session.MarkDirty("ordenesCambio");
        _deps.Host.MarkProjectDirty("ordenesCambio");
        RefreshGrid();
        _deps.Host.SetStatus($"OC actualizada: {oc.Numero}");
    }

    private void EliminarOrden()
    {
        var oc = SelectedOrder();
        if (oc == null) return;

        if (!_deps.Host.Confirm("Eliminar orden de cambio",
            $"¿Eliminar la OC «{oc.Numero} — {oc.Titulo}»?"))
            return;

        _deps.Host.PushUndoPoint($"Eliminar OC: {oc.Numero}");
        Session.OrdenesCambio.Remove(oc);
        Session.MarkDirty("ordenesCambio");
        _deps.Host.MarkProjectDirty("ordenesCambio");
        RefreshGrid();
    }

    private ChangeOrderRow? SelectedOrder()
    {
        if (_grid.CurrentRow == null) return null;
        var sorted = Session.OrdenesCambio.OrderByDescending(x => x.FechaCreacion).ToList();
        int idx = _grid.CurrentRow.Index;
        return idx >= 0 && idx < sorted.Count ? sorted[idx] : null;
    }

    private bool ShowEditDialog(ChangeOrderRow oc, bool isNew)
    {
        using var dlg = new Form
        {
            Text = isNew ? "Nueva orden de cambio" : "Editar orden de cambio",
            Size = AppTheme.Scale(new Size(520, 440)),
            MinimumSize = AppTheme.Scale(new Size(480, 400)),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = AppTheme.Panel
        };

        TextBox Txt(string val, int max = 180) => new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            Text = val ?? "",
            MaxLength = max,
            BorderStyle = BorderStyle.None,
            Font = AppTheme.Fonts.Body()
        };

        NumericUpDown Num(decimal val, decimal min = -9999999, decimal max2 = 9999999, int decimals = 3) => new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Value = Math.Max(min, Math.Min(max2, val)),
            Minimum = min,
            Maximum = max2,
            DecimalPlaces = decimals,
            Font = AppTheme.Fonts.Body()
        };

        var txtNumero    = Txt(oc.Numero, 20);
        var txtTitulo    = Txt(oc.Titulo, 140);
        var cmbEstado    = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        cmbEstado.Items.AddRange(new[] { "Borrador", "En revisión", "Aprobado", "Rechazado", "Anulado" });
        cmbEstado.SelectedItem = oc.Estado;
        if (cmbEstado.SelectedIndex < 0) cmbEstado.SelectedIndex = 0;
        var nudCostoBase  = Num(oc.CostoBaseUf, 0);
        var nudDeltaCosto = Num(oc.DeltaCostoUf);
        var nudDeltaVenta = Num(oc.DeltaVentaUf);
        var txtNota       = Txt(oc.Nota, 500);

        var builder = new FormRowBuilder(130, boldLabels: true)
            .Row("N° OC",           txtNumero)
            .Row("Título",          txtTitulo)
            .Row("Estado",          cmbEstado)
            .Row("Costo base UF",   nudCostoBase)
            .Row("Delta costo UF",  nudDeltaCosto)
            .Row("Delta venta UF",  nudDeltaVenta)
            .Row("Nota",            txtNota);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        dlg.Controls.Add(root);

        var table = builder.Build();
        table.BackColor = AppTheme.Panel;
        root.Controls.Add(table, 0, 0);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 8, 0, 0)
        };
        var btnOk     = MakeBtn("Guardar",   () => dlg.DialogResult = DialogResult.OK, primary: true);
        var btnCancel = MakeBtn("Cancelar",  () => dlg.DialogResult = DialogResult.Cancel);
        footer.Controls.Add(btnOk);
        footer.Controls.Add(btnCancel);
        root.Controls.Add(footer, 0, 1);

        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return false;

        string numero = txtNumero.Text.Trim();
        string titulo = txtTitulo.Text.Trim();
        if (string.IsNullOrWhiteSpace(numero) || string.IsNullOrWhiteSpace(titulo))
        {
            MessageBox.Show(_deps.Host.OwnerForm, "El número y el título son obligatorios.",
                "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        oc.Numero       = numero;
        oc.Titulo       = titulo;
        oc.Estado       = cmbEstado.SelectedItem?.ToString() ?? "Borrador";
        oc.CostoBaseUf  = nudCostoBase.Value;
        oc.DeltaCostoUf = nudDeltaCosto.Value;
        oc.DeltaVentaUf = nudDeltaVenta.Value;
        oc.Nota         = txtNota.Text.Trim();
        return true;
    }
}

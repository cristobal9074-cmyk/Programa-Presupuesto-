using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class VersionesWorkspacePage : WorkspacePageBase
{
    private readonly VersionesPageDeps _deps;
    private readonly DataGridView _grid = new();
    private readonly Label _lblActive = new();

    private BudgetProjectSession Session => _deps.Session;
    public override NavigationPage Page => NavigationPage.Versiones;

    public VersionesWorkspacePage(VersionesPageDeps deps)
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
            Text = "Versiones de presupuesto",
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            AutoSize = true,
            Margin = AppTheme.Pad(0, 0, 0, 4)
        };
        outer.Controls.Add(title, 0, 0);

        var bar = Toolbar(
            ("+ Nueva versión", NuevaVersion, true, false),
            ("Activar",         ActivarVersion, false, false),
            ("Renombrar…",      RenombrarVersion, false, false),
            ("Eliminar",        EliminarVersion, false, true));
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
        _grid.CellDoubleClick += (_, _) => ActivarVersion();
        _grid.CellPainting += OnEstadoCellPainting;

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Activa",      HeaderText = "★",           FillWeight = 28 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Codigo",      HeaderText = "CÓDIGO",      FillWeight = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre",      HeaderText = "NOMBRE",      FillWeight = 200 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Estado",      HeaderText = "ESTADO",      FillWeight = 80 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "VentaUf",     HeaderText = "VENTA UF",    FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DeltaVenta",  HeaderText = "DELTA UF",    FillWeight = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fecha",       HeaderText = "CREACIÓN",    FillWeight = 100 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CreadoPor",   HeaderText = "CREADA POR",  FillWeight = 100 });

        _grid.Columns["VentaUf"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns["DeltaVenta"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

        card.Controls.Add(_grid);

        _lblActive.AutoSize = false;
        _lblActive.Dock = DockStyle.Bottom;
        _lblActive.Height = 22;
        _lblActive.ForeColor = AppTheme.Muted;
        _lblActive.Font = AppTheme.Fonts.Caption();
        _lblActive.TextAlign = ContentAlignment.MiddleLeft;
        _lblActive.Padding = AppTheme.Pad(4, 0, 0, 0);
        card.Controls.Add(_lblActive);
    }

    private void RefreshGrid()
    {
        _grid.Rows.Clear();
        string activeId = Session.ActiveVersionId;
        var activeBold = new Font(_grid.Font, FontStyle.Bold);
        var sorted = Session.Versiones.OrderByDescending(x => x.FechaCreacion).ToList();

        for (int i = 0; i < sorted.Count; i++)
        {
            var v = sorted[i];
            bool isActive = string.Equals(v.Id, activeId, StringComparison.OrdinalIgnoreCase);

            decimal ventaUf = v.MontoVentaUf;
            string ventaStr = ventaUf > 0 ? ventaUf.ToString("N3") : "—";

            string deltaStr = "—";
            Color deltaColor = _grid.DefaultCellStyle.ForeColor;
            if (i + 1 < sorted.Count && ventaUf > 0 && sorted[i + 1].MontoVentaUf > 0)
            {
                decimal delta = ventaUf - sorted[i + 1].MontoVentaUf;
                deltaStr = (delta > 0 ? "+" : "") + delta.ToString("N3");
                deltaColor = delta > 0 ? AppTheme.Green : delta < 0 ? AppTheme.Red : _grid.DefaultCellStyle.ForeColor;
            }

            int idx = _grid.Rows.Add(
                isActive ? "✓" : "",
                v.Codigo,
                v.Nombre,
                v.Estado,
                ventaStr,
                deltaStr,
                v.FechaCreacion.ToString("dd/MM/yyyy HH:mm"),
                v.CreadoPor);

            if (isActive)
                _grid.Rows[idx].DefaultCellStyle.Font = activeBold;
            if (deltaStr != "—")
                _grid.Rows[idx].Cells["DeltaVenta"].Style.ForeColor = deltaColor;
        }

        string activeLabel;
        var active = Session.Versiones.FirstOrDefault(v =>
            string.Equals(v.Id, activeId, StringComparison.OrdinalIgnoreCase));
        if (active != null)
            activeLabel = $"Versión activa: {active.Codigo} — {active.Nombre}";
        else if (Session.Versiones.Count == 0)
            activeLabel = "Sin versiones guardadas. Crea la primera para registrar el estado actual del presupuesto.";
        else
            activeLabel = "Sin versión activa — haz doble clic para activar una.";

        _lblActive.Text = activeLabel;
    }

    private void NuevaVersion()
    {
        int nextNum = Session.Versiones.Count + 1;
        string codigo = $"V{nextNum}";
        string nombre = $"Versión {nextNum}";

        if (!ShowVersionDialog("Nueva versión", ref codigo, ref nombre))
            return;

        try
        {
            var snapshot = BudgetVersionData.FromProjectFileData(Session.CreateSnapshot());
            decimal ventaUf = 0m;
            try { ventaUf = _deps.GetVentaUf?.Invoke() ?? 0m; } catch { }
            var version = new BudgetVersionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Codigo = codigo,
                Nombre = nombre,
                Estado = "Preliminar",
                CreadoPor = _deps.Host.UserDisplayName(),
                FechaCreacion = AppClock.Now,
                FechaModificacion = AppClock.Now,
                MontoVentaUf = ventaUf,
                Snapshot = snapshot
            };

            _deps.Host.PushUndoPoint($"Nueva versión: {version.Codigo}");
            Session.Versiones.Add(version);
            Session.ActiveVersionId = version.Id;
            Session.MarkDirty("versiones");
            _deps.Host.MarkProjectDirty("versiones");

            RefreshGrid();
            _deps.Host.ShowToast("Versión guardada", $"{version.Codigo} — {version.Nombre}", ToastKind.Success);
            _deps.Host.SetStatus($"Versión {version.Codigo} creada");
        }
        catch (Exception ex)
        {
            _deps.Host.ReportError(ex, "Crear versión", showUser: true);
        }
    }

    private void ActivarVersion()
    {
        var v = SelectedVersion();
        if (v == null) return;

        if (string.Equals(v.Id, Session.ActiveVersionId, StringComparison.OrdinalIgnoreCase))
        {
            _deps.Host.ShowToast("Ya activa", $"{v.Codigo} ya es la versión activa.", ToastKind.Info);
            return;
        }

        Session.ActiveVersionId = v.Id;
        Session.MarkDirty("versiones");
        _deps.Host.MarkProjectDirty("versiones");
        RefreshGrid();
        _deps.Host.ShowToast("Versión activada", $"{v.Codigo} — {v.Nombre}", ToastKind.Success);
    }

    private void RenombrarVersion()
    {
        var v = SelectedVersion();
        if (v == null) return;

        string codigo = v.Codigo;
        string nombre = v.Nombre;
        if (!ShowVersionDialog("Renombrar versión", ref codigo, ref nombre))
            return;

        _deps.Host.PushUndoPoint($"Renombrar versión: {v.Codigo}");
        v.Codigo = codigo;
        v.Nombre = nombre;
        v.FechaModificacion = AppClock.Now;
        Session.MarkDirty("versiones");
        _deps.Host.MarkProjectDirty("versiones");
        RefreshGrid();
    }

    private void EliminarVersion()
    {
        var v = SelectedVersion();
        if (v == null) return;

        bool isActive = string.Equals(v.Id, Session.ActiveVersionId, StringComparison.OrdinalIgnoreCase);
        string msg = isActive
            ? $"¿Eliminar la versión activa «{v.Codigo} — {v.Nombre}»?\n\nEl proyecto quedará sin versión activa."
            : $"¿Eliminar la versión «{v.Codigo} — {v.Nombre}»?";

        if (MessageBox.Show(_deps.Host.OwnerForm, msg, "Eliminar versión",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        _deps.Host.PushUndoPoint($"Eliminar versión: {v.Codigo}");
        Session.Versiones.Remove(v);
        if (isActive)
            Session.ActiveVersionId = Session.Versiones.LastOrDefault()?.Id ?? "";
        Session.MarkDirty("versiones");
        _deps.Host.MarkProjectDirty("versiones");
        RefreshGrid();
    }

    private BudgetVersionRow? SelectedVersion()
    {
        if (_grid.CurrentRow == null) return null;
        var sorted = Session.Versiones.OrderByDescending(x => x.FechaCreacion).ToList();
        int idx = _grid.CurrentRow.Index;
        return idx >= 0 && idx < sorted.Count ? sorted[idx] : null;
    }

    private bool ShowVersionDialog(string title, ref string codigo, ref string nombre)
    {
        using var dlg = new Form
        {
            Text = title,
            Size = new Size(420, 190),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = AppTheme.Panel
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = AppTheme.Pad(16),
            BackColor = AppTheme.Panel
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        dlg.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "Código:",
            AutoSize = true,
            ForeColor = AppTheme.TextDark,
            Anchor = AnchorStyles.Left | AnchorStyles.Top,
            Margin = AppTheme.Pad(0, 6, 0, 0)
        }, 0, 0);
        var txtCodigo = new TextBox
        {
            Text = codigo,
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0, 4, 0, 4)
        };
        layout.Controls.Add(txtCodigo, 1, 0);

        layout.Controls.Add(new Label
        {
            Text = "Nombre:",
            AutoSize = true,
            ForeColor = AppTheme.TextDark,
            Anchor = AnchorStyles.Left | AnchorStyles.Top,
            Margin = AppTheme.Pad(0, 6, 0, 0)
        }, 0, 1);
        var txtNombre = new TextBox
        {
            Text = nombre,
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(0, 4, 0, 4)
        };
        layout.Controls.Add(txtNombre, 1, 1);

        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel
        };
        layout.SetColumnSpan(btnPanel, 2);
        layout.Controls.Add(btnPanel, 0, 2);

        var btnOk = new Button
        {
            Text = "Aceptar",
            DialogResult = DialogResult.OK,
            Height = AppTheme.Metrics.ButtonHeight,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Navy,
            ForeColor = AppTheme.OnPrimary,
            Margin = AppTheme.Pad(6, 0, 0, 0)
        };
        btnOk.FlatAppearance.BorderSize = 0;
        dlg.AcceptButton = btnOk;

        var btnCancel = new Button
        {
            Text = "Cancelar",
            DialogResult = DialogResult.Cancel,
            Height = AppTheme.Metrics.ButtonHeight,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark
        };
        btnCancel.FlatAppearance.BorderColor = AppTheme.Border;
        dlg.CancelButton = btnCancel;

        btnPanel.Controls.Add(btnCancel);
        btnPanel.Controls.Add(btnOk);

        if (dlg.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK)
            return false;

        codigo = txtCodigo.Text.Trim();
        nombre = txtNombre.Text.Trim();

        if (string.IsNullOrWhiteSpace(codigo))
        {
            MessageBox.Show(_deps.Host.OwnerForm, "El código no puede estar vacío.", title,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        return true;
    }

    private void OnEstadoCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (_grid.Columns[e.ColumnIndex].Name != "Estado") return;

        e.PaintBackground(e.ClipBounds, true);

        string estado = e.FormattedValue?.ToString() ?? "";
        (Color bg, Color fg) = estado switch
        {
            "Activa"      => (AppTheme.Qubi.SuccessBg, AppTheme.Qubi.SuccessText),
            "Aprobada"    => (AppTheme.Qubi.SuccessBg, AppTheme.Qubi.SuccessText),
            "Congelada"   => (AppTheme.Qubi.InfoBg,    AppTheme.Qubi.InfoText),
            "Oficial"     => (AppTheme.Qubi.InfoBg,    AppTheme.Qubi.InfoText),
            "Rechazada"   => (AppTheme.Qubi.ErrorBg,   AppTheme.Qubi.ErrorText),
            _             => (AppTheme.Qubi.WarningBg,  AppTheme.Qubi.WarningText)
        };

        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        using var font = new Font(e.CellStyle.Font, FontStyle.Regular);
        var sz = g.MeasureString(estado, font);
        float pw = sz.Width + 16f;
        float ph = Math.Min(sz.Height + 6f, e.CellBounds.Height - 6f);
        float px = e.CellBounds.X + (e.CellBounds.Width - pw) / 2f;
        float py = e.CellBounds.Y + (e.CellBounds.Height - ph) / 2f;

        using var bgBrush = new SolidBrush(bg);
        g.FillEllipse(bgBrush, new RectangleF(px, py, ph, ph));
        g.FillEllipse(bgBrush, new RectangleF(px + pw - ph, py, ph, ph));
        g.FillRectangle(bgBrush, new RectangleF(px + ph / 2f, py, pw - ph, ph));

        using var textBrush = new SolidBrush(fg);
        g.DrawString(estado, font, textBrush, new RectangleF(px + 8f, py + 2f, pw - 16f, ph),
            new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });

        e.Handled = true;
    }

    private static FlowLayoutPanel Toolbar(params (string Text, Action Action, bool Primary, bool Danger)[] buttons)
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            WrapContents = false,
            Padding = AppTheme.Pad(0, 4, 0, 6),
            BackColor = AppTheme.Bg
        };
        foreach (var (text, action, primary, danger) in buttons)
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
            bar.Controls.Add(btn);
        }
        return bar;
    }
}

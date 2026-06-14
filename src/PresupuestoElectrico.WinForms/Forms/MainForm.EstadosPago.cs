using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly IEstadoPagoService estadoPagoService = new EstadoPagoService();

    private void ShowEstadosPagoPage()
    {
        try
        {
            var card = CleanCard("ESTADOS DE PAGO · CURVA S", "Certificación de avance de obra y seguimiento acumulado");
            workspace.Controls.Add(card);

            var page = new EstadosPagoPage(
                estadoPagoService,
                ProjectInfo,
                Itemizado,
                Cubicacion,
                onChanged: () =>
                {
                    MarkProjectDirty("estados_pago");
                    ShowToast("Estados de pago", "Estado de pago guardado.", ToastKind.Success);
                });
            page.Dock = DockStyle.Fill;
            card.Controls.Add(page);
            page.BringToFront();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Estados de pago", showUser: true);
        }
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// Página completa: tabla histórica de estados de pago + Curva S (GDI+).
// ─────────────────────────────────────────────────────────────────────────────
public sealed class EstadosPagoPage : UserControl
{
    private readonly IEstadoPagoService service;
    private readonly ProjectInfoRow projectInfo;
    private readonly List<ItemizadoRow> itemizado;
    private readonly List<CubicacionRow> cubicacion;
    private readonly Action onChanged;

    // Grilla histórica
    private readonly DataGridView gridHistorico = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        RowHeadersVisible = false,
        BackgroundColor = AppTheme.Panel,
        BorderStyle = BorderStyle.None,
        GridColor = AppTheme.BorderSoft,
        ReadOnly = true,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false
    };

    // Panel Curva S (owner-drawn)
    private readonly CurvaSPanel curvaSPanel = new();

    // Barra de resumen
    private Label lblResumen = new();

    public EstadosPagoPage(
        IEstadoPagoService service,
        ProjectInfoRow projectInfo,
        List<ItemizadoRow> itemizado,
        List<CubicacionRow> cubicacion,
        Action onChanged)
    {
        this.service = service;
        this.projectInfo = projectInfo;
        this.itemizado = itemizado;
        this.cubicacion = cubicacion;
        this.onChanged = onChanged;

        BackColor = AppTheme.Panel;
        Font = AppTheme.Fonts.Table();

        AppTheme.ApplyProfessionalGridTheme(gridHistorico);
        BuildHistoricoColumns();

        // ─── Layout principal: izquierda (lista + acciones) | derecha (Curva S) ───
        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));

        // ─── Columna izquierda ───
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 0, 8, 0)
        };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));  // acciones
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // grilla
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));  // resumen

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 6, 0, 0)
        };

        var btnNuevo = MakeButton("Registrar avance", AppTheme.Navy, Color.White);
        var btnEditar = MakeButton("Editar seleccionado", Color.White, AppTheme.Navy, ghost: true);
        actions.Controls.Add(btnNuevo);
        actions.Controls.Add(btnEditar);

        lblResumen = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(2, 0, 0, 0)
        };

        left.Controls.Add(actions, 0, 0);
        left.Controls.Add(gridHistorico, 0, 1);
        left.Controls.Add(lblResumen, 0, 2);

        // ─── Columna derecha: Curva S ───
        curvaSPanel.Dock = DockStyle.Fill;
        curvaSPanel.BackColor = AppTheme.Panel;
        curvaSPanel.Padding = AppTheme.Pad(12);

        split.Controls.Add(left, 0, 0);
        split.Controls.Add(curvaSPanel, 1, 0);
        Controls.Add(split);

        // ─── Eventos ───
        btnNuevo.Click += (_, _) => AbrirDialogo(null);
        btnEditar.Click += (_, _) =>
        {
            if (gridHistorico.CurrentRow?.Tag is EstadoPagoRow ep)
                AbrirDialogo(ep);
        };
        gridHistorico.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && gridHistorico.Rows[e.RowIndex].Tag is EstadoPagoRow ep)
                AbrirDialogo(ep);
        };

        Refresh();
    }

    private void AbrirDialogo(EstadoPagoRow? inicial)
    {
        using var form = new EstadoPagoForm(service, projectInfo, itemizado, cubicacion, inicial);
        if (form.ShowDialog(FindForm()) == DialogResult.OK && form.Changed)
        {
            onChanged();
            Refresh();
        }
    }

    public new void Refresh()
    {
        RefreshHistorico();
        RefreshCurvaS();
        RefreshResumen();
    }

    private void RefreshHistorico()
    {
        gridHistorico.SuspendLayout();
        gridHistorico.Rows.Clear();
        var eps = (projectInfo.EstadosPago ?? new List<EstadoPagoRow>())
            .OrderBy(e => e.Numero).ToList();
        foreach (var ep in eps)
        {
            int idx = gridHistorico.Rows.Add(
                $"N°{ep.Numero}",
                ep.Glosa,
                ep.FechaCorte.ToString("dd/MM/yy"),
                ep.MontoAvancePeriodoUf.ToString("N2"),
                ep.MontoAcumuladoUf.ToString("N2"),
                $"{ep.RetencionPct:N1}%",
                ep.Estado);
            gridHistorico.Rows[idx].Tag = ep;
            var stateCell = gridHistorico.Rows[idx].Cells["Estado"];
            stateCell.Style.BackColor = EstadoColor(ep.Estado);
            stateCell.Style.ForeColor = Color.White;
        }
        gridHistorico.ResumeLayout(true);
    }

    private void RefreshCurvaS()
    {
        var eps = (projectInfo.EstadosPago ?? new List<EstadoPagoRow>())
            .OrderBy(e => e.Numero).ToList();
        decimal totalContrato = cubicacion.Sum(x => x.UfTotal);

        curvaSPanel.SetData(eps, totalContrato);
    }

    private void RefreshResumen()
    {
        var eps = (projectInfo.EstadosPago ?? new List<EstadoPagoRow>())
            .OrderBy(e => e.Numero).ToList();
        if (eps.Count == 0) { lblResumen.Text = "Sin estados de pago registrados."; return; }

        decimal totalContrato = cubicacion.Sum(x => x.UfTotal);
        var ultimo = eps.Last();
        decimal pctAcum = totalContrato > 0 ? ultimo.MontoAcumuladoUf / totalContrato * 100m : 0m;

        lblResumen.Text =
            $"EP {eps.Count}  ·  Acumulado: {ultimo.MontoAcumuladoUf:N2} UF  ({pctAcum:N1}%)  ·  " +
            $"Contrato: {totalContrato:N2} UF  ·  Doble clic para editar";
    }

    private void BuildHistoricoColumns()
    {
        gridHistorico.Columns.Add(new DataGridViewTextBoxColumn { Name = "Num", HeaderText = "N°", FillWeight = 40 });
        gridHistorico.Columns.Add(new DataGridViewTextBoxColumn { Name = "Glosa", HeaderText = "GLOSA", FillWeight = 160 });
        gridHistorico.Columns.Add(new DataGridViewTextBoxColumn { Name = "Corte", HeaderText = "FECHA CORTE", FillWeight = 70 });
        gridHistorico.Columns.Add(new DataGridViewTextBoxColumn { Name = "Periodo", HeaderText = "PERÍODO UF", FillWeight = 75 });
        gridHistorico.Columns.Add(new DataGridViewTextBoxColumn { Name = "Acumul", HeaderText = "ACUM. UF", FillWeight = 75 });
        gridHistorico.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ret", HeaderText = "RET.", FillWeight = 45 });
        gridHistorico.Columns.Add(new DataGridViewTextBoxColumn { Name = "Estado", HeaderText = "ESTADO", FillWeight = 70 });
        foreach (DataGridViewColumn col in gridHistorico.Columns)
            if (col.Name is "Periodo" or "Acumul")
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
    }

    private static Color EstadoColor(string estado) => estado switch
    {
        "Aprobado" => AppTheme.Green,
        "Pagado" => AppTheme.Blue,
        "Facturado" => Color.FromArgb(34, 144, 90),
        "Presentado" => AppTheme.Amber,
        _ => AppTheme.Muted
    };

    private static ModernActionButton MakeButton(string text, Color bg, Color fg, bool ghost = false)
    {
        var b = new ModernActionButton
        {
            Text = text,
            Width = TextRenderer.MeasureText(text, AppTheme.Fonts.Table(FontStyle.Bold)).Width + 28,
            Height = AppTheme.Metrics.ButtonHeight,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(0, 0, 8, 0)
        };
        if (ghost)
            b.Configure(AppTheme.Panel, fg, AppTheme.Border, AppTheme.PanelSoft, AppTheme.Blue,
                Color.FromArgb(226, 238, 252), ghost: true);
        else
            b.Configure(bg, fg, bg, Color.FromArgb(0, 65, 135), Color.FromArgb(0, 65, 135),
                Color.FromArgb(0, 45, 105), ghost: false);
        return b;
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// Panel Curva S: dibuja progreso acumulado real + línea planificada lineal.
// ─────────────────────────────────────────────────────────────────────────────
public sealed class CurvaSPanel : Panel
{
    private List<EstadoPagoRow> eps = new();
    private decimal totalContrato;

    public CurvaSPanel()
    {
        DoubleBuffered = true;
        MinimumSize = new Size(200, 160);
    }

    public void SetData(List<EstadoPagoRow> estados, decimal total)
    {
        eps = estados;
        totalContrato = total;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        const int padL = 56, padR = 24, padT = 40, padB = 48;
        int w = Width - padL - padR;
        int h = Height - padT - padB;
        if (w < 40 || h < 40) return;

        // ─── Fondo del gráfico ───
        var chartRect = new Rectangle(padL, padT, w, h);
        using var bgBrush = new SolidBrush(AppTheme.PanelSoft);
        g.FillRectangle(bgBrush, chartRect);
        using var borderPen = new Pen(AppTheme.Border);
        g.DrawRectangle(borderPen, chartRect);

        // ─── Título ───
        TextRenderer.DrawText(g, "CURVA S — AVANCE ACUMULADO",
            AppTheme.Fonts.Micro(FontStyle.Bold),
            new Rectangle(padL, 8, w, 28),
            AppTheme.TextDark,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        if (eps.Count == 0 || totalContrato <= 0)
        {
            TextRenderer.DrawText(g, "Sin datos de estados de pago",
                AppTheme.Fonts.Body(),
                chartRect,
                AppTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        // ─── Cuadrículas Y (0%, 25%, 50%, 75%, 100%) ───
        using var gridPen = new Pen(AppTheme.BorderSoft) { DashStyle = DashStyle.Dot };
        using var mutedBrush = new SolidBrush(AppTheme.Muted);
        var labelFont = AppTheme.Fonts.Micro();

        for (int pct = 0; pct <= 100; pct += 25)
        {
            int yGrid = padT + h - (int)(h * pct / 100.0);
            g.DrawLine(gridPen, padL, yGrid, padL + w, yGrid);
            string lbl = pct + "%";
            var sz = TextRenderer.MeasureText(lbl, labelFont);
            TextRenderer.DrawText(g, lbl, labelFont,
                new Rectangle(padL - sz.Width - 4, yGrid - sz.Height / 2, sz.Width + 2, sz.Height + 2),
                AppTheme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }

        // ─── Puntos de datos ───
        var ordered = eps.OrderBy(e => e.Numero).ToList();
        DateTime t0 = ordered.First().FechaCorte;
        DateTime t1 = ordered.Last().FechaCorte;
        double totalDays = Math.Max(1, (t1 - t0).TotalDays);

        // Si solo hay un EP, añadimos fecha de inicio ficticia (t0 - 30 días)
        if (ordered.Count == 1)
        {
            t0 = t0.AddDays(-30);
            totalDays = Math.Max(1, (t1 - t0).TotalDays);
        }

        float XOf(DateTime d) => padL + (float)((d - t0).TotalDays / totalDays * w);
        float YOf(decimal pct) => padT + h - (float)(h * Math.Min(100m, Math.Max(0m, pct)) / 100m);

        // Línea planificada (lineal: 0% en t0, 100% en t1)
        using var plannedPen = new Pen(Color.FromArgb(160, AppTheme.Navy)) { Width = 1.5f, DashStyle = DashStyle.Dash };
        g.DrawLine(plannedPen, XOf(t0), YOf(0), XOf(t1), YOf(100));

        // Puntos y línea real
        var realPoints = ordered.Select(ep =>
        {
            decimal acumPct = totalContrato > 0 ? ep.MontoAcumuladoUf / totalContrato * 100m : 0m;
            return new PointF(XOf(ep.FechaCorte), YOf(acumPct));
        }).ToArray();

        // Agregar origen (0, 0) para la curva real
        var realCurve = new PointF[] { new(XOf(t0), YOf(0)) }.Concat(realPoints).ToArray();

        using var realPen = new Pen(AppTheme.Blue) { Width = 2.5f };
        if (realCurve.Length >= 2)
            g.DrawLines(realPen, realCurve);

        // Puntos
        using var dotBrush = new SolidBrush(AppTheme.Blue);
        using var dotBorderPen = new Pen(Color.White) { Width = 1.5f };
        foreach (var (ep, pt) in ordered.Zip(realPoints))
        {
            float x = pt.X, y = pt.Y;
            g.FillEllipse(dotBrush, x - 5, y - 5, 10, 10);
            g.DrawEllipse(dotBorderPen, x - 5, y - 5, 10, 10);

            // Tooltip visual: número de EP
            string dot = $"EP{ep.Numero}";
            var dotSz = TextRenderer.MeasureText(dot, labelFont);
            TextRenderer.DrawText(g, dot, labelFont,
                new Rectangle((int)x - dotSz.Width / 2, (int)y - dotSz.Height - 6, dotSz.Width + 2, dotSz.Height + 2),
                AppTheme.Navy, TextFormatFlags.HorizontalCenter);
        }

        // ─── Eje X: fechas ───
        foreach (var ep in ordered)
        {
            float x = XOf(ep.FechaCorte);
            string lbl = ep.FechaCorte.ToString("MM/yy");
            var sz = TextRenderer.MeasureText(lbl, labelFont);
            TextRenderer.DrawText(g, lbl, labelFont,
                new Rectangle((int)x - sz.Width / 2, padT + h + 4, sz.Width + 2, sz.Height + 2),
                AppTheme.Muted, TextFormatFlags.HorizontalCenter);
        }

        // ─── Leyenda ───
        int legendY = padT + h + 30;
        if (legendY + 14 <= Height)
        {
            g.DrawLine(plannedPen, padL, legendY + 6, padL + 22, legendY + 6);
            TextRenderer.DrawText(g, "Planificado", labelFont,
                new Rectangle(padL + 26, legendY, 90, 14), AppTheme.Muted, TextFormatFlags.Left);
            g.DrawLine(realPen, padL + 120, legendY + 6, padL + 142, legendY + 6);
            TextRenderer.DrawText(g, "Real", labelFont,
                new Rectangle(padL + 146, legendY, 60, 14), AppTheme.Blue, TextFormatFlags.Left);
        }
    }
}

// ─────────────────────────────────────────────────────────────────────────────
// Diálogo de edición de un estado de pago (sin cambios funcionales).
// Ahora recibe un EstadoPagoRow? inicial para preseleccionar.
// ─────────────────────────────────────────────────────────────────────────────
public sealed class EstadoPagoForm : Form
{
    private readonly IEstadoPagoService service;
    private readonly ProjectInfoRow projectInfo;
    private readonly List<ItemizadoRow> itemizado;
    private readonly List<CubicacionRow> cubicacion;

    private readonly ComboBox cboEstados = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private readonly Button btnNuevo = new() { Text = "Nuevo estado", Width = 110 };
    private readonly Button btnGuardar = new() { Text = "Guardar", Width = 110 };
    private readonly Button btnCerrar = new() { Text = "Cerrar", Width = 90 };
    private readonly ComboBox cboEstadoWorkflow = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly NumericUpDown numRetencion = new() { Minimum = 0, Maximum = 100, DecimalPlaces = 2, Width = 80 };
    private readonly TextBox txtGlosa = new() { Width = 320 };
    private readonly DateTimePicker dtpCorte = new() { Format = DateTimePickerFormat.Short, Width = 110 };
    private readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        RowHeadersVisible = false,
        BackgroundColor = AppTheme.Panel,
        BorderStyle = BorderStyle.None,
        GridColor = AppTheme.BorderSoft
    };
    private readonly Label lblTotales = new()
    {
        Dock = DockStyle.Bottom,
        Height = 28,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = AppTheme.Fonts.Body(FontStyle.Bold),
        ForeColor = AppTheme.TextDark
    };

    private EstadoPagoRow? current;
    public bool Changed { get; private set; }

    public EstadoPagoForm(
        IEstadoPagoService service,
        ProjectInfoRow projectInfo,
        List<ItemizadoRow> itemizado,
        List<CubicacionRow> cubicacion,
        EstadoPagoRow? preselected = null)
    {
        this.service = service;
        this.projectInfo = projectInfo;
        this.itemizado = itemizado;
        this.cubicacion = cubicacion;

        Text = "Estado de pago · certificación de avance";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(980, 640);
        MinimumSize = new Size(800, 480);
        Font = AppTheme.Fonts.Table();
        BackColor = AppTheme.Bg;

        AppTheme.ApplyProfessionalGridTheme(grid);

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8, 6, 8, 0) };
        top.Controls.Add(new Label { Text = "Estado de pago:", AutoSize = true, Padding = new Padding(0, 8, 4, 0), Font = AppTheme.Fonts.Table(), ForeColor = AppTheme.TextDark });
        top.Controls.Add(cboEstados);
        top.Controls.Add(btnNuevo);

        var meta = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8, 4, 8, 0) };
        meta.Controls.Add(new Label { Text = "Glosa:", AutoSize = true, Padding = new Padding(0, 8, 4, 0), Font = AppTheme.Fonts.Table(), ForeColor = AppTheme.TextDark });
        meta.Controls.Add(txtGlosa);
        meta.Controls.Add(new Label { Text = "Corte:", AutoSize = true, Padding = new Padding(10, 8, 4, 0), Font = AppTheme.Fonts.Table(), ForeColor = AppTheme.TextDark });
        meta.Controls.Add(dtpCorte);
        meta.Controls.Add(new Label { Text = "Retención %:", AutoSize = true, Padding = new Padding(10, 8, 4, 0), Font = AppTheme.Fonts.Table(), ForeColor = AppTheme.TextDark });
        meta.Controls.Add(numRetencion);
        meta.Controls.Add(new Label { Text = "Estado:", AutoSize = true, Padding = new Padding(10, 8, 4, 0), Font = AppTheme.Fonts.Table(), ForeColor = AppTheme.TextDark });
        meta.Controls.Add(cboEstadoWorkflow);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(8) };
        bottom.Controls.Add(btnCerrar);
        bottom.Controls.Add(btnGuardar);

        Controls.Add(grid);
        Controls.Add(lblTotales);
        Controls.Add(meta);
        Controls.Add(top);
        Controls.Add(bottom);

        cboEstadoWorkflow.Items.AddRange(new object[] { "Borrador", "Presentado", "Aprobado", "Facturado", "Pagado" });

        BuildGridColumns();
        ReloadEstadoList(preselected);

        cboEstados.SelectedIndexChanged += (_, _) => LoadSelectedEstado();
        btnNuevo.Click += (_, _) => CreateNewEstado();
        btnGuardar.Click += (_, _) => SaveCurrent();
        btnCerrar.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        grid.CellValueChanged += (_, _) => { PushGridToModel(); UpdateTotals(); };
        numRetencion.ValueChanged += (_, _) => { if (current != null) { current.RetencionPct = numRetencion.Value; UpdateTotals(); } };
    }

    private void BuildGridColumns()
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Codigo", HeaderText = "CÓDIGO", ReadOnly = true, FillWeight = 60 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Descripcion", HeaderText = "PARTIDA", ReadOnly = true, FillWeight = 180 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Contrato", HeaderText = "CONTRATO UF", ReadOnly = true, FillWeight = 70 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "AvAnterior", HeaderText = "% ANTERIOR", ReadOnly = true, FillWeight = 60 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "AvActual", HeaderText = "% ACUMULADO", FillWeight = 65 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Periodo", HeaderText = "PERÍODO UF", ReadOnly = true, FillWeight = 80 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Acumulado", HeaderText = "ACUMULADO UF", ReadOnly = true, FillWeight = 75 });
        foreach (DataGridViewColumn col in grid.Columns)
            if (col.Name is "Contrato" or "AvAnterior" or "AvActual" or "Periodo" or "Acumulado")
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
    }

    private void ReloadEstadoList(EstadoPagoRow? preselected = null)
    {
        cboEstados.Items.Clear();
        var list = (projectInfo.EstadosPago ?? new List<EstadoPagoRow>()).OrderBy(e => e.Numero).ToList();
        foreach (var ep in list)
            cboEstados.Items.Add($"N°{ep.Numero} · {ep.Glosa} · {ep.Estado}");

        if (preselected != null)
        {
            int idx = list.FindIndex(e => string.Equals(e.Id, preselected.Id, StringComparison.Ordinal));
            if (idx >= 0) { cboEstados.SelectedIndex = idx; return; }
        }
        if (cboEstados.Items.Count > 0)
            cboEstados.SelectedIndex = cboEstados.Items.Count - 1;
        else
            CreateNewEstado();
    }

    private void CreateNewEstado()
    {
        current = service.CreateNext(projectInfo, itemizado, cubicacion);
        cboEstados.SelectedIndex = -1;
        BindCurrent();
    }

    private void LoadSelectedEstado()
    {
        int idx = cboEstados.SelectedIndex;
        var list = (projectInfo.EstadosPago ?? new List<EstadoPagoRow>()).OrderBy(e => e.Numero).ToList();
        if (idx < 0 || idx >= list.Count) return;
        current = list[idx];
        BindCurrent();
    }

    private void BindCurrent()
    {
        if (current == null) return;
        txtGlosa.Text = current.Glosa;
        dtpCorte.Value = current.FechaCorte == default ? DateTime.Today : current.FechaCorte;
        numRetencion.Value = Math.Min(100, Math.Max(0, current.RetencionPct));
        cboEstadoWorkflow.SelectedItem = cboEstadoWorkflow.Items.Contains(current.Estado) ? current.Estado : "Borrador";

        grid.Rows.Clear();
        foreach (var linea in current.Lineas)
        {
            int row = grid.Rows.Add(
                linea.ItemCodigo,
                linea.Descripcion,
                linea.MontoContratoUf.ToString("N4", CultureInfo.CurrentCulture),
                linea.AvanceAnteriorPct.ToString("N1", CultureInfo.CurrentCulture),
                linea.AvanceActualPct.ToString("N1", CultureInfo.CurrentCulture),
                linea.MontoPeriodoUf.ToString("N4", CultureInfo.CurrentCulture),
                linea.MontoAcumuladoUf.ToString("N4", CultureInfo.CurrentCulture));
            grid.Rows[row].Tag = linea;
        }
        UpdateTotals();
    }

    private void PushGridToModel()
    {
        if (current == null) return;
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.Tag is not EstadoPagoLineaRow linea) continue;
            string raw = Convert.ToString(row.Cells["AvActual"].Value) ?? "";
            if (decimal.TryParse(raw.Replace("%", "").Trim(), NumberStyles.Any, CultureInfo.CurrentCulture, out decimal pct) ||
                decimal.TryParse(raw.Replace("%", "").Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out pct))
            {
                linea.AvanceActualPct = pct;
            }
            row.Cells["Periodo"].Value = linea.MontoPeriodoUf.ToString("N4", CultureInfo.CurrentCulture);
            row.Cells["Acumulado"].Value = linea.MontoAcumuladoUf.ToString("N4", CultureInfo.CurrentCulture);
        }
    }

    private void UpdateTotals()
    {
        if (current == null) { lblTotales.Text = ""; return; }
        lblTotales.Text =
            $"  Período: {current.MontoAvancePeriodoUf:N4} UF · Retención: {current.RetencionPeriodoUf:N4} UF · " +
            $"A pagar: {current.MontoAPagarUf:N4} UF · Acumulado contrato: {current.MontoAcumuladoUf:N4} UF";
    }

    private void SaveCurrent()
    {
        if (current == null) return;
        PushGridToModel();
        current.Glosa = string.IsNullOrWhiteSpace(txtGlosa.Text) ? current.Glosa : txtGlosa.Text.Trim();
        current.FechaCorte = dtpCorte.Value.Date;
        current.RetencionPct = numRetencion.Value;
        current.Estado = Convert.ToString(cboEstadoWorkflow.SelectedItem) ?? "Borrador";

        var errors = service.Validate(current, projectInfo);
        if (errors.Count > 0)
        {
            MessageBox.Show(FindForm(), string.Join("\n", errors.Take(12)), "Estado de pago inválido",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        service.Commit(current, projectInfo);
        Changed = true;
        ReloadEstadoList(current);
        MessageBox.Show(FindForm(), $"Estado de pago N°{current.Numero} guardado.", "Estados de pago",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}

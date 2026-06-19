using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Diálogo de parámetros C.SC: catálogos de tubería, conductores, cajas, sistemas y flexibles.
/// Modifica el objeto <paramref name="config"/> en el lugar cuando el usuario confirma con OK.
/// </summary>
internal sealed class CubicacionSCParamsDialog : Form
{
    // ── Alias de colores ──────────────────────────────────────────────────────
    private static Color ScPurpleBg => AppTheme.InfoSoft;
    private static Color ScPurpleFg => AppTheme.Navy;
    private static Color ScTealBg   => AppTheme.SuccessSoft;
    private static Color ScTealFg   => AppTheme.SuccessFg;
    private static Color ScAmberBg  => AppTheme.WarningSoft;
    private static Color ScAmberFg  => AppTheme.WarningFg;
    private static Color ScGrayBg   => AppTheme.PanelSoft;
    private static Color ScCalcBg   => AppTheme.Bg;
    private static Color ScLine     => AppTheme.Border;
    private static Color ScFaint    => AppTheme.Muted;

    private readonly CubicacionScConfig _cfg;
    private readonly ToolTip _toolTip = new();

    // Listas mutables de trabajo (se asignan a _cfg solo al confirmar)
    private List<string> _tubTipos;
    private List<string> _tubDiam;
    private List<string> _condTipos;
    private List<string> _condSec;
    private List<string> _cajas;
    private List<string> _artefactos;

    private DataGridView _gridSis  = null!;
    private DataGridView _gridFlex = null!;

    private FlowLayoutPanel _flowTubTipos  = null!;
    private FlowLayoutPanel _flowTubDiam   = null!;
    private FlowLayoutPanel _flowCondTipos = null!;
    private FlowLayoutPanel _flowCondSec   = null!;
    private FlowLayoutPanel _flowCajas     = null!;
    private FlowLayoutPanel _flowArtefactos = null!;

    public CubicacionSCParamsDialog(CubicacionScConfig config)
    {
        _cfg = config ?? throw new ArgumentNullException(nameof(config));

        _tubTipos   = new List<string>(_cfg.TiposTuberia);
        _tubDiam    = new List<string>(_cfg.DiametrosTuberia);
        _condTipos  = new List<string>(_cfg.TiposConductor);
        _condSec    = new List<string>(_cfg.SeccionesConductor);
        _cajas      = new List<string>(_cfg.TiposCaja);
        _artefactos = new List<string>(_cfg.Artefactos);

        Text            = "Parámetros C.SC";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition   = FormStartPosition.CenterParent;
        MinimizeBox     = false;
        MaximizeBox     = true;
        ClientSize      = new Size(1200, 900);
        Font            = AppTheme.Fonts.Body();
        BackColor       = ScGrayBg;
        MinimumSize     = new Size(1020, 760);

        BuildUi();
    }

    private void BuildUi()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = AppTheme.Panel };
        header.Paint += (s, e) =>
        {
            using var pen = new Pen(ScLine);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };
        var lblTitle    = new Label { Text = "Parámetros C.SC", Font = AppTheme.Fonts.Title(), ForeColor = AppTheme.Navy, AutoSize = false, Location = new Point(18, 10), Size = new Size(420, 26) };
        var lblSubtitle = new Label { Text = "Catálogos y reglas de cálculo del proyecto", Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted, AutoSize = false, Location = new Point(20, 36), Size = new Size(520, 18) };
        var lnkDefaults = new Label
        {
            Text = "↺  Restaurar valores por defecto",
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.Blue, Cursor = Cursors.Hand,
            AutoSize = false, TextAlign = ContentAlignment.MiddleRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(ClientSize.Width - 290, 20),
            Size = new Size(270, 22)
        };
        lnkDefaults.Click += OnRestoreDefaults;
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);
        header.Controls.Add(lnkDefaults);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(14, 12, 14, 12) };
        footer.Paint += (s, e) => { using var pen = new Pen(ScLine); e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
        var btnGuardar  = MakeButton("Guardar parámetros", AppTheme.Navy, AppTheme.OnPrimary, 176); btnGuardar.Dock = DockStyle.Right; btnGuardar.DialogResult = DialogResult.OK;
        var btnCancelar = MakeButton("Cancelar", AppTheme.Panel, AppTheme.Muted, 110); btnCancelar.Dock = DockStyle.Right; btnCancelar.DialogResult = DialogResult.Cancel;
        footer.Controls.Add(btnGuardar);
        footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8, BackColor = AppTheme.Panel });
        footer.Controls.Add(btnCancelar);

        var body     = new Panel { Dock = DockStyle.Fill, BackColor = ScGrayBg, Padding = AppTheme.Pad(8) };
        var bodyGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, BackColor = ScGrayBg };
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        bodyGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 26));
        bodyGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        bodyGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
        bodyGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 18));
        body.Controls.Add(bodyGrid);

        // ── Tubería ──
        var cardTub  = NewCard();
        var tubInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.Transparent };
        tubInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); tubInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        tubInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));  tubInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        tubInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _flowTubTipos = ChipFlow(); _flowTubDiam = ChipFlow();
        tubInner.Controls.Add(SectionTitle("Tubería"), 0, 0);   tubInner.Controls.Add(SectionCaption("Tipos"), 0, 1);
        tubInner.Controls.Add(_flowTubTipos, 0, 2);             tubInner.Controls.Add(SectionCaption("Diámetros"), 0, 3);
        tubInner.Controls.Add(_flowTubDiam, 0, 4);              cardTub.Controls.Add(tubInner);

        // ── Conductor ──
        var cardCond  = NewCard();
        var condInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.Transparent };
        condInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); condInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        condInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));  condInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        condInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _flowCondTipos = ChipFlow(); _flowCondSec = ChipFlow();
        condInner.Controls.Add(SectionTitle("Conductor"), 0, 0);    condInner.Controls.Add(SectionCaption("Tipos de cable"), 0, 1);
        condInner.Controls.Add(_flowCondTipos, 0, 2);                condInner.Controls.Add(SectionCaption("Secciones (mm²)"), 0, 3);
        condInner.Controls.Add(_flowCondSec, 0, 4);                  cardCond.Controls.Add(condInner);

        // ── Sistemas ──
        var cardSis  = NewCard();
        var sisInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent };
        sisInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); sisInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        sisInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sisInner.Controls.Add(SectionTitle("Sistemas eléctricos · conductores y merma"), 0, 0);
        sisInner.Controls.Add(SectionCaption("Cada sistema define n° de conductores y la merma que aplica a los metros de conductor."), 0, 1);
        _gridSis = MakeSimpleGrid();
        _gridSis.Dock = DockStyle.Fill; _gridSis.ReadOnly = false; _gridSis.AllowUserToAddRows = true;
        _gridSis.EditMode = DataGridViewEditMode.EditOnEnter; _gridSis.BorderStyle = BorderStyle.None;
        _gridSis.BackgroundColor = AppTheme.Panel; _gridSis.RowHeadersVisible = false;
        _gridSis.DataError += (_, e) => e.ThrowException = false;
        _gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre",  HeaderText = "Sistema", Width = 200 });
        _gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cond",    HeaderText = "N° conductores", Width = 150, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Merma",   HeaderText = "Merma %", Width = 110, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Formula", HeaderText = "Fórmula resultante", Width = 220, ReadOnly = true, DefaultCellStyle = { ForeColor = ScFaint, BackColor = ScCalcBg } });
        _gridSis.Columns["Formula"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _gridSis.CellEndEdit += (_, e) => { if (e.RowIndex >= 0) UpdateSisFormula(_gridSis.Rows[e.RowIndex]); };
        sisInner.Controls.Add(_gridSis, 0, 2);
        cardSis.Controls.Add(sisInner);

        // ── Cajas ──
        var cardCaja  = NewCard();
        var cajaInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        cajaInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); cajaInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _flowCajas = ChipFlow();
        cajaInner.Controls.Add(SectionTitle("Tipos de caja"), 0, 0); cajaInner.Controls.Add(_flowCajas, 0, 1);
        cardCaja.Controls.Add(cajaInner);

        // ── Flexibles ──
        var cardFlex  = NewCard();
        var flexInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        flexInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); flexInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        flexInner.Controls.Add(SectionTitle("Tubería flexible (auto por diámetro)"), 0, 0);
        _gridFlex = MakeSimpleGrid();
        _gridFlex.Dock = DockStyle.Fill; _gridFlex.ReadOnly = false; _gridFlex.AllowUserToAddRows = true;
        _gridFlex.EditMode = DataGridViewEditMode.EditOnEnter; _gridFlex.BorderStyle = BorderStyle.None;
        _gridFlex.BackgroundColor = AppTheme.Panel; _gridFlex.RowHeadersVisible = false;
        _gridFlex.DataError += (_, e) => e.ThrowException = false;
        _gridFlex.Columns.Add(new DataGridViewTextBoxColumn { Name = "Diametro", HeaderText = "Diámetro",         Width = 96 });
        _gridFlex.Columns.Add(new DataGridViewTextBoxColumn { Name = "Flex",     HeaderText = "Tubería flexible", Width = 220 });
        _gridFlex.Columns.Add(new DataGridViewTextBoxColumn { Name = "MtsCaja",  HeaderText = "m / caja", Width = 90, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _gridFlex.Columns["Flex"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        flexInner.Controls.Add(_gridFlex, 0, 1);
        cardFlex.Controls.Add(flexInner);

        // ── Artefactos ──
        var cardArt  = NewCard();
        var artInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent };
        artInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); artInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 16));
        artInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        artInner.Controls.Add(SectionTitle("Artefactos"), 0, 0);
        artInner.Controls.Add(SectionCaption("Interruptores, enchufes y otros artefactos disponibles en la grilla de circuitos"), 0, 1);
        _flowArtefactos = ChipFlow();
        artInner.Controls.Add(_flowArtefactos, 0, 2);
        cardArt.Controls.Add(artInner);

        bodyGrid.Controls.Add(cardTub,  0, 0); bodyGrid.Controls.Add(cardCond, 1, 0);
        bodyGrid.Controls.Add(cardSis,  0, 1); bodyGrid.SetColumnSpan(cardSis, 2);
        bodyGrid.Controls.Add(cardCaja, 0, 2); bodyGrid.Controls.Add(cardFlex, 1, 2);
        bodyGrid.Controls.Add(cardArt,  0, 3); bodyGrid.SetColumnSpan(cardArt, 2);

        RenderAllChips();
        LoadGridsFrom(_cfg.Sistemas, _cfg.Flexibles);

        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);
        AcceptButton = btnGuardar;
        CancelButton = btnCancelar;

        btnGuardar.Click += OnSave;
    }

    private void OnSave(object? sender, EventArgs e)
    {
        _cfg.TiposTuberia       = _tubTipos.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _cfg.DiametrosTuberia   = _tubDiam.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _cfg.TiposConductor     = _condTipos.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _cfg.SeccionesConductor = _condSec.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _cfg.TiposCaja          = _cajas.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        _cfg.Artefactos         = _artefactos.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (_cfg.Artefactos.Count == 0) _cfg.Artefactos.AddRange(CubicacionScConfig.Default().Artefactos);

        _cfg.Sistemas = new List<SistemaSC>();
        foreach (DataGridViewRow r in _gridSis.Rows)
        {
            if (r.IsNewRow) continue;
            string nombre = (Convert.ToString(r.Cells["Nombre"].Value) ?? "").Trim();
            if (nombre.Length == 0) continue;
            _cfg.Sistemas.Add(new SistemaSC
            {
                Nombre         = nombre,
                NumConductores = ParseDec(Convert.ToString(r.Cells["Cond"].Value) ?? "", 3m),
                MermaPct       = ParseDec(Convert.ToString(r.Cells["Merma"].Value) ?? "", 0m)
            });
        }
        if (_cfg.Sistemas.Count == 0) _cfg.Sistemas.AddRange(CubicacionScConfig.Default().Sistemas);

        _cfg.Flexibles = new List<FlexibleMapSC>();
        foreach (DataGridViewRow r in _gridFlex.Rows)
        {
            if (r.IsNewRow) continue;
            string diam = (Convert.ToString(r.Cells["Diametro"].Value) ?? "").Trim();
            string flex = (Convert.ToString(r.Cells["Flex"].Value) ?? "").Trim();
            if (diam.Length == 0 || flex.Length == 0) continue;
            _cfg.Flexibles.Add(new FlexibleMapSC
            {
                Diametro      = diam,
                TipoFlexible  = flex,
                MetrosPorCaja = ParseDec(Convert.ToString(r.Cells["MtsCaja"].Value) ?? "", 0m)
            });
        }
    }

    private void OnRestoreDefaults(object? sender, EventArgs e)
    {
        if (MessageBox.Show(this, "¿Restaurar todos los parámetros C.SC a los valores por defecto?",
                "Parámetros C.SC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        var def = CubicacionScConfig.Default();
        _tubTipos   = new List<string>(def.TiposTuberia);
        _tubDiam    = new List<string>(def.DiametrosTuberia);
        _condTipos  = new List<string>(def.TiposConductor);
        _condSec    = new List<string>(def.SeccionesConductor);
        _cajas      = new List<string>(def.TiposCaja);
        _artefactos = new List<string>(def.Artefactos);
        RenderAllChips();
        LoadGridsFrom(def.Sistemas, def.Flexibles);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void UpdateSisFormula(DataGridViewRow r)
    {
        if (r.IsNewRow) return;
        decimal cond  = ParseDec(Convert.ToString(r.Cells["Cond"].Value) ?? "", 0m);
        decimal merma = ParseDec(Convert.ToString(r.Cells["Merma"].Value) ?? "", 0m);
        r.Cells["Formula"].Value = $"largo × {FormatNum(cond)} × {(1m + merma / 100m).ToString("0.00", CultureInfo.CurrentCulture)}";
    }

    private void LoadGridsFrom(IEnumerable<SistemaSC> sistemas, IEnumerable<FlexibleMapSC> flexibles)
    {
        _gridSis.Rows.Clear();
        foreach (var s in sistemas)
        {
            int i = _gridSis.Rows.Add(s.Nombre, FormatNum(s.NumConductores), FormatNum(s.MermaPct), "");
            UpdateSisFormula(_gridSis.Rows[i]);
        }
        _gridFlex.Rows.Clear();
        foreach (var f in flexibles)
            _gridFlex.Rows.Add(f.Diametro, f.TipoFlexible, FormatNum(f.MetrosPorCaja));
    }

    private void RenderAllChips()
    {
        RenderChips(_flowTubTipos,   _tubTipos,   ScPurpleBg, ScPurpleFg);
        RenderChips(_flowTubDiam,    _tubDiam,    ScGrayBg,   AppTheme.TextDark);
        RenderChips(_flowCondTipos,  _condTipos,  ScTealBg,   ScTealFg);
        RenderChips(_flowCondSec,    _condSec,    ScGrayBg,   AppTheme.TextDark);
        RenderChips(_flowCajas,      _cajas,      ScGrayBg,   AppTheme.TextDark);
        RenderChips(_flowArtefactos, _artefactos, ScAmberBg,  ScAmberFg);
    }

    private void RenderChips(FlowLayoutPanel flow, List<string> items, Color bg, Color fg)
    {
        flow.SuspendLayout();
        flow.Controls.Clear();
        foreach (var it in items.ToList())
        {
            var val  = it;
            var chip = MakeChip($"{val}   ✕", bg, fg, false);
            chip.Cursor = Cursors.Hand;
            _toolTip.SetToolTip(chip, "Clic para quitar");
            chip.Click += (_, _) => { items.Remove(val); RenderChips(flow, items, bg, fg); };
            flow.Controls.Add(chip);
        }
        var add = MakeChip("  +  ", AppTheme.OnPrimary, ScFaint, true);
        add.Cursor = Cursors.Hand;
        _toolTip.SetToolTip(add, "Agregar valor");
        add.Click += (_, _) =>
        {
            string nuevo = PromptScValue("Agregar valor");
            if (nuevo.Length > 0 && !items.Contains(nuevo, StringComparer.OrdinalIgnoreCase))
            { items.Add(nuevo); RenderChips(flow, items, bg, fg); }
        };
        flow.Controls.Add(add);
        flow.ResumeLayout();
    }

    private string PromptScValue(string titulo)
    {
        using var f = new Form
        {
            Text = titulo, FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false, MaximizeBox = false,
            ClientSize = new Size(340, 116), Font = AppTheme.Fonts.Body(), BackColor = AppTheme.Panel
        };
        var tb     = new TextBox { Left = 16, Top = 18, Width = 308, Font = AppTheme.Fonts.Body() };
        var ok     = MakeButton("Agregar",   AppTheme.Navy, AppTheme.OnPrimary, 100); ok.SetBounds(224, 62, 100, 34); ok.DialogResult = DialogResult.OK;
        var cancel = MakeButton("Cancelar",  AppTheme.Panel, AppTheme.Muted,   96);  cancel.SetBounds(120, 62, 96, 34);  cancel.DialogResult = DialogResult.Cancel;
        f.Controls.AddRange(new Control[] { tb, ok, cancel });
        f.AcceptButton = ok; f.CancelButton = cancel;
        return f.ShowDialog(this) == DialogResult.OK ? tb.Text.Trim() : "";
    }

    private Panel MakeChip(string text, Color bg, Color fg, bool dashed)
    {
        var font = AppTheme.Fonts.Caption(FontStyle.Bold);
        var size = TextRenderer.MeasureText(text, font);
        var chip = new Panel { Height = 26, Width = size.Width + 20, Margin = AppTheme.Pad(0, 0, 7, 7), BackColor = Color.Transparent };
        chip.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, chip.Width - 1, chip.Height - 1);
            using var path = RoundedRect(r, 11);
            if (dashed) { using var p = new Pen(ScLine) { DashStyle = DashStyle.Dash }; e.Graphics.DrawPath(p, path); }
            else        { using var b = new SolidBrush(bg); e.Graphics.FillPath(b, path); }
            TextRenderer.DrawText(e.Graphics, text, font, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        return chip;
    }

    private Panel NewCard()
    {
        var c = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Margin = AppTheme.Pad(6), Padding = AppTheme.Pad(16, 12, 16, 12) };
        c.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path   = RoundedRect(new Rectangle(0, 0, c.Width - 1, c.Height - 1), 10);
            using var border = new Pen(ScLine);
            e.Graphics.DrawPath(border, path);
        };
        return c;
    }

    private static FlowLayoutPanel ChipFlow() => new() { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true, BackColor = Color.Transparent, Margin = AppTheme.Pad(0), Padding = AppTheme.Pad(0, 2, 0, 0) };
    private static Label SectionTitle(string text)   => new() { Dock = DockStyle.Fill, Text = text, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.Navy, TextAlign = ContentAlignment.MiddleLeft };
    private static Label SectionCaption(string text) => new() { Dock = DockStyle.Fill, Text = text, Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.BottomLeft };

    private static Button MakeButton(string text, Color bg, Color fg, int width)
    {
        var b = new Button
        {
            Text      = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = fg,
            Width     = width,
            Height    = 34,
            Font      = AppTheme.Fonts.Body(FontStyle.Bold),
            Cursor    = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    private static DataGridView MakeSimpleGrid()
    {
        var g = new DataGridView
        {
            BackgroundColor       = AppTheme.Panel,
            BorderStyle           = BorderStyle.None,
            AllowUserToAddRows    = true,
            AllowUserToDeleteRows = true,
            RowHeadersVisible     = false,
            SelectionMode         = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode   = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor             = AppTheme.BorderSoft,
            ColumnHeadersHeight   = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate           = { Height = AppTheme.Metrics.GridRowHeight },
            Font                  = AppTheme.Fonts.Table()
        };
        g.ColumnHeadersDefaultCellStyle.BackColor  = AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor  = AppTheme.TextDark;
        g.ColumnHeadersDefaultCellStyle.Font       = AppTheme.Fonts.Table(FontStyle.Bold);
        g.DefaultCellStyle.BackColor               = AppTheme.Panel;
        g.DefaultCellStyle.ForeColor               = AppTheme.TextDark;
        g.DefaultCellStyle.SelectionBackColor      = AppTheme.LightBlue;
        g.DefaultCellStyle.SelectionForeColor      = AppTheme.TextDark;
        return g;
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d    = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X,          r.Y,          d, d, 180, 90);
        path.AddArc(r.Right - d,  r.Y,          d, d, 270, 90);
        path.AddArc(r.Right - d,  r.Bottom - d, d, d,   0, 90);
        path.AddArc(r.X,          r.Bottom - d, d, d,  90, 90);
        path.CloseFigure();
        return path;
    }

    private static string FormatNum(decimal v) =>
        v == 0m ? "" : v.ToString("0.##", CultureInfo.CurrentCulture);

    private static decimal ParseDec(string raw, decimal fallback)
    {
        raw = raw.Trim();
        if (raw.Length == 0) return 0m;
        if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal v)) return v;
        if (decimal.TryParse(raw.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out v)) return v;
        return fallback;
    }
}

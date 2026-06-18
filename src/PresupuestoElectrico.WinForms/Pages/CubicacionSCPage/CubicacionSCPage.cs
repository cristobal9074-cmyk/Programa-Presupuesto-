using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class CubicacionSCPage : IAppPageRenderer, IWin32Window
{
    // ── Catálogos estáticos ───────────────────────────────────────────────────
    private static readonly string[] ScInterruptores =
    {
        "", "INT 9/12", "INT 9/15", "INT 9/24", "INT 9/32",
        "INT 9/12+IDRO", "INT 9/15+IDRO", "INT 9/24+IDRO", "INT 9/32+IDRO"
    };
    private static readonly string[] ScEnchufes =
    {
        "", "ENCH S10", "ENCH D10", "ENCH T10", "ENCH S16", "ENCH D16", "ENCH T16",
        "ENCH S10+IDRO", "ENCH D10+IDRO", "ENCH T10+IDRO", "ENCH S16+IDRO", "ENCH D16+IDRO", "ENCH T16+IDRO",
        "ENCH MONO", "ENCH TRIFA"
    };
    private static readonly (string Code, string Name)[] ScTipoOptions =
        { ("A", "Alumbrado"), ("E", "Enchufe"), ("C", "Clima") };
    private static readonly (string Code, string Name)[] ScEstadoOptions =
        { ("A", "Activo"), ("R", "Reserva equipada"), ("D", "Disponible") };

    private static readonly (string Titulo, string Desde, string Hasta, Color Bg, Color Fg)[] ScGruposColumnas =
    {
        ("CIRCUITO",      "Numero",  "Largo",    Color.FromArgb(241, 239, 232), Color.FromArgb(95, 94, 90)),
        ("CANALIZACIÓN",  "TubTipo", "TubM",     Color.FromArgb(238, 237, 254), Color.FromArgb(60, 52, 137)),
        ("DERIVACIÓN",    "CondDer", "DerivM",   Color.FromArgb(225, 245, 238), Color.FromArgb(8, 80, 65)),
        ("DISTRIBUCIÓN",  "CondDis", "DistribM", Color.FromArgb(230, 241, 251), Color.FromArgb(12, 68, 124)),
        ("ARTEFACTOS",    "Artefactos", "Artefactos", Color.FromArgb(250, 238, 218), Color.FromArgb(133, 79, 11))
    };

    // ── Paleta de colores ─────────────────────────────────────────────────────
    private static Color ScPurpleBg  => AppTheme.InfoSoft;
    private static Color ScPurpleFg  => AppTheme.Navy;
    private static Color ScPurpleMid => AppTheme.Blue;
    private static Color ScTealBg    => AppTheme.SuccessSoft;
    private static Color ScTealFg    => AppTheme.SuccessFg;
    private static Color ScTealMid   => AppTheme.Green;
    private static Color ScAmberBg   => AppTheme.WarningSoft;
    private static Color ScAmberFg   => AppTheme.WarningFg;
    private static Color ScGrayBg    => AppTheme.PanelSoft;
    private static Color ScCalcBg    => AppTheme.Bg;
    private static Color ScLine      => AppTheme.Border;
    private static Color ScFaint     => AppTheme.Muted;

    // ── Campos de instancia ───────────────────────────────────────────────────
    private readonly IShellHost host;

    private ListBox listTablerosSC = new();
    private DataGridView gridCircuitosSC = new();
    private FlowLayoutPanel panelResumenSC = new();
    private FlowLayoutPanel panelResumenKpiSC = new();
    private FlowLayoutPanel panelKpiSC = new();
    private Panel panelScBoardHeader = new();
    private Label lblScBoardTitle = new();
    private Label lblScBoardSubtitle = new();
    private Panel panelEmptySC = new();
    private Label lblResumenSCFooter = new();
    private readonly ToolTip resumenSCToolTip = new();
    private int cubicacionScSelectedIndex = -1;
    private bool cubicacionScLoadingGrid;
    private bool cubicacionScLoadingDetail;
    private DataGridView gridArtefactosSC = new();
    private Label lblDetalleArtefactosSC = new();
    private Label lblTotalesSC = new();
    private readonly List<(Control Control, Action<CircuitoSCRow> Load, Action<CircuitoSCRow> Save)> artefactoEditorsSC = new();
    private bool scGridEventsWired;
    private string? scLastSentHash;
    private Button? btnEnviarSC;
    private readonly Stack<string> scUndoStack = new();
    private System.Windows.Forms.Timer? scAutoSyncTimer;
    private Label? lblScSyncStatus;

    // ── Constructor ───────────────────────────────────────────────────────────
    public CubicacionSCPage(IShellHost host)
    {
        this.host = host;
    }

    // ── IAppPageRenderer ──────────────────────────────────────────────────────
    public NavigationPage Page => NavigationPage.CubicacionSC;

    // ── IWin32Window ──────────────────────────────────────────────────────────
    IntPtr IWin32Window.Handle => host.Workspace.FindForm()?.Handle ?? IntPtr.Zero;

    // ── Propiedades ───────────────────────────────────────────────────────────
    private List<CuadroCargaSCRow> CubicacionScData => host.ProjectSession.Data.CubicacionSC;

    private CubicacionScConfig ScConfig
    {
        get
        {
            var cfg = host.ProjectSession.Data.CubicacionScConfig;
            if (cfg == null)
            {
                cfg = CubicacionScConfig.Default();
                host.ProjectSession.Data.CubicacionScConfig = cfg;
            }
            var def = CubicacionScConfig.Default();
            if (cfg.TiposTuberia.Count == 0)       cfg.TiposTuberia.AddRange(def.TiposTuberia);
            if (cfg.DiametrosTuberia.Count == 0)   cfg.DiametrosTuberia.AddRange(def.DiametrosTuberia);
            if (cfg.TiposConductor.Count == 0)     cfg.TiposConductor.AddRange(def.TiposConductor);
            if (cfg.SeccionesConductor.Count == 0) cfg.SeccionesConductor.AddRange(def.SeccionesConductor);
            if (cfg.TiposCaja.Count == 0)          cfg.TiposCaja.AddRange(def.TiposCaja);
            if (cfg.Sistemas.Count == 0)           cfg.Sistemas.AddRange(def.Sistemas);
            if (cfg.Flexibles.Count == 0)          cfg.Flexibles.AddRange(def.Flexibles);
            if (cfg.Artefactos.Count == 0)         cfg.Artefactos.AddRange(def.Artefactos);
            return cfg;
        }
    }

    private CuadroCargaSCRow? CurrentCuadroSC =>
        cubicacionScSelectedIndex >= 0 && cubicacionScSelectedIndex < CubicacionScData.Count
            ? CubicacionScData[cubicacionScSelectedIndex]
            : null;

    private string[] ScCatalogoArtefactos =>
        ScConfig.Artefactos.Where(s => s.Length > 0).ToArray();

    private int ScBandHeightSC => ScDpi(16);

    // ── Entrada principal ─────────────────────────────────────────────────────
    public void Render()
    {
        host.ClearWorkspace();
        host.Workspace.Controls.Add(BuildCubicacionSCCard());
        if (CubicacionScData.Count > 0 && cubicacionScSelectedIndex < 0)
            cubicacionScSelectedIndex = 0;
        ReloadTablerosSCList();
    }

    // ── Proxies ───────────────────────────────────────────────────────────────
    private void ShowToast(string title, string message = "", ToastKind kind = ToastKind.Info, int durationMs = 4200)
        => host.ShowToast(title, message, kind, durationMs);

    private void MarkProjectDirty(params string[] _) => host.MarkProjectDirty();

    // ── Win32 para smooth-update ──────────────────────────────────────────────
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    private const int WM_SETREDRAW = 0x000B;

    // ── BuildCubicacionSCCard ─────────────────────────────────────────────────
    private Panel BuildCubicacionSCCard()
    {
        var card = CleanCard(
            "CUBICACIÓN SERVICIOS COMUNES (C.SC)",
            "Cubicación por circuitos: tableros, derivación/distribución calculadas y resumen de materiales en vivo");

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = Color.FromArgb(246, 248, 252),
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ScDpi(172)));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ScDpi(212)));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        card.Controls.Add(root);
        root.BringToFront();

        // ---- Toolbar superior (ocupa las 3 columnas) ----
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            WrapContents = false,
            Margin = AppTheme.Pad(0)
        };
        root.SetColumnSpan(bar, 3);

        var tips = new ToolTip();
        Button Tool(string text, Color bg, Color fg, int w, string tip, Action onClick)
        {
            var b = ActionButton(text, bg, fg, w);
            b.Click += (_, _) => onClick();
            tips.SetToolTip(b, tip);
            bar.Controls.Add(b);
            return b;
        }
        Label Sep()
        {
            var s = new Label { AutoSize = false, Width = 1, Height = 30, BackColor = ScLine, Margin = AppTheme.Pad(7, 5, 7, 0) };
            bar.Controls.Add(s);
            return s;
        }

        Tool("+ Tablero",    AppTheme.Navy,  Color.White,  102, "Crear un cuadro de carga nuevo (Ctrl+T)",                                                                                  AddTableroSC);
        Tool("Editar",       Color.White,    AppTheme.Navy,  78, "Editar nombre y espacios del tablero seleccionado",                                                                        EditTableroSC);
        Tool("Quitar",       Color.White,    AppTheme.Red,   82, "Eliminar el tablero seleccionado y sus circuitos",                                                                         RemoveTableroSC);
        Sep();
        Tool("+ Circuito",   Color.White,    AppTheme.Navy, 100, "Agregar un circuito al tablero actual",                                                                                   AddCircuitoSC);
        Tool("Crear lote",   Color.White,    AppTheme.Navy, 104, "Crear varios circuitos de una vez por grupos de tipo",                                                                     ShowBatchCircuitosSCDialog);
        Tool("Quitar circuito", Color.White, AppTheme.Red,  126, "Eliminar el circuito seleccionado",                                                                                       RemoveCircuitoSC);
        Sep();
        Tool("Parámetros",   Color.White,    AppTheme.Navy, 108, "Catálogos y reglas de cálculo C.SC: tuberías, conductores, cajas, sistemas (n° conductores y merma) y tubería flexible por diámetro", ShowCubicacionScParamsDialog);
        btnEnviarSC = Tool("Enviar a presupuesto", AppTheme.Green, Color.White, 178, "Volcar el resumen de materiales a la partida C.SC del Itemizado",                                      SendCubicacionSCToBudget);
        Sep();
        Tool("Exportar Excel", Color.White,  AppTheme.Navy, 120, "Exportar el resumen de materiales C.SC a un archivo Excel",                                                               ExportarResumenSCExcel);

        lblScSyncStatus = new Label
        {
            AutoSize = false,
            Width = 160,
            Height = 30,
            Text = "",
            Font = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(10, 0, 0, 0)
        };
        bar.Controls.Add(lblScSyncStatus);
        root.Controls.Add(bar, 0, 0);

        // ---- Panel izquierdo: cuadros de carga ----
        var left = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(10), Margin = AppTheme.Pad(0, 0, 10, 0) };
        left.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var border = new Pen(Color.FromArgb(218, 227, 239));
            using var path = RoundedRectSC(new Rectangle(0, 0, left.Width - 1, left.Height - 1), 8);
            e.Graphics.DrawPath(border, path);
        };
        var leftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        leftLayout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "TABLEROS",
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.Navy,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        listTablerosSC = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Body(),
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            IntegralHeight = false,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = ScDpi(48)
        };
        listTablerosSC.DrawItem += DrawTableroSCItem;
        listTablerosSC.SelectedIndexChanged += (_, _) =>
        {
            if (listTablerosSC.SelectedIndex >= 0 && listTablerosSC.SelectedIndex != cubicacionScSelectedIndex)
            {
                cubicacionScSelectedIndex = listTablerosSC.SelectedIndex;
                ReloadCircuitosSCGrid();
            }
        };
        listTablerosSC.DoubleClick += (_, _) => EditTableroSC();
        tips.SetToolTip(listTablerosSC, "Doble clic para renombrar el tablero o cambiar sus circuitos proyectados");
        leftLayout.Controls.Add(listTablerosSC, 0, 1);
        left.Controls.Add(leftLayout);
        root.Controls.Add(left, 0, 1);
        root.SetRowSpan(left, 2);

        // ---- Grilla central de circuitos ----
        var center = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        center.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(60)));
        center.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        center.RowStyles.Add(new RowStyle(SizeType.Absolute, ScDpi(148)));
        panelScBoardHeader = BuildTableroHeaderSC();
        center.Controls.Add(panelScBoardHeader, 0, 0);

        var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(0), Margin = AppTheme.Pad(0, 8, 0, 0) };
        gridHost.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var border = new Pen(Color.FromArgb(218, 227, 239));
            using var path = RoundedRectSC(new Rectangle(0, 0, gridHost.Width - 1, gridHost.Height - 1), 8);
            e.Graphics.DrawPath(border, path);
        };
        gridCircuitosSC = MakeGrid();
        gridCircuitosSC.Dock = DockStyle.Fill;
        gridCircuitosSC.ReadOnly = false;
        gridCircuitosSC.AllowUserToAddRows = false;
        gridCircuitosSC.EditMode = DataGridViewEditMode.EditOnEnter;
        gridCircuitosSC.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        gridCircuitosSC.RowTemplate.Height = 28;
        BuildCircuitosSCColumns();
        gridCircuitosSC.CellValueChanged += GridCircuitosSC_CellValueChanged;
        gridCircuitosSC.CellPainting += GridCircuitosSC_CellPainting;
        gridCircuitosSC.DataError += (_, e) => e.ThrowException = false;
        gridHost.Controls.Add(gridCircuitosSC);
        var artefactosPanel = BuildArtefactosDetailSC();
        artefactosPanel.Dock = DockStyle.Fill;
        gridCircuitosSC.SelectionChanged += (_, _) => { if (!cubicacionScLoadingGrid) LoadArtefactosDetailSC(); };
        gridCircuitosSC.CurrentCellChanged += (_, _) => gridCircuitosSC.Invalidate();

        panelEmptySC = BuildEmptyStateSC();
        gridHost.Controls.Add(panelEmptySC);
        panelEmptySC.BringToFront();
        center.Controls.Add(gridHost, 0, 1);
        center.Controls.Add(artefactosPanel, 0, 2);
        root.Controls.Add(center, 1, 1);

        // ---- Leyenda bajo la grilla ----
        var legend = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Tipo:  A alumbrado · E enchufe · C clima         Estado:  ● A activo (cubica todo) · ◌ D disponible (no cubica)         Sistema:  M monofásico · E emergencia · T trifásico",
            Font = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            BackColor = Color.FromArgb(250, 250, 247),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(10, 0, 0, 0),
            Margin = AppTheme.Pad(0, 6, 0, 0)
        };
        legend.Paint += (s, e) =>
        {
            using var pen = new Pen(ScLine);
            e.Graphics.DrawLine(pen, 0, 0, legend.Width, 0);
        };
        root.Controls.Add(legend, 1, 2);

        // ---- Panel derecho: resumen de materiales como tarjetas ----
        var right = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(10), Margin = AppTheme.Pad(10, 0, 0, 0) };
        right.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var border = new Pen(Color.FromArgb(218, 227, 239));
            using var path = RoundedRectSC(new Rectangle(0, 0, right.Width - 1, right.Height - 1), 8);
            e.Graphics.DrawPath(border, path);
        };
        var rightLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent };
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        rightLayout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "RESUMEN EJECUTIVO",
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.Navy,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        panelResumenKpiSC = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0, 2, 0, 4)
        };
        rightLayout.Controls.Add(panelResumenKpiSC, 0, 1);
        EnableDoubleBuffer(panelResumenKpiSC);

        panelResumenSC = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        rightLayout.Controls.Add(panelResumenSC, 0, 2);
        EnableDoubleBuffer(panelResumenSC);

        lblResumenSCFooter = new Label
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = ScTealFg,
            BackColor = ScTealBg,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(10, 0, 8, 0),
            Margin = AppTheme.Pad(0, 8, 0, 0)
        };
        rightLayout.Controls.Add(lblResumenSCFooter, 0, 3);
        right.Controls.Add(rightLayout);
        root.Controls.Add(right, 2, 1);
        root.SetRowSpan(right, 2);

        return card;
    }

    // ── BuildTableroHeaderSC ──────────────────────────────────────────────────
    private Panel BuildTableroHeaderSC()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = AppTheme.Pad(12, 4, 12, 4),
            Margin = AppTheme.Pad(0)
        };
        panel.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var border = new Pen(Color.FromArgb(218, 227, 239));
            using var path = RoundedRectSC(new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), 8);
            e.Graphics.DrawPath(border, path);
            using var accent = new SolidBrush(AppTheme.Navy);
            e.Graphics.FillRectangle(accent, new Rectangle(0, 0, 4, panel.Height));
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 310));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var titleHost = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Color.Transparent };
        titleHost.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        titleHost.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        lblScBoardTitle = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Tablero sin seleccionar",
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        };
        lblScBoardSubtitle = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Cree un tablero para comenzar",
            Font = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        };
        titleHost.Controls.Add(lblScBoardTitle, 0, 0);
        titleHost.Controls.Add(lblScBoardSubtitle, 0, 1);

        panelKpiSC = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0, 12, 0, 0)
        };

        layout.Controls.Add(titleHost, 0, 0);
        layout.Controls.Add(panelKpiSC, 1, 0);
        panel.Controls.Add(layout);
        return panel;
    }

    // ── BuildEmptyStateSC ─────────────────────────────────────────────────────
    private Panel BuildEmptyStateSC()
    {
        var overlay = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Visible = false };
        var inner = new Panel { Width = 440, Height = 196, BackColor = Color.White };
        inner.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 46,
            Text = "⚡",
            Font = new Font(AppTheme.Fonts.Body().FontFamily, 22f),
            ForeColor = ScPurpleMid,
            TextAlign = ContentAlignment.MiddleCenter
        });
        inner.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = "Comience su cubicación por circuitos",
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.MiddleCenter
        });
        inner.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 44,
            Text = "Cree un cuadro de carga (tablero), luego use Lote… para generar\nlos circuitos por grupos: alumbrado, enchufes, fuerza y disponibles.",
            Font = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.MiddleCenter
        });
        var cta = ActionButton("+ Crear primer tablero", AppTheme.Navy, Color.White, 190);
        cta.Click += (_, _) => AddTableroSC();
        var ctaHost = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White };
        ctaHost.Controls.Add(cta);
        ctaHost.Resize += (_, _) => cta.Location = new Point((ctaHost.Width - cta.Width) / 2, 10);
        inner.Controls.Add(ctaHost);
        ctaHost.BringToFront();

        overlay.Controls.Add(inner);
        overlay.Resize += (_, _) => inner.Location = new Point(
            Math.Max(0, (overlay.Width - inner.Width) / 2),
            Math.Max(0, (overlay.Height - inner.Height) / 3));
        return overlay;
    }

    // ── BuildArtefactosDetailSC ───────────────────────────────────────────────
    private Panel BuildArtefactosDetailSC()
    {
        artefactoEditorsSC.Clear();
        var panel = new Panel { Height = 148, BackColor = Color.White, Padding = AppTheme.Pad(12, 4, 12, 4) };
        panel.Paint += (s, e) =>
        {
            using var pen = new Pen(ScLine);
            e.Graphics.DrawLine(pen, 0, 0, panel.Width, 0);
            using var accent = new Pen(Color.FromArgb(239, 159, 39), 3);
            e.Graphics.DrawLine(accent, 0, 1, 0, panel.Height);
        };

        lblDetalleArtefactosSC = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = "Artefactos del circuito — seleccione un circuito en la grilla",
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft
        };
        panel.Controls.Add(lblDetalleArtefactosSC);

        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ScDpi(470)));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 24));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(split);
        split.BringToFront();

        // Izquierda: lista de artefactos del circuito con cantidades.
        var listHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = AppTheme.Pad(0) };
        listHost.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        listHost.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var listHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent, Margin = AppTheme.Pad(0) };
        listHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        listHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102));
        listHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
        listHeader.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "PROTECCIONES Y ARTEFACTOS",
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = ScFaint,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var btnAddArt = ActionButton("+ Agregar", Color.White, AppTheme.Navy, 96);
        btnAddArt.Height = 24;
        btnAddArt.Font = AppTheme.Fonts.Caption(FontStyle.Bold);
        btnAddArt.Margin = AppTheme.Pad(0, 2, 6, 0);
        btnAddArt.Click += (_, _) =>
        {
            var circuito = SelectedCircuitoSC();
            if (circuito == null)
            {
                ShowToast("Seleccione un circuito", "Haga clic en una fila de la grilla para asignarle artefactos.", ToastKind.Warning);
                return;
            }
            if (!circuito.EsActivo && !circuito.EsReservaEquipada)
            {
                ShowToast("Circuito disponible", "Un circuito Disponible no cubica artefactos. Cambie su estado a Activo.", ToastKind.Warning);
                return;
            }
            cubicacionScLoadingDetail = true;
            try
            {
                int idx = gridArtefactosSC.Rows.Add(ScCatalogoArtefactos[0], "1");
                gridArtefactosSC.CurrentCell = gridArtefactosSC.Rows[idx].Cells["Art"];
            }
            finally { cubicacionScLoadingDetail = false; }
            SaveArtefactosListSC();
        };
        listHeader.Controls.Add(btnAddArt, 1, 0);

        var btnDelArt = ActionButton("Quitar", Color.White, AppTheme.Muted, 70);
        btnDelArt.Height = 24;
        btnDelArt.Font = AppTheme.Fonts.Caption();
        btnDelArt.Margin = AppTheme.Pad(0, 2, 0, 0);
        btnDelArt.Click += (_, _) =>
        {
            if (SelectedCircuitoSC() == null || gridArtefactosSC.CurrentRow == null) return;
            cubicacionScLoadingDetail = true;
            try { gridArtefactosSC.Rows.Remove(gridArtefactosSC.CurrentRow); }
            finally { cubicacionScLoadingDetail = false; }
            SaveArtefactosListSC();
        };
        listHeader.Controls.Add(btnDelArt, 2, 0);
        listHost.Controls.Add(listHeader, 0, 0);

        gridArtefactosSC = MakeGrid();
        gridArtefactosSC.Dock = DockStyle.Fill;
        gridArtefactosSC.ReadOnly = false;
        gridArtefactosSC.AllowUserToAddRows = false;
        gridArtefactosSC.EditMode = DataGridViewEditMode.EditOnEnter;
        gridArtefactosSC.ColumnHeadersHeight = 26;
        gridArtefactosSC.RowTemplate.Height = 27;
        gridArtefactosSC.BackgroundColor = Color.White;
        gridArtefactosSC.DataError += (_, e) => e.ThrowException = false;
        var colArt = new DataGridViewComboBoxColumn
        {
            Name = "Art",
            HeaderText = "Artefacto",
            Width = ScDpi(330),
            MinimumWidth = ScDpi(200),
            FlatStyle = FlatStyle.Flat,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
            DataSource = ScCatalogoArtefactos.ToList()
        };
        gridArtefactosSC.Columns.Add(colArt);
        gridArtefactosSC.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Cant",
            HeaderText = "Cantidad",
            Width = ScDpi(88),
            MinimumWidth = ScDpi(70),
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight }
        });
        gridArtefactosSC.CellValueChanged += (_, e) =>
        {
            if (cubicacionScLoadingDetail || e.RowIndex < 0) return;
            SaveArtefactosListSC();
        };
        gridArtefactosSC.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
            if (gridArtefactosSC.CurrentCell?.RowIndex == e.RowIndex && gridArtefactosSC.IsCurrentCellInEditMode) return;
            e.PaintBackground(e.CellBounds, true);
            TextRenderer.DrawText(e.Graphics!, Convert.ToString(e.FormattedValue),
                e.CellStyle?.Font ?? AppTheme.Fonts.Table(),
                new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y, e.CellBounds.Width - 12, e.CellBounds.Height),
                e.CellStyle?.ForeColor ?? AppTheme.TextDark,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.Handled = true;
        };
        listHost.Controls.Add(gridArtefactosSC, 0, 1);
        split.Controls.Add(listHost, 0, 0);

        // Separador vertical entre las dos secciones de la ficha.
        var divider = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = AppTheme.Pad(0) };
        divider.Paint += (s, e) =>
        {
            using var pen = new Pen(ScLine);
            e.Graphics.DrawLine(pen, divider.Width / 2, 4, divider.Width / 2, divider.Height - 8);
        };
        split.Controls.Add(divider, 1, 0);

        // Derecha: cantidades rápidas del circuito.
        var rightHost = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = AppTheme.Pad(0) };
        rightHost.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        rightHost.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rightHost.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "CANTIDADES DEL CIRCUITO",
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = ScFaint,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        rightHost.Controls.Add(flow, 0, 1);
        split.Controls.Add(rightHost, 2, 0);

        Control Field(string label, Control editor, int width)
        {
            var host = new Panel { Width = ScDpi(width), Height = ScDpi(46), BackColor = Color.Transparent, Margin = AppTheme.Pad(0, 1, 10, 2) };
            host.Controls.Add(new Label
            {
                Dock = DockStyle.Top,
                Height = 16,
                Text = label,
                Font = AppTheme.Fonts.Caption(),
                ForeColor = AppTheme.Muted,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.BottomLeft
            });
            editor.Dock = DockStyle.Fill;
            var editorHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            editorHost.Controls.Add(editor);
            host.Controls.Add(editorHost);
            editorHost.BringToFront();
            flow.Controls.Add(host);
            return editor;
        }

        void OnEdited()
        {
            if (cubicacionScLoadingDetail) return;
            var circuito = SelectedCircuitoSC();
            if (circuito == null) return;
            foreach (var ed in artefactoEditorsSC) ed.Save(circuito);
            if (gridCircuitosSC.CurrentRow != null)
                gridCircuitosSC.CurrentRow.Cells["Artefactos"].Value = ScArtefactosResumen(circuito);
            MarkProjectDirty("cubicacion");
            RefreshResumenSC();
        }

        NumericUpDown NumField(string label, int width, Func<CircuitoSCRow, decimal> get, Action<CircuitoSCRow, decimal> set, int decimals = 0)
        {
            var nud = new NumericUpDown { Minimum = 0, Maximum = 100000, DecimalPlaces = decimals, Font = AppTheme.Fonts.Table(), TextAlign = HorizontalAlignment.Right };
            nud.ValueChanged += (_, _) => OnEdited();
            Field(label, nud, width);
            artefactoEditorsSC.Add((nud,
                c => nud.Value = Math.Min(nud.Maximum, Math.Max(0, get(c))),
                c => set(c, nud.Value)));
            return nud;
        }

        NumField("Sensores movimiento", 138, c => c.SensoresMovimiento, (c, v) => c.SensoresMovimiento = v);
        NumField("Señaléticas",         100, c => c.Senaleticas,        (c, v) => c.Senaleticas = v);
        NumField("Cinta LED (m)",        100, c => c.CintaLedMts,       (c, v) => c.CintaLedMts = v, decimals: 1);
        NumField("Montaje luminarias",  130, c => c.MontajesAlumbrado,  (c, v) => c.MontajesAlumbrado = v);
        NumField("Caja 5/8",             84, c => c.Cajas58,            (c, v) => c.Cajas58 = v);
        NumField("Caja 100x100",         96, c => c.Cajas100x100,       (c, v) => c.Cajas100x100 = v);
        NumField("Caja 100x65",          96, c => c.Cajas100x65,        (c, v) => c.Cajas100x65 = v);

        return panel;
    }

    private CircuitoSCRow? SelectedCircuitoSC()
    {
        var cuadro = CurrentCuadroSC;
        if (cuadro == null || gridCircuitosSC.CurrentRow == null) return null;
        return cuadro.Circuitos.FirstOrDefault(c => c.Id == (gridCircuitosSC.CurrentRow.Tag as string));
    }

    private void SaveArtefactosListSC()
    {
        var circuito = SelectedCircuitoSC();
        if (circuito == null) return;
        circuito.Artefactos.Clear();
        foreach (DataGridViewRow r in gridArtefactosSC.Rows)
        {
            string nombre = Convert.ToString(r.Cells["Art"].Value) ?? "";
            decimal cant = ScParseDec(Convert.ToString(r.Cells["Cant"].Value) ?? "", 0m);
            if (!string.IsNullOrWhiteSpace(nombre) && cant > 0)
                circuito.Artefactos.Add(new ArtefactoSCRow { Nombre = nombre, Cantidad = cant });
        }
        if (gridCircuitosSC.CurrentRow != null)
            gridCircuitosSC.CurrentRow.Cells["Artefactos"].Value = ScArtefactosResumen(circuito);
        MarkProjectDirty("cubicacion");
        RefreshResumenSC();
    }

    private void LoadArtefactosDetailSC()
    {
        var circuito = SelectedCircuitoSC();
        cubicacionScLoadingDetail = true;
        try
        {
            bool editable = circuito is { EsActivo: true } || circuito is { EsReservaEquipada: true };
            foreach (var ed in artefactoEditorsSC)
            {
                ed.Control.Enabled = editable;
                if (circuito != null) ed.Load(circuito);
            }
            gridArtefactosSC.Enabled = editable;
            gridArtefactosSC.Rows.Clear();
            if (circuito != null)
                foreach (var a in circuito.Artefactos)
                    gridArtefactosSC.Rows.Add(a.Nombre, ScNum(a.Cantidad));

            lblDetalleArtefactosSC.Text = circuito == null
                ? "Artefactos del circuito — seleccione un circuito en la grilla"
                : circuito.EsActivo || circuito.EsReservaEquipada
                    ? $"Artefactos del circuito N° {circuito.Numero}" +
                      (string.IsNullOrWhiteSpace(circuito.Tipo) ? "" : $"  ·  {circuito.Tipo}") +
                      (string.IsNullOrWhiteSpace(circuito.Descripcion) ? "" : $"  ·  {circuito.Descripcion}")
                    : $"Circuito N° {circuito.Numero} está Disponible — no cubica artefactos (cambie su estado a Activo para editar)";
        }
        finally
        {
            cubicacionScLoadingDetail = false;
        }
    }

    private static string ScArtefactosResumen(CircuitoSCRow c)
    {
        var partes = new List<string>();
        foreach (var a in c.Artefactos.Where(a => a.Cantidad > 0 && !string.IsNullOrWhiteSpace(a.Nombre)))
            partes.Add($"{ScNum(a.Cantidad)}× {a.Nombre}");
        if (c.SensoresMovimiento > 0) partes.Add($"{ScNum(c.SensoresMovimiento)} sens.");
        if (c.Senaleticas > 0)        partes.Add($"{ScNum(c.Senaleticas)} señal.");
        if (c.CintaLedMts > 0)        partes.Add($"{ScNum(c.CintaLedMts)} m LED");
        if (c.MontajesAlumbrado > 0)  partes.Add($"{ScNum(c.MontajesAlumbrado)} mont.");
        if (c.Cajas58 > 0)            partes.Add($"{ScNum(c.Cajas58)} c5/8");
        return partes.Count == 0 ? "—" : string.Join(" · ", partes);
    }

    // ── BuildCircuitosSCColumns ───────────────────────────────────────────────
    private void BuildCircuitosSCColumns()
    {
        gridCircuitosSC.Columns.Clear();

        DataGridViewComboBoxColumn Combo(string name, string header, int width, string[] items) => new()
        {
            Name = name, HeaderText = header, Width = ScDpi(width), MinimumWidth = ScDpi(width),
            FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
            DataSource = items.ToList()
        };
        DataGridViewComboBoxColumn ComboKv(string name, string header, int width, (string Code, string Name)[] items)
        {
            var col = new DataGridViewComboBoxColumn
            {
                Name = name, HeaderText = header, Width = ScDpi(width), MinimumWidth = ScDpi(width),
                FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
                DataSource = items.Select(x => new { x.Code, x.Name }).ToList(),
                DisplayMember = "Code", ValueMember = "Name"
            };
            return col;
        }
        DataGridViewTextBoxColumn Text(string name, string header, int width, bool readOnly = false, bool right = false) => new()
        {
            Name = name, HeaderText = header, Width = ScDpi(width), MinimumWidth = ScDpi(width),
            ReadOnly = readOnly,
            DefaultCellStyle =
            {
                Alignment = right ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft,
                BackColor  = readOnly ? ScCalcBg : Color.White
            }
        };

        string[] tiposTuberia       = ScConfig.TiposTuberia.ToArray();
        string[] seccionesTuberia   = ScConfig.DiametrosTuberia.ToArray();
        string[] tiposConductor     = ScConfig.TiposConductor.ToArray();
        string[] seccionesConductor = ScConfig.SeccionesConductor.ToArray();
        var sistemaOptions = ScConfig.Sistemas.Select(s => (Code: ScAbbrev(s.Nombre), Name: s.Nombre)).ToArray();

        gridCircuitosSC.Columns.Add(Text("Numero",   "N°",    44, readOnly: false, right: true));
        gridCircuitosSC.Columns.Add(ComboKv("Tipo",   "Tipo",  60, ScTipoOptions));
        gridCircuitosSC.Columns.Add(ComboKv("Estado", "Estado",64, ScEstadoOptions));
        gridCircuitosSC.Columns["Numero"]!.Frozen = true;
        gridCircuitosSC.Columns["Tipo"]!.Frozen   = true;
        gridCircuitosSC.Columns["Estado"]!.Frozen = true;
        gridCircuitosSC.Columns.Add(ComboKv("Sistema", "Sist.", 58, sistemaOptions));
        gridCircuitosSC.Columns.Add(Text("Dist",    "Dist.",  58, right: true));
        gridCircuitosSC.Columns.Add(Text("Largo",   "Largo",  58, right: true));
        gridCircuitosSC.Columns.Add(Combo("TubTipo", "Tipo",  72, tiposTuberia));
        gridCircuitosSC.Columns.Add(Combo("TubSec",  "Secc.", 62, seccionesTuberia));
        gridCircuitosSC.Columns.Add(Text("TubM",    "m",      48, readOnly: true, right: true));
        gridCircuitosSC.Columns.Add(Combo("CondDer", "Cond.", 78, tiposConductor));
        gridCircuitosSC.Columns.Add(Combo("SecDer",  "Secc.", 64, seccionesConductor));
        gridCircuitosSC.Columns.Add(Text("DerivM",  "m",      48, readOnly: true, right: true));
        gridCircuitosSC.Columns.Add(Combo("CondDis", "Cond.", 78, tiposConductor));
        gridCircuitosSC.Columns.Add(Combo("SecDis",  "Secc.", 64, seccionesConductor));
        gridCircuitosSC.Columns.Add(Text("NumCond", "N°c",    46, right: true));
        gridCircuitosSC.Columns.Add(Text("DistribM","m",      48, readOnly: true, right: true));
        gridCircuitosSC.Columns.Add(Text("Artefactos","Artefactos",150, readOnly: true));
        gridCircuitosSC.Columns["Artefactos"]!.AutoSizeMode  = DataGridViewAutoSizeColumnMode.Fill;
        gridCircuitosSC.Columns["Artefactos"]!.MinimumWidth  = ScDpi(140);
        gridCircuitosSC.Columns["Artefactos"]!.DefaultCellStyle.ForeColor = AppTheme.Muted;

        gridCircuitosSC.Columns["TubM"]!.DefaultCellStyle.BackColor     = Color.FromArgb(247, 246, 254);
        gridCircuitosSC.Columns["TubM"]!.DefaultCellStyle.ForeColor     = ScPurpleFg;
        gridCircuitosSC.Columns["DerivM"]!.DefaultCellStyle.BackColor   = Color.FromArgb(238, 248, 244);
        gridCircuitosSC.Columns["DerivM"]!.DefaultCellStyle.ForeColor   = ScTealFg;
        gridCircuitosSC.Columns["DistribM"]!.DefaultCellStyle.BackColor = Color.FromArgb(240, 247, 253);
        gridCircuitosSC.Columns["DistribM"]!.DefaultCellStyle.ForeColor = Color.FromArgb(12, 68, 124);
        gridCircuitosSC.Columns["Artefactos"]!.DefaultCellStyle.BackColor = Color.FromArgb(253, 249, 241);

        gridCircuitosSC.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        gridCircuitosSC.ColumnHeadersHeight = ScDpi(40);

        if (!scGridEventsWired)
        {
            gridCircuitosSC.Paint += DrawGroupBandsSC;
            gridCircuitosSC.Scroll += (_, _) => gridCircuitosSC.Invalidate();
            gridCircuitosSC.ColumnWidthChanged += (_, _) => gridCircuitosSC.Invalidate();
            gridCircuitosSC.CellBeginEdit += (_, _) => PushScUndoSnapshot();
            gridCircuitosSC.KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.Z) { UndoSC(); e.Handled = true; }
            };
            scGridEventsWired = true;
        }
    }

    // ── DrawGroupBandsSC ──────────────────────────────────────────────────────
    private void DrawGroupBandsSC(object? sender, PaintEventArgs e)
    {
        if (gridCircuitosSC.ColumnCount == 0) return;
        if (gridCircuitosSC.ColumnHeadersHeight != ScDpi(40))
        {
            gridCircuitosSC.ColumnHeadersHeight = ScDpi(40);
            return;
        }
        int bandHeight = ScBandHeightSC;
        foreach (var grupo in ScGruposColumnas)
        {
            var c1 = gridCircuitosSC.Columns[grupo.Desde];
            var c2 = gridCircuitosSC.Columns[grupo.Hasta];
            if (c1 == null || c2 == null) continue;
            var r1 = gridCircuitosSC.GetColumnDisplayRectangle(c1.Index, false);
            var r2 = gridCircuitosSC.GetColumnDisplayRectangle(c2.Index, false);
            if (r1.Width == 0 && r2.Width == 0) continue;

            int x1 = r1.Width > 0 ? r1.Left : gridCircuitosSC.RowHeadersVisible ? gridCircuitosSC.RowHeadersWidth : 0;
            int x2 = r2.Width > 0 ? r2.Right : gridCircuitosSC.ClientSize.Width;
            if (x2 <= x1) continue;

            var band = new Rectangle(x1, 0, x2 - x1, bandHeight);
            using var bg = new SolidBrush(grupo.Bg);
            e.Graphics.FillRectangle(bg, band);
            using var pen = new Pen(ScLine);
            e.Graphics.DrawRectangle(pen, band.X, band.Y, band.Width - 1, band.Height - 1);
            TextRenderer.DrawText(e.Graphics, grupo.Titulo, AppTheme.Fonts.Caption(FontStyle.Bold), band, grupo.Fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // ── GridCircuitosSC_CellPainting ──────────────────────────────────────────
    private void GridCircuitosSC_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex == -1 && e.ColumnIndex >= 0)
        {
            e.PaintBackground(e.CellBounds, true);
            int band = ScBandHeightSC;
            var textRect = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y + band, e.CellBounds.Width - 6, e.CellBounds.Height - band);
            TextRenderer.DrawText(e.Graphics!, Convert.ToString(e.FormattedValue), AppTheme.Fonts.Caption(FontStyle.Bold),
                textRect, AppTheme.TextDark, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.Handled = true;
            return;
        }

        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        string col = gridCircuitosSC.Columns[e.ColumnIndex].Name;
        bool esComboPlano = col is "Sistema" or "TubTipo" or "TubSec" or "CondDer" or "SecDer" or "CondDis" or "SecDis";
        if (col != "Tipo" && col != "Estado" && !esComboPlano) return;
        if (gridCircuitosSC.CurrentCell?.RowIndex == e.RowIndex &&
            gridCircuitosSC.CurrentCell?.ColumnIndex == e.ColumnIndex &&
            gridCircuitosSC.IsCurrentCellInEditMode)
            return;

        string val = Convert.ToString(e.FormattedValue) ?? "";

        if (esComboPlano)
        {
            e.PaintBackground(e.CellBounds, true);
            bool esActual = gridCircuitosSC.CurrentCell?.RowIndex == e.RowIndex && gridCircuitosSC.CurrentCell?.ColumnIndex == e.ColumnIndex;
            var textRect = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y, e.CellBounds.Width - (esActual ? 22 : 10), e.CellBounds.Height);
            Color fore = e.CellStyle?.ForeColor ?? AppTheme.TextDark;
            TextRenderer.DrawText(e.Graphics!, val, e.CellStyle?.Font ?? AppTheme.Fonts.Table(), textRect, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (esActual)
                TextRenderer.DrawText(e.Graphics!, "▾", AppTheme.Fonts.Caption(),
                    new Rectangle(e.CellBounds.Right - 18, e.CellBounds.Y, 16, e.CellBounds.Height), ScFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            e.Handled = true;
            return;
        }

        e.PaintBackground(e.CellBounds, true);
        e.Graphics!.SmoothingMode = SmoothingMode.AntiAlias;

        if (col == "Tipo")
        {
            (Color bg, Color fg) = val switch
            {
                "A" => (ScPurpleBg, ScPurpleFg),
                "E" => (ScTealBg,   ScTealFg),
                "C" => (ScAmberBg,  ScAmberFg),
                _   => (ScGrayBg,   ScFaint)
            };
            string txt = val.Length == 0 ? "—" : val;
            var badge = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y + (e.CellBounds.Height - 20) / 2, Math.Min(26, e.CellBounds.Width - 12), 20);
            using (var b = new SolidBrush(bg))
            using (var path = RoundedRectSC(badge, 9))
                e.Graphics.FillPath(b, path);
            TextRenderer.DrawText(e.Graphics, txt, AppTheme.Fonts.Caption(FontStyle.Bold), badge, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        else
        {
            (string dot, Color fg) = val switch
            {
                "A" => ("●", ScTealMid),
                "D" => ("◌", ScFaint),
                _   => ("◌", ScFaint)
            };
            var rect = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y, e.CellBounds.Width - 10, e.CellBounds.Height);
            TextRenderer.DrawText(e.Graphics, val.Length == 0 ? "" : $"{dot} {val}", AppTheme.Fonts.Caption(FontStyle.Bold), rect, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        e.Handled = true;
    }

    // ── GridCircuitosSC_CellValueChanged ──────────────────────────────────────
    private void GridCircuitosSC_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (cubicacionScLoadingGrid || e.RowIndex < 0) return;
        var cuadro = CurrentCuadroSC;
        if (cuadro == null) return;
        var row = gridCircuitosSC.Rows[e.RowIndex];
        var circuito = cuadro.Circuitos.FirstOrDefault(c => c.Id == (row.Tag as string));
        if (circuito == null) return;

        string col = gridCircuitosSC.Columns[e.ColumnIndex].Name;
        string val = Convert.ToString(row.Cells[e.ColumnIndex].Value, CultureInfo.CurrentCulture) ?? "";

        switch (col)
        {
            case "Numero":  circuito.Numero              = ScParseInt(val, circuito.Numero); break;
            case "Tipo":    circuito.Tipo                = val; break;
            case "Estado":  circuito.Estado              = string.IsNullOrWhiteSpace(val) ? "Activo" : val; break;
            case "Sistema": ApplySistemaToCircuito(circuito, val); break;
            case "Dist":    circuito.DistanciaTablero    = ScParseDec(val, circuito.DistanciaTablero); break;
            case "Largo":   circuito.LargoCircuito       = ScParseDec(val, circuito.LargoCircuito); break;
            case "TubTipo": circuito.TipoTuberia         = val; break;
            case "TubSec":  circuito.SeccionTuberia      = val; break;
            case "CondDer": circuito.ConductorDerivacion = val; break;
            case "SecDer":  circuito.SeccionDerivacion   = val; break;
            case "CondDis": circuito.ConductorDistribucion = val; break;
            case "SecDis":  circuito.SeccionDistribucion = val; break;
            case "NumCond": circuito.NumConductores      = ScParseDec(val, circuito.NumConductores); break;
        }

        cubicacionScLoadingGrid = true;
        try
        {
            row.Cells["NumCond"].Value  = ScNum(circuito.NumConductores);
            row.Cells["DerivM"].Value   = ScNum(circuito.LargoDerivacion);
            row.Cells["DistribM"].Value = ScNum(circuito.LargoDistribucion);
            row.Cells["TubM"].Value     = ScNum(circuito.LargoTuberia);
            ApplyCircuitoSCRowStyle(row, circuito);
        }
        finally
        {
            cubicacionScLoadingGrid = false;
        }

        MarkProjectDirty("cubicacion");
        RefreshResumenSC();
        UpdateTableroSCHeaderTexts();
        if (col is "Tipo" or "Estado")
            LoadArtefactosDetailSC();
    }

    // ── ApplySistemaToCircuito ────────────────────────────────────────────────
    private void ApplySistemaToCircuito(CircuitoSCRow circuito, string nombreSistema)
    {
        circuito.Sistema = nombreSistema ?? "";
        var sistema = ScConfig.Sistemas.FirstOrDefault(s =>
            string.Equals(s.Nombre, nombreSistema, StringComparison.OrdinalIgnoreCase));
        if (sistema == null) return;
        circuito.NumConductores = sistema.NumConductores;
        circuito.MermaPct       = sistema.MermaPct;
    }

    // ── UpdateTableroSCHeaderTexts ────────────────────────────────────────────
    private void UpdateTableroSCHeaderTexts()
    {
        if (panelKpiSC.IsDisposed) return;
        panelKpiSC.SuspendLayout();
        panelKpiSC.Controls.Clear();

        void Chip(string text, Color bg, Color fg)
        {
            var size = TextRenderer.MeasureText(text, AppTheme.Fonts.Caption(FontStyle.Bold));
            var chip = new Label
            {
                AutoSize = false,
                Width = Math.Max(92, size.Width + 24),
                Height = 32,
                Text = text,
                Font = AppTheme.Fonts.Caption(FontStyle.Bold),
                ForeColor = fg,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Margin = AppTheme.Pad(0, 0, 7, 0)
            };
            chip.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var b    = new SolidBrush(bg);
                using var path = RoundedRectSC(new Rectangle(0, 0, chip.Width - 1, chip.Height - 1), 8);
                e.Graphics.FillPath(b, path);
                using var border = new Pen(Color.FromArgb(218, 227, 239));
                e.Graphics.DrawPath(border, path);
                TextRenderer.DrawText(e.Graphics, chip.Text, chip.Font, chip.ClientRectangle, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            chip.Text = text;
            panelKpiSC.Controls.Add(chip);
        }

        var cuadro = CurrentCuadroSC;
        if (cuadro != null)
        {
            lblScBoardTitle.Text    = $"Tablero {cuadro.Nombre}";
            lblScBoardSubtitle.Text = string.IsNullOrWhiteSpace(cuadro.Descripcion)
                ? "Circuitos, canalización y artefactos del tablero"
                : cuadro.Descripcion;
            int activos    = cuadro.Circuitos.Count(x => x.EsActivo);
            int reservas   = cuadro.Circuitos.Count(x => x.EsReservaEquipada);
            int disponibles = cuadro.Circuitos.Count(x => !x.EsActivo && !x.EsReservaEquipada);
            bool excede    = cuadro.Circuitos.Count > cuadro.CircuitosProyectados;
            Chip($"{cuadro.Nombre}", ScGrayBg, AppTheme.TextDark);
            Chip($"{cuadro.Circuitos.Count}/{cuadro.CircuitosProyectados} espacios",
                excede ? Color.FromArgb(252, 235, 235) : ScGrayBg,
                excede ? Color.FromArgb(121, 31, 31) : AppTheme.Muted);
            Chip($"● {activos} activos", ScTealBg, ScTealFg);
            if (reservas > 0) Chip($"◐ {reservas} reserva", ScAmberBg, ScAmberFg);
            Chip($"◌ {disponibles} disponibles", ScGrayBg, ScFaint);
        }

        if (cuadro == null)
        {
            lblScBoardTitle.Text    = "Tablero sin seleccionar";
            lblScBoardSubtitle.Text = "Cree un tablero para comenzar la cubicación C.SC";
            Chip("0 espacios", ScGrayBg, ScFaint);
        }

        panelKpiSC.ResumeLayout();
        listTablerosSC.Invalidate();
        panelScBoardHeader.Invalidate();
    }

    // ── DrawTableroSCItem ─────────────────────────────────────────────────────
    private void DrawTableroSCItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= CubicacionScData.Count) return;
        var cuadro = CubicacionScData[e.Index];
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 3, e.Bounds.Width - 6, e.Bounds.Height - 6);
        using (var bg   = new SolidBrush(selected ? ScPurpleBg : ScGrayBg))
        using (var path = RoundedRectSC(bounds, 8))
            e.Graphics.FillPath(bg, path);

        int activos    = cuadro.Circuitos.Count(c => c.EsActivo);
        Color nameColor  = selected ? ScPurpleFg : AppTheme.TextDark;
        Color countColor = selected ? ScPurpleMid : ScFaint;

        var nameRect  = new Rectangle(bounds.X + 10, bounds.Y, bounds.Width - 70, bounds.Height);
        var countRect = new Rectangle(bounds.Right - 64, bounds.Y, 58, bounds.Height);
        TextRenderer.DrawText(e.Graphics, cuadro.Nombre,
            AppTheme.Fonts.Body(selected ? FontStyle.Bold : FontStyle.Regular),
            nameRect, nameColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, $"{activos}/{cuadro.CircuitosProyectados}",
            AppTheme.Fonts.Caption(FontStyle.Bold),
            countRect, countColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }

    // ── ShowCubicacionScParamsDialog ──────────────────────────────────────────
    private void ShowCubicacionScParamsDialog()
    {
        var cfg = ScConfig;
        var toolTip = new ToolTip();

        var tubTipos   = new List<string>(cfg.TiposTuberia);
        var tubDiam    = new List<string>(cfg.DiametrosTuberia);
        var condTipos  = new List<string>(cfg.TiposConductor);
        var condSec    = new List<string>(cfg.SeccionesConductor);
        var cajas      = new List<string>(cfg.TiposCaja);
        var artefactos = new List<string>(cfg.Artefactos);

        using var dialog = new Form
        {
            Text = "Parámetros C.SC",
            FormBorderStyle = FormBorderStyle.Sizable,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = true,
            ClientSize = new Size(1200, 900),
            Font = AppTheme.Fonts.Body(),
            BackColor = ScGrayBg
        };
        dialog.MinimumSize = new Size(1020, 760);

        var header = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.White };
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
            Location = new Point(dialog.ClientSize.Width - 290, 20),
            Size = new Size(270, 22)
        };
        header.Controls.Add(lblTitle);
        header.Controls.Add(lblSubtitle);
        header.Controls.Add(lnkDefaults);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = Color.White, Padding = AppTheme.Pad(14, 12, 14, 12) };
        footer.Paint += (s, e) => { using var pen = new Pen(ScLine); e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
        var btnGuardar  = ActionButton("Guardar parámetros", AppTheme.Navy, Color.White, 176); btnGuardar.Dock  = DockStyle.Right; btnGuardar.DialogResult  = DialogResult.OK;
        var btnCancelar = ActionButton("Cancelar", Color.White, AppTheme.Muted, 110);          btnCancelar.Dock = DockStyle.Right; btnCancelar.DialogResult = DialogResult.Cancel;
        footer.Controls.Add(btnGuardar);
        footer.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.White });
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

        Panel NewCard()
        {
            var c = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = AppTheme.Pad(6), Padding = AppTheme.Pad(16, 12, 16, 12) };
            c.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path   = RoundedRectSC(new Rectangle(0, 0, c.Width - 1, c.Height - 1), 10);
                using var border = new Pen(Color.FromArgb(218, 227, 239));
                e.Graphics.DrawPath(border, path);
            };
            return c;
        }

        Panel MakeChip(string text, Color bg, Color fg, bool dashed)
        {
            var font = AppTheme.Fonts.Caption(FontStyle.Bold);
            var size = TextRenderer.MeasureText(text, font);
            var chip = new Panel { Height = 26, Width = size.Width + 20, Margin = AppTheme.Pad(0, 0, 7, 7), BackColor = Color.Transparent };
            chip.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, chip.Width - 1, chip.Height - 1);
                using var path = RoundedRectSC(r, 11);
                if (dashed) { using var p = new Pen(Color.FromArgb(180, 188, 200)) { DashStyle = DashStyle.Dash }; e.Graphics.DrawPath(p, path); }
                else        { using var b = new SolidBrush(bg); e.Graphics.FillPath(b, path); }
                TextRenderer.DrawText(e.Graphics, text, font, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            return chip;
        }

        string PromptScValue(string titulo)
        {
            using var f = new Form
            {
                Text = titulo, FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false,
                ClientSize = new Size(340, 116), Font = AppTheme.Fonts.Body(), BackColor = Color.White
            };
            var tb     = new TextBox { Left = 16, Top = 18, Width = 308, Font = AppTheme.Fonts.Body() };
            var ok     = ActionButton("Agregar", AppTheme.Navy, Color.White, 100); ok.SetBounds(224, 62, 100, 34); ok.DialogResult = DialogResult.OK;
            var cancel = ActionButton("Cancelar", Color.White, AppTheme.Muted, 96); cancel.SetBounds(120, 62, 96, 34); cancel.DialogResult = DialogResult.Cancel;
            f.Controls.AddRange(new Control[] { tb, ok, cancel });
            f.AcceptButton = ok; f.CancelButton = cancel;
            return f.ShowDialog(dialog) == DialogResult.OK ? tb.Text.Trim() : "";
        }

        void RenderChips(FlowLayoutPanel flow, List<string> items, Color bg, Color fg)
        {
            flow.SuspendLayout();
            flow.Controls.Clear();
            foreach (var it in items.ToList())
            {
                var val  = it;
                var chip = MakeChip($"{val}   ✕", bg, fg, false);
                chip.Cursor = Cursors.Hand;
                toolTip.SetToolTip(chip, "Clic para quitar");
                chip.Click += (_, _) => { items.Remove(val); RenderChips(flow, items, bg, fg); };
                flow.Controls.Add(chip);
            }
            var add = MakeChip("  +  ", Color.White, ScFaint, true);
            add.Cursor = Cursors.Hand;
            toolTip.SetToolTip(add, "Agregar valor");
            add.Click += (_, _) =>
            {
                string nuevo = PromptScValue("Agregar valor");
                if (nuevo.Length > 0 && !items.Contains(nuevo, StringComparer.OrdinalIgnoreCase))
                { items.Add(nuevo); RenderChips(flow, items, bg, fg); }
            };
            flow.Controls.Add(add);
            flow.ResumeLayout();
        }

        FlowLayoutPanel ChipFlow() => new() { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true, BackColor = Color.Transparent, Margin = AppTheme.Pad(0), Padding = AppTheme.Pad(0, 2, 0, 0) };
        Label SectionTitle(string text)   => new() { Dock = DockStyle.Fill, Text = text, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.Navy, TextAlign = ContentAlignment.MiddleLeft };
        Label SectionCaption(string text) => new() { Dock = DockStyle.Fill, Text = text, Font = AppTheme.Fonts.Caption(), ForeColor = ScFaint, TextAlign = ContentAlignment.BottomLeft };

        var cardTub  = NewCard();
        var tubInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.Transparent };
        tubInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); tubInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        tubInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));  tubInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        tubInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var flowTubTipos = ChipFlow(); var flowTubDiam = ChipFlow();
        tubInner.Controls.Add(SectionTitle("Tubería"), 0, 0);   tubInner.Controls.Add(SectionCaption("Tipos"), 0, 1);
        tubInner.Controls.Add(flowTubTipos, 0, 2);              tubInner.Controls.Add(SectionCaption("Diámetros"), 0, 3);
        tubInner.Controls.Add(flowTubDiam, 0, 4);               cardTub.Controls.Add(tubInner);

        var cardCond  = NewCard();
        var condInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.Transparent };
        condInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); condInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        condInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));  condInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        condInner.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var flowCondTipos = ChipFlow(); var flowCondSec = ChipFlow();
        condInner.Controls.Add(SectionTitle("Conductor"), 0, 0);    condInner.Controls.Add(SectionCaption("Tipos de cable"), 0, 1);
        condInner.Controls.Add(flowCondTipos, 0, 2);                condInner.Controls.Add(SectionCaption("Secciones (mm²)"), 0, 3);
        condInner.Controls.Add(flowCondSec, 0, 4);                  cardCond.Controls.Add(condInner);

        var cardSis  = NewCard();
        var sisInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent };
        sisInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); sisInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        sisInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sisInner.Controls.Add(SectionTitle("Sistemas eléctricos · conductores y merma"), 0, 0);
        sisInner.Controls.Add(SectionCaption("Cada sistema define n° de conductores y la merma que aplica a los metros de conductor."), 0, 1);
        var gridSis = MakeGrid();
        gridSis.Dock = DockStyle.Fill; gridSis.ReadOnly = false; gridSis.AllowUserToAddRows = true;
        gridSis.EditMode = DataGridViewEditMode.EditOnEnter; gridSis.BorderStyle = BorderStyle.None;
        gridSis.BackgroundColor = Color.White; gridSis.RowHeadersVisible = false;
        gridSis.DataError += (_, e) => e.ThrowException = false;
        gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nombre",  HeaderText = "Sistema", Width = 200 });
        gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cond",    HeaderText = "N° conductores", Width = 150, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Merma",   HeaderText = "Merma %", Width = 110, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        gridSis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Formula", HeaderText = "Fórmula resultante", Width = 220, ReadOnly = true, DefaultCellStyle = { ForeColor = ScFaint, BackColor = ScCalcBg } });
        gridSis.Columns["Formula"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        void UpdateSisFormula(DataGridViewRow r)
        {
            if (r.IsNewRow) return;
            decimal cond  = ScParseDec(Convert.ToString(r.Cells["Cond"].Value)  ?? "", 0m);
            decimal merma = ScParseDec(Convert.ToString(r.Cells["Merma"].Value) ?? "", 0m);
            r.Cells["Formula"].Value = $"largo × {ScNum(cond)} × {(1m + merma / 100m).ToString("0.00", CultureInfo.CurrentCulture)}";
        }
        gridSis.CellEndEdit += (_, e) => { if (e.RowIndex >= 0) UpdateSisFormula(gridSis.Rows[e.RowIndex]); };
        sisInner.Controls.Add(gridSis, 0, 2);
        cardSis.Controls.Add(sisInner);

        var cardCaja  = NewCard();
        var cajaInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        cajaInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); cajaInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var flowCajas = ChipFlow();
        cajaInner.Controls.Add(SectionTitle("Tipos de caja"), 0, 0); cajaInner.Controls.Add(flowCajas, 0, 1);
        cardCaja.Controls.Add(cajaInner);

        var cardFlex  = NewCard();
        var flexInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent };
        flexInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); flexInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        flexInner.Controls.Add(SectionTitle("Tubería flexible (auto por diámetro)"), 0, 0);
        var gridFlex = MakeGrid();
        gridFlex.Dock = DockStyle.Fill; gridFlex.ReadOnly = false; gridFlex.AllowUserToAddRows = true;
        gridFlex.EditMode = DataGridViewEditMode.EditOnEnter; gridFlex.BorderStyle = BorderStyle.None;
        gridFlex.BackgroundColor = Color.White; gridFlex.RowHeadersVisible = false;
        gridFlex.DataError += (_, e) => e.ThrowException = false;
        gridFlex.Columns.Add(new DataGridViewTextBoxColumn { Name = "Diametro", HeaderText = "Diámetro",         Width = 96 });
        gridFlex.Columns.Add(new DataGridViewTextBoxColumn { Name = "Flex",     HeaderText = "Tubería flexible", Width = 220 });
        gridFlex.Columns.Add(new DataGridViewTextBoxColumn { Name = "MtsCaja",  HeaderText = "m / caja", Width = 90, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        gridFlex.Columns["Flex"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        flexInner.Controls.Add(gridFlex, 0, 1);
        cardFlex.Controls.Add(flexInner);

        var cardArt  = NewCard();
        var artInner = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent };
        artInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); artInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 16));
        artInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        artInner.Controls.Add(SectionTitle("Artefactos"), 0, 0);
        artInner.Controls.Add(SectionCaption("Interruptores, enchufes y otros artefactos disponibles en la grilla de circuitos"), 0, 1);
        var flowArtefactos = ChipFlow();
        artInner.Controls.Add(flowArtefactos, 0, 2);
        cardArt.Controls.Add(artInner);

        bodyGrid.Controls.Add(cardTub,  0, 0); bodyGrid.Controls.Add(cardCond, 1, 0);
        bodyGrid.Controls.Add(cardSis,  0, 1); bodyGrid.SetColumnSpan(cardSis, 2);
        bodyGrid.Controls.Add(cardCaja, 0, 2); bodyGrid.Controls.Add(cardFlex, 1, 2);
        bodyGrid.Controls.Add(cardArt,  0, 3); bodyGrid.SetColumnSpan(cardArt, 2);

        void LoadGridsFrom(IEnumerable<SistemaSC> sistemas, IEnumerable<FlexibleMapSC> flexibles)
        {
            gridSis.Rows.Clear();
            foreach (var s in sistemas) { int i = gridSis.Rows.Add(s.Nombre, ScNum(s.NumConductores), ScNum(s.MermaPct), ""); UpdateSisFormula(gridSis.Rows[i]); }
            gridFlex.Rows.Clear();
            foreach (var f in flexibles) gridFlex.Rows.Add(f.Diametro, f.TipoFlexible, ScNum(f.MetrosPorCaja));
        }

        void RenderAllChips()
        {
            RenderChips(flowTubTipos, tubTipos, ScPurpleBg, ScPurpleFg);
            RenderChips(flowTubDiam, tubDiam, ScGrayBg, AppTheme.TextDark);
            RenderChips(flowCondTipos, condTipos, ScTealBg, ScTealFg);
            RenderChips(flowCondSec, condSec, ScGrayBg, AppTheme.TextDark);
            RenderChips(flowCajas, cajas, ScGrayBg, AppTheme.TextDark);
            RenderChips(flowArtefactos, artefactos, ScAmberBg, ScAmberFg);
        }

        RenderAllChips();
        LoadGridsFrom(cfg.Sistemas, cfg.Flexibles);

        dialog.Controls.Add(body);
        dialog.Controls.Add(footer);
        dialog.Controls.Add(header);
        dialog.AcceptButton = btnGuardar;
        dialog.CancelButton = btnCancelar;

        lnkDefaults.Click += (_, _) =>
        {
            if (MessageBox.Show(dialog, "¿Restaurar todos los parámetros C.SC a los valores por defecto?",
                    "Parámetros C.SC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            var def = CubicacionScConfig.Default();
            tubTipos = new List<string>(def.TiposTuberia); tubDiam    = new List<string>(def.DiametrosTuberia);
            condTipos = new List<string>(def.TiposConductor); condSec = new List<string>(def.SeccionesConductor);
            cajas = new List<string>(def.TiposCaja); artefactos = new List<string>(def.Artefactos);
            RenderAllChips(); LoadGridsFrom(def.Sistemas, def.Flexibles);
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        cfg.TiposTuberia      = tubTipos.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        cfg.DiametrosTuberia  = tubDiam.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        cfg.TiposConductor    = condTipos.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        cfg.SeccionesConductor = condSec.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        cfg.TiposCaja         = cajas.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        cfg.Artefactos        = artefactos.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (cfg.Artefactos.Count == 0) cfg.Artefactos.AddRange(CubicacionScConfig.Default().Artefactos);
        if (gridArtefactosSC.Columns["Art"] is DataGridViewComboBoxColumn colArtUpdate)
            colArtUpdate.DataSource = ScCatalogoArtefactos.ToList();

        cfg.Sistemas = new List<SistemaSC>();
        foreach (DataGridViewRow r in gridSis.Rows)
        {
            if (r.IsNewRow) continue;
            string nombre = (Convert.ToString(r.Cells["Nombre"].Value) ?? "").Trim();
            if (nombre.Length == 0) continue;
            cfg.Sistemas.Add(new SistemaSC
            {
                Nombre = nombre,
                NumConductores = ScParseDec(Convert.ToString(r.Cells["Cond"].Value) ?? "", 3m),
                MermaPct       = ScParseDec(Convert.ToString(r.Cells["Merma"].Value) ?? "", 0m)
            });
        }
        if (cfg.Sistemas.Count == 0) cfg.Sistemas.AddRange(CubicacionScConfig.Default().Sistemas);

        cfg.Flexibles = new List<FlexibleMapSC>();
        foreach (DataGridViewRow r in gridFlex.Rows)
        {
            if (r.IsNewRow) continue;
            string diam = (Convert.ToString(r.Cells["Diametro"].Value) ?? "").Trim();
            string flex = (Convert.ToString(r.Cells["Flex"].Value)     ?? "").Trim();
            if (diam.Length == 0 || flex.Length == 0) continue;
            cfg.Flexibles.Add(new FlexibleMapSC
            {
                Diametro     = diam,
                TipoFlexible = flex,
                MetrosPorCaja = ScParseDec(Convert.ToString(r.Cells["MtsCaja"].Value) ?? "", 0m)
            });
        }

        foreach (var cuadro in CubicacionScData)
            foreach (var c in cuadro.Circuitos)
                if (!string.IsNullOrWhiteSpace(c.Sistema))
                    ApplySistemaToCircuito(c, c.Sistema);

        MarkProjectDirty("cubicacion");
        BuildCircuitosSCColumns();
        ReloadCircuitosSCGrid();
        ShowToast("Parámetros guardados", "Catálogos y reglas de cálculo actualizados. La grilla y el resumen ya usan los nuevos valores.", ToastKind.Success);
    }

    // ── AggregateCubicacionSC / ScCategoriaMaterial / BuildScResumenHash / UpdateEnviarBadge ─
    private IReadOnlyDictionary<string, CubicacionSCEngine.MaterialSC> AggregateCubicacionSC()
        => CubicacionSCEngine.Aggregate(CubicacionScData, ScConfig);

    private static (string Cat, int Orden, Color Bg, Color Fg, string Icono) ScCategoriaMaterial(string nombre)
    {
        nombre = nombre.ToUpperInvariant();
        if (nombre.StartsWith("TUBERIA")) return ("CANALIZACIÓN", 0, ScPurpleBg, ScPurpleFg, "▣");
        if (nombre.StartsWith("CONDUCTOR") || nombre.StartsWith("CINTA LED")) return ("CONDUCTORES", 1, ScTealBg, ScTealFg, "═");
        if (nombre.StartsWith("INT") || nombre.StartsWith("ENCH") || nombre.StartsWith("SENSOR") || nombre.StartsWith("SEÑAL") || nombre.StartsWith("MONTAJE"))
            return ("ARTEFACTOS", 2, ScAmberBg, ScAmberFg, "◉");
        return ("CAJAS", 3, Color.FromArgb(230, 241, 251), Color.FromArgb(12, 68, 124), "▢");
    }

    private string BuildScResumenHash(IReadOnlyDictionary<string, CubicacionSCEngine.MaterialSC> totals)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var kv in totals.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            sb.Append(kv.Key).Append('=').Append(kv.Value.Cantidad.ToString("0.##", CultureInfo.InvariantCulture)).Append(';');
        return sb.ToString();
    }

    private void UpdateEnviarBadge(string currentHash)
    {
        if (btnEnviarSC == null || btnEnviarSC.IsDisposed) return;
        bool hasChanges = scLastSentHash != null && !string.Equals(scLastSentHash, currentHash, StringComparison.Ordinal);
        bool neverSent  = scLastSentHash == null && currentHash.Length > 0;
        if (hasChanges || neverSent)
        {
            btnEnviarSC.Text = "⚠ Enviar a presupuesto";
            btnEnviarSC.BackColor = Color.FromArgb(200, 80, 10);
        }
        else
        {
            btnEnviarSC.Text = "Enviar a presupuesto";
            btnEnviarSC.BackColor = AppTheme.Green;
        }
    }

    private string FormatMoneyFromUf(decimal uf)
    {
        var info = host.ProjectData.Proyecto;
        return host.Services.CurrencyConversion.FormatMoneyFromUf(uf, info.MonedaPresupuesto, info.ValorUfClp, info.TipoCambioUsdClp);
    }

    private string ProjectTitle()
    {
        var nombre = host.ProjectData.Proyecto.Nombre;
        return string.IsNullOrWhiteSpace(nombre) ? "Proyecto sin nombre" : nombre;
    }

    private int ScDpi(int px)
    {
        int dpi = host.Workspace.FindForm()?.DeviceDpi ?? 96;
        return dpi == 96 ? px : (int)Math.Round(px * dpi / 96.0);
    }

    // ── RefreshResumenSC ──────────────────────────────────────────────────────
    private void RefreshResumenSC()
    {
        if (panelResumenSC.IsDisposed) return;
        var totals = AggregateCubicacionSC();
        UpdateEnviarBadge(BuildScResumenHash(totals));
        RefreshResumenKpiSC(totals);
        ScheduleScAutoSync();

        BeginSmoothUpdate(panelResumenSC);
        panelResumenSC.Controls.Clear();
        int cardWidth = Math.Max(150, panelResumenSC.ClientSize.Width - 16);
        int vinculados = 0;
        var catalogo = new HashSet<string>(
            host.ProjectData.Materiales.Select(m => m.Descripcion),
            StringComparer.OrdinalIgnoreCase);

        var grupos = totals
            .Select(kv => new { kv.Key, kv.Value, Cat = ScCategoriaMaterial(kv.Key) })
            .GroupBy(x => x.Cat.Cat)
            .OrderBy(g => g.First().Cat.Orden);

        foreach (var grupo in grupos)
        {
            var catInfo = grupo.First().Cat;
            var head = new Panel { Width = cardWidth, Height = 20, BackColor = Color.Transparent, Margin = AppTheme.Pad(0, 6, 0, 2) };
            string catTexto = grupo.Key;
            int conteo = grupo.Count();
            head.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                TextRenderer.DrawText(e.Graphics, catTexto, AppTheme.Fonts.Caption(FontStyle.Bold),
                    new Rectangle(2, 0, head.Width - 30, head.Height), catInfo.Fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                var badge = new Rectangle(head.Width - 26, 1, 24, 16);
                using var b    = new SolidBrush(catInfo.Bg);
                using var path = RoundedRectSC(badge, 8);
                e.Graphics.FillPath(b, path);
                TextRenderer.DrawText(e.Graphics, conteo.ToString(), AppTheme.Fonts.Caption(FontStyle.Bold),
                    badge, catInfo.Fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            panelResumenSC.Controls.Add(head);

            foreach (var x in grupo.OrderByDescending(i => i.Value.Cantidad))
            {
                bool enCatalogo = catalogo.Contains(x.Key);
                if (enCatalogo) vinculados++;
                var mat = enCatalogo
                    ? host.ProjectData.Materiales.FirstOrDefault(m =>
                        string.Equals(m.Descripcion, x.Key, StringComparison.OrdinalIgnoreCase))
                    : null;
                panelResumenSC.Controls.Add(BuildMaterialCardSC(x.Key, x.Value.Cantidad, x.Value.Unidad, catInfo.Fg, enCatalogo, cardWidth, mat));
            }
        }

        EndSmoothUpdate(panelResumenSC);

        lblResumenSCFooter.Text = totals.Count == 0
            ? "Sin materiales aún"
            : $"✓  {vinculados}/{totals.Count} con precio";
        lblResumenSCFooter.BackColor = totals.Count == 0 ? ScGrayBg : ScTealBg;
        lblResumenSCFooter.ForeColor = totals.Count == 0 ? ScFaint : ScTealFg;
    }

    // ── RefreshResumenKpiSC ───────────────────────────────────────────────────
    private void RefreshResumenKpiSC(IReadOnlyDictionary<string, CubicacionSCEngine.MaterialSC> totals)
    {
        if (panelResumenKpiSC.IsDisposed) return;
        var catalogoDict = host.ProjectData.Materiales
            .ToDictionary(m => m.Descripcion, m => m, StringComparer.OrdinalIgnoreCase);
        int conPrecio  = totals.Keys.Count(catalogoDict.ContainsKey);
        int sinPrecio  = Math.Max(0, totals.Count - conPrecio);
        int circuitos  = CubicacionScData.Sum(t => t.Circuitos.Count(c => c.EsActivo || c.EsReservaEquipada));
        decimal costoTotalUf = totals.Sum(kv =>
            catalogoDict.TryGetValue(kv.Key, out var mat)
                ? (mat.MatUf + mat.MoUf) * kv.Value.Cantidad
                : 0m);

        int kpiWidth = Math.Max(48, (panelResumenKpiSC.ClientSize.Width - 4) / 4 - 4);
        BeginSmoothUpdate(panelResumenKpiSC);
        panelResumenKpiSC.Controls.Clear();
        panelResumenKpiSC.Controls.Add(BuildResumenKpiSC("Circ.", circuitos.ToString("N0", CultureInfo.CurrentCulture), ScGrayBg, AppTheme.TextDark, kpiWidth));
        panelResumenKpiSC.Controls.Add(BuildResumenKpiSC("Mat.", totals.Count.ToString("N0", CultureInfo.CurrentCulture), ScTealBg, ScTealFg, kpiWidth));
        panelResumenKpiSC.Controls.Add(BuildResumenKpiSC("S/prec.", sinPrecio.ToString("N0", CultureInfo.CurrentCulture), sinPrecio > 0 ? Color.FromArgb(252, 235, 235) : ScGrayBg, sinPrecio > 0 ? Color.FromArgb(121, 31, 31) : ScFaint, kpiWidth));
        string costoLabel = costoTotalUf == 0m ? "—" : costoTotalUf.ToString("N1", CultureInfo.CurrentCulture) + " UF";
        panelResumenKpiSC.Controls.Add(BuildResumenKpiSC("Costo est.", costoLabel, ScPurpleBg, ScPurpleFg, kpiWidth));
        EndSmoothUpdate(panelResumenKpiSC);
    }

    private Panel BuildResumenKpiSC(string label, string value, Color bg, Color fg, int width)
    {
        var card = new Panel { Width = width, Height = 46, BackColor = Color.Transparent, Margin = AppTheme.Pad(0, 0, 4, 2) };
        card.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var b      = new SolidBrush(bg);
            using var path   = RoundedRectSC(new Rectangle(0, 0, card.Width - 1, card.Height - 1), 7);
            e.Graphics.FillPath(b, path);
            using var border = new Pen(Color.FromArgb(218, 227, 239));
            e.Graphics.DrawPath(border, path);
            TextRenderer.DrawText(e.Graphics, value, AppTheme.Fonts.Body(FontStyle.Bold),
                new Rectangle(6, 4, card.Width - 12, 20), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, label, AppTheme.Fonts.Caption(),
                new Rectangle(4, 25, card.Width - 8, 16), AppTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        return card;
    }

    private Panel BuildMaterialCardSC(string nombre, decimal cantidad, string unidad, Color accent, bool conPrecio, int width, MaterialRow? catalogEntry = null)
    {
        var card  = new Panel { Width = width, Height = 28, BackColor = Color.Transparent, Margin = AppTheme.Pad(0, 0, 0, 3) };
        string valor = $"{cantidad.ToString("#,0.##", CultureInfo.CurrentCulture)} {unidad.ToLowerInvariant()}";
        var valFont  = AppTheme.Fonts.Caption(FontStyle.Bold);
        card.Paint += (s, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var body = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
            using (var bg   = new SolidBrush(Color.White))
            using (var path = RoundedRectSC(body, 6))
                e.Graphics.FillPath(bg, path);
            using (var border = new Pen(ScLine))
            using (var path   = RoundedRectSC(body, 6))
                e.Graphics.DrawPath(border, path);
            using (var ac   = new SolidBrush(accent))
            using (var clip = RoundedRectSC(body, 6))
            {
                var prev = e.Graphics.Clip;
                e.Graphics.SetClip(clip);
                e.Graphics.FillRectangle(ac, new Rectangle(0, 0, 3, card.Height));
                e.Graphics.Clip = prev;
            }
            var valSize = TextRenderer.MeasureText(valor, valFont);
            int dotZone = 14;
            int valX = card.Width - dotZone - valSize.Width - 4;
            TextRenderer.DrawText(e.Graphics, valor, valFont,
                new Rectangle(valX, 0, valSize.Width + 4, card.Height), AppTheme.TextDark,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(e.Graphics, nombre, AppTheme.Fonts.Caption(),
                new Rectangle(9, 0, valX - 12, card.Height), AppTheme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Color dotColor = conPrecio ? ScTealMid : Color.FromArgb(239, 159, 39);
            var dot = new Rectangle(card.Width - 12, (card.Height - 8) / 2, 8, 8);
            if (conPrecio)
                using (var b = new SolidBrush(dotColor)) e.Graphics.FillEllipse(b, dot);
            else
                using (var p = new Pen(dotColor, 1.6f)) e.Graphics.DrawEllipse(p, dot);
        };
        string tipText;
        if (conPrecio && catalogEntry != null)
        {
            decimal ufUnit  = catalogEntry.MatUf + catalogEntry.MoUf;
            decimal ufTotal = ufUnit * cantidad;
            tipText = $"{nombre}\n{valor}\nPrecio unit.: {FormatMoneyFromUf(ufUnit)}\nCosto total: {FormatMoneyFromUf(ufTotal)}";
        }
        else
        {
            tipText = $"{nombre} · {valor} · sin precio en catálogo";
        }
        resumenSCToolTip.SetToolTip(card, tipText);
        return card;
    }

    // ── SendCubicacionSCToBudget ──────────────────────────────────────────────
    private void SendCubicacionSCToBudget()
    {
        var totals = AggregateCubicacionSC();
        if (totals.Count == 0)
        {
            ShowToast("Nada que enviar", "No hay circuitos activos con cantidades en la cubicación C.SC.", ToastKind.Warning);
            return;
        }

        bool hayFlexiblesSinConfig = CubicacionSCEngine.HasFlexiblesWithoutConfig(CubicacionScData, ScConfig);
        if (hayFlexiblesSinConfig)
        {
            var r = MessageBox.Show(this,
                "Hay circuitos activos con cajas cuya tubería no tiene tubería flexible configurada en Parámetros.\n\nLa tubería flexible de esos circuitos no se incluirá en el envío.\n\n¿Continuar de todas formas?",
                "Tubería flexible sin configurar",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;
        }

        const string partidaDesc = "CUBICACION SERVICIOS COMUNES (C.SC)";
        var partida = host.ProjectSession.Itemizado.FirstOrDefault(i =>
            string.Equals(i.Descripcion, partidaDesc, StringComparison.OrdinalIgnoreCase));
        if (partida == null)
        {
            partida = new ItemizadoRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Item = "C.SC",
                Descripcion = partidaDesc,
                Unidad = "GL",
                Cantidad = 1
            };
            host.ProjectSession.Itemizado.Add(partida);
        }

        host.ProjectSession.Cubicacion.RemoveAll(c => c.ItemId == partida.Id);

        int conPrecio = 0, codigoSeq = 1;
        foreach (var kv in totals.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            var material = host.ProjectData.Materiales.FirstOrDefault(m =>
                string.Equals(m.Descripcion, kv.Key, StringComparison.OrdinalIgnoreCase));
            var row = new CubicacionRow
            {
                ItemId = partida.Id,
                Tipo = "MAT",
                Codigo = material?.Codigo ?? $"CSC-{codigoSeq:000}",
                Descripcion = kv.Key,
                Unidad = material?.Unidad is { Length: > 0 } u ? u : kv.Value.Unidad,
                Cantidad = Math.Round(kv.Value.Cantidad, 2),
                MatUf = material?.MatUf ?? 0m,
                MoUf  = material?.MoUf  ?? 0m,
                Area  = "C.SC"
            };
            if (material != null) conPrecio++;
            host.ProjectSession.Cubicacion.Add(row);
            codigoSeq++;
        }

        scLastSentHash = BuildScResumenHash(totals);
        UpdateEnviarBadge(scLastSentHash);
        MarkProjectDirty("itemizado", "cubicacion");
        ShowToast(
            "Enviado a presupuesto",
            $"{totals.Count} materiales en la partida {partidaDesc}. {conPrecio} con precio de catálogo, {totals.Count - conPrecio} pendientes de precio.",
            ToastKind.Success);
    }

    // ── ExportarResumenSCExcel ────────────────────────────────────────────────
    private void ExportarResumenSCExcel()
    {
        var totals = AggregateCubicacionSC();
        if (totals.Count == 0)
        {
            ShowToast("Sin materiales para exportar", "Agregue circuitos activos al cuadro de carga.", ToastKind.Warning);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Title    = "Exportar resumen C.SC",
            Filter   = "Excel (*.xlsx)|*.xlsx",
            FileName = $"Resumen_CSC_{ProjectTitle().Replace(" ", "_")}_{DateTime.Today:yyyyMMdd}.xlsx"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var catalogoDict = host.ProjectData.Materiales
            .ToDictionary(m => m.Descripcion, m => m, StringComparer.OrdinalIgnoreCase);

        using var wb = new ClosedXML.Excel.XLWorkbook();
        var ws = wb.Worksheets.Add("Resumen C.SC");

        ws.Cell(1, 1).Value = $"Resumen C.SC — {ProjectTitle()} — {DateTime.Today:dd/MM/yyyy}";
        ws.Range(1, 1, 1, 6).Merge().Style.Font.Bold = true;

        string[] headers = { "Categoría", "Material", "Cantidad", "Unidad", "UF Unit.", "UF Total" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(2, i + 1).Value = headers[i];
            ws.Cell(2, i + 1).Style.Font.Bold = true;
            ws.Cell(2, i + 1).Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromArgb(15, 111, 214);
            ws.Cell(2, i + 1).Style.Font.FontColor = ClosedXML.Excel.XLColor.White;
        }

        var grupos = totals
            .Select(kv => new { kv.Key, kv.Value, Cat = ScCategoriaMaterial(kv.Key) })
            .GroupBy(x => x.Cat.Cat)
            .OrderBy(g => g.First().Cat.Orden);

        int excelRow = 3;
        foreach (var grupo in grupos)
        {
            foreach (var x in grupo.OrderByDescending(i => i.Value.Cantidad))
            {
                decimal ufUnit  = catalogoDict.TryGetValue(x.Key, out var mat) ? mat.MatUf + mat.MoUf : 0m;
                decimal ufTotal = ufUnit * x.Value.Cantidad;
                ws.Cell(excelRow, 1).Value = grupo.Key;
                ws.Cell(excelRow, 2).Value = x.Key;
                ws.Cell(excelRow, 3).Value = (double)x.Value.Cantidad;
                ws.Cell(excelRow, 4).Value = x.Value.Unidad;
                if (ufUnit  != 0m) ws.Cell(excelRow, 5).Value = (double)ufUnit;
                if (ufTotal != 0m) ws.Cell(excelRow, 6).Value = (double)ufTotal;
                ws.Cell(excelRow, 3).Style.NumberFormat.Format = "#,##0.##";
                ws.Cell(excelRow, 5).Style.NumberFormat.Format = "#,##0.0000";
                ws.Cell(excelRow, 6).Style.NumberFormat.Format = "#,##0.0000";
                excelRow++;
            }
        }

        ws.Columns().AdjustToContents();
        wb.SaveAs(dlg.FileName);

        ShowToast("Resumen C.SC exportado", System.IO.Path.GetFileName(dlg.FileName), ToastKind.Success);
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); } catch { }
    }

    // ── PushScUndoSnapshot / UndoSC ───────────────────────────────────────────
    private void PushScUndoSnapshot()
    {
        try
        {
            string json = System.Text.Json.JsonSerializer.Serialize(CubicacionScData);
            if (scUndoStack.Count > 0 && scUndoStack.Peek() == json) return;
            scUndoStack.Push(json);
        }
        catch { }
    }

    private void UndoSC()
    {
        if (scUndoStack.Count == 0) return;
        string json = scUndoStack.Pop();
        try
        {
            var restored = System.Text.Json.JsonSerializer.Deserialize<List<CuadroCargaSCRow>>(json);
            if (restored == null) return;
            CubicacionScData.Clear();
            CubicacionScData.AddRange(restored);
            ReloadTablerosSCList();
            ReloadCircuitosSCGrid();
            RefreshResumenSC();
            MarkProjectDirty("cubicacion");
        }
        catch { }
    }

    // ── ScheduleScAutoSync / SetScSyncStatus / AutoSyncCubicacionSCToBudget ──
    private void ScheduleScAutoSync()
    {
        if (scAutoSyncTimer == null)
        {
            scAutoSyncTimer = new System.Windows.Forms.Timer { Interval = 2500 };
            scAutoSyncTimer.Tick += (_, _) =>
            {
                scAutoSyncTimer.Stop();
                AutoSyncCubicacionSCToBudget();
            };
        }
        scAutoSyncTimer.Stop();
        scAutoSyncTimer.Start();
        SetScSyncStatus("⟳  Sincronizando…", AppTheme.Muted);
    }

    private void SetScSyncStatus(string text, Color color)
    {
        if (lblScSyncStatus == null || lblScSyncStatus.IsDisposed) return;
        lblScSyncStatus.Text = text;
        lblScSyncStatus.ForeColor = color;
    }

    private void AutoSyncCubicacionSCToBudget()
    {
        var totals = AggregateCubicacionSC();
        if (totals.Count == 0) { SetScSyncStatus("", AppTheme.Muted); return; }

        const string partidaDesc = "CUBICACION SERVICIOS COMUNES (C.SC)";
        var partida = host.ProjectSession.Itemizado.FirstOrDefault(i =>
            string.Equals(i.Descripcion, partidaDesc, StringComparison.OrdinalIgnoreCase));
        if (partida == null)
        {
            partida = new ItemizadoRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Item = "C.SC",
                Descripcion = partidaDesc,
                Unidad = "GL",
                Cantidad = 1
            };
            host.ProjectSession.Itemizado.Add(partida);
        }

        host.ProjectSession.Cubicacion.RemoveAll(c => c.ItemId == partida.Id);

        int codigoSeq = 1;
        foreach (var kv in totals.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            var material = host.ProjectData.Materiales.FirstOrDefault(m =>
                string.Equals(m.Descripcion, kv.Key, StringComparison.OrdinalIgnoreCase));
            host.ProjectSession.Cubicacion.Add(new CubicacionRow
            {
                ItemId = partida.Id,
                Tipo = "MAT",
                Codigo = material?.Codigo ?? $"CSC-{codigoSeq:000}",
                Descripcion = kv.Key,
                Unidad = material?.Unidad is { Length: > 0 } u ? u : kv.Value.Unidad,
                Cantidad = Math.Round(kv.Value.Cantidad, 2),
                MatUf = material?.MatUf ?? 0m,
                MoUf  = material?.MoUf  ?? 0m,
                Area  = "C.SC"
            });
            codigoSeq++;
        }

        scLastSentHash = BuildScResumenHash(totals);
        UpdateEnviarBadge(scLastSentHash);
        MarkProjectDirty("itemizado", "cubicacion");
        SetScSyncStatus($"✓  Sincronizado {DateTime.Now:HH:mm}", AppTheme.Green);
    }

    // ── AddTableroSC / EditTableroSC / ShowTableroSCDialog ───────────────────
    private void AddTableroSC() => ShowTableroSCDialog(null);
    private void EditTableroSC() => ShowTableroSCDialog(CurrentCuadroSC);

    private void ShowTableroSCDialog(CuadroCargaSCRow? existing)
    {
        bool esNuevo = existing == null;
        using var dialog = new Form
        {
            Text = esNuevo ? "Nuevo cuadro de carga" : $"Editar {existing!.Nombre}",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(460, 264),
            Font = AppTheme.Fonts.Body(),
            BackColor = Color.White,
            Padding = AppTheme.Pad(0)
        };

        var header = new Label
        {
            Dock = DockStyle.Top,
            Height = 58,
            Text = esNuevo
                ? "Defina el tablero y cuántos espacios de circuito proyecta el plano.\nDespués podrá crearlos en lote por tipo (alumbrado / enchufe / fuerza)."
                : "Modifique el nombre del tablero o la cantidad de circuitos proyectados.",
            Font = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            BackColor = ScGrayBg,
            Padding = AppTheme.Pad(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        dialog.Controls.Add(header);

        var lblNombre = new Label { Text = "Nombre del tablero", Left = 18, Top = 74, Width = 250, Font = AppTheme.Fonts.Caption(FontStyle.Bold), ForeColor = AppTheme.TextDark };
        var txtNombre = new TextBox
        {
            Left = 18, Top = 96, Width = 424,
            Font = AppTheme.Fonts.Body(),
            Text = esNuevo ? $"TDA SC {CubicacionScData.Count + 1}" : existing!.Nombre
        };
        var lblProy = new Label { Text = "Circuitos proyectados (espacios del cuadro de carga)", Left = 18, Top = 134, Width = 330, Font = AppTheme.Fonts.Caption(FontStyle.Bold), ForeColor = AppTheme.TextDark };
        var nudProy = new NumericUpDown
        {
            Left = 18, Top = 156, Width = 96,
            Minimum = 1, Maximum = 300,
            Font = AppTheme.Fonts.Body(),
            Value = esNuevo ? 40 : Math.Max(1, existing!.CircuitosProyectados)
        };
        var hint = new Label
        {
            Left = 126, Top = 158, Width = 320, Height = 30,
            Text = "Ej.: 40 espacios = 15 alumbrado + 15 enchufe + 10 disponibles",
            Font = AppTheme.Fonts.Caption(),
            ForeColor = ScFaint
        };

        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Muted, 100);
        cancel.SetBounds(232, 208, 100, 36);
        cancel.DialogResult = DialogResult.Cancel;
        var ok = ActionButton(esNuevo ? "Crear tablero" : "Guardar cambios", AppTheme.Navy, Color.White, 136);
        ok.SetBounds(340, 208, 136, 36);
        ok.Left = dialog.ClientSize.Width - ok.Width - 18;
        cancel.Left = ok.Left - cancel.Width - 8;
        ok.DialogResult = DialogResult.OK;
        dialog.Controls.AddRange(new Control[] { lblNombre, txtNombre, lblProy, nudProy, hint, cancel, ok });
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        txtNombre.SelectAll();

        if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(txtNombre.Text)) return;

        if (esNuevo)
        {
            CubicacionScData.Add(new CuadroCargaSCRow
            {
                Nombre = txtNombre.Text.Trim().ToUpperInvariant(),
                CircuitosProyectados = (int)nudProy.Value
            });
            cubicacionScSelectedIndex = CubicacionScData.Count - 1;
        }
        else
        {
            existing!.Nombre = txtNombre.Text.Trim().ToUpperInvariant();
            existing.CircuitosProyectados = (int)nudProy.Value;
        }

        MarkProjectDirty("cubicacion");
        ReloadTablerosSCList();
    }

    // ── RemoveTableroSC ───────────────────────────────────────────────────────
    private void RemoveTableroSC()
    {
        var cuadro = CurrentCuadroSC;
        if (cuadro == null) return;
        if (MessageBox.Show(this, $"¿Eliminar el tablero {cuadro.Nombre} y sus {cuadro.Circuitos.Count} circuitos?",
                "Cubicación C.SC", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        PushScUndoSnapshot();
        CubicacionScData.RemoveAt(cubicacionScSelectedIndex);
        cubicacionScSelectedIndex = Math.Min(cubicacionScSelectedIndex, CubicacionScData.Count - 1);
        MarkProjectDirty("cubicacion");
        ReloadTablerosSCList();
    }

    // ── AddCircuitoSC / RemoveCircuitoSC ──────────────────────────────────────
    private void AddCircuitoSC()
    {
        var cuadro = CurrentCuadroSC;
        if (cuadro == null) { ShowToast("Cree primero un tablero", "Use + Tablero para crear el cuadro de carga.", ToastKind.Warning); return; }
        PushScUndoSnapshot();
        int numero = cuadro.Circuitos.Count == 0 ? 1 : cuadro.Circuitos.Max(c => c.Numero) + 1;
        var nuevo = new CircuitoSCRow { Numero = numero };
        ApplySistemaToCircuito(nuevo, ScConfig.Sistemas.FirstOrDefault()?.Nombre ?? "");
        cuadro.Circuitos.Add(nuevo);
        MarkProjectDirty("cubicacion");
        ReloadCircuitosSCGrid();
    }

    private void RemoveCircuitoSC()
    {
        var cuadro = CurrentCuadroSC;
        if (cuadro == null || gridCircuitosSC.CurrentRow == null) return;
        PushScUndoSnapshot();
        string? id = gridCircuitosSC.CurrentRow.Tag as string;
        int removed = cuadro.Circuitos.RemoveAll(c => c.Id == id);
        if (removed > 0)
        {
            MarkProjectDirty("cubicacion");
            ReloadCircuitosSCGrid();
        }
    }

    // ── ShowBatchCircuitosSCDialog ────────────────────────────────────────────
    private void ShowBatchCircuitosSCDialog()
    {
        var cuadro = CurrentCuadroSC;
        if (cuadro == null) { ShowToast("Cree primero un tablero", "Use + Tablero para crear el cuadro de carga.", ToastKind.Warning); return; }

        using var dialog = new Form
        {
            Text = $"Agregar circuitos en lote — {cuadro.Nombre}",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(960, 430),
            Font = AppTheme.Fonts.Body(),
            BackColor = Color.White
        };

        var header = new Label
        {
            Dock = DockStyle.Top,
            Height = 58,
            Text = "Defina grupos por tipo y sistema, y cree todos los circuitos de una vez con numeración automática.\nLuego solo completará distancias, largos y artefactos de cada circuito en la grilla.",
            Font = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            BackColor = ScGrayBg,
            Padding = AppTheme.Pad(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        dialog.Controls.Add(header);

        var grid = MakeGrid();
        grid.ReadOnly = false;
        grid.AllowUserToAddRows = false;
        grid.Dock = DockStyle.None;
        grid.SetBounds(16, 72, 928, 226);
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        grid.DataError += (_, e) => e.ThrowException = false;
        DataGridViewComboBoxColumn BatchCombo(string name, string hdr, int width, IList<string> items) => new()
        {
            Name = name,
            HeaderText = hdr,
            Width = width,
            FlatStyle = FlatStyle.Flat,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
            DataSource = items
        };
        var sistemasBatch = ScConfig.Sistemas.Select(s => s.Nombre).ToList();
        string sistemaDefault = sistemasBatch.FirstOrDefault() ?? "";
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cant", HeaderText = "Cantidad", Width = 70, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        grid.Columns.Add(BatchCombo("Tipo", "Tipo de circuito", 130, new List<string> { "Alumbrado", "Enchufe", "Clima", "Disponible" }));
        grid.Columns.Add(BatchCombo("Sistema", "Sistema", 116, sistemasBatch));
        grid.Columns.Add(BatchCombo("Tub", "Tubería", 96, ScConfig.TiposTuberia.ToList()));
        grid.Columns.Add(BatchCombo("TubSec", "Sección tubería", 110, ScConfig.DiametrosTuberia.ToList()));
        grid.Columns.Add(BatchCombo("Cond", "Conductor distribución", 150, ScConfig.TiposConductor.ToList()));
        grid.Columns.Add(BatchCombo("Sec", "Sección distrib.", 110, ScConfig.SeccionesConductor.ToList()));
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Rango", HeaderText = "Numeración", Width = 96, ReadOnly = true, DefaultCellStyle = { BackColor = ScCalcBg, ForeColor = ScFaint } });
        grid.Rows.Add("15", "Alumbrado", sistemaDefault, "PVCLH", "20mm", "H07V-U", "1.5mm2", "");
        grid.Rows.Add("15", "Enchufe", sistemaDefault, "PVCLH", "20mm", "H07V-U", "2.5mm2", "");
        grid.Rows.Add("10", "Disponible", sistemaDefault, "PVCLH", "20mm", "H07V-U", "1.5mm2", "");
        dialog.Controls.Add(grid);

        var lblTotal = new Label
        {
            Left = 16, Top = 312, Width = 928, Height = 34,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.Muted,
            BackColor = ScTealBg,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(12, 0, 0, 0)
        };
        dialog.Controls.Add(lblTotal);

        void UpdateTotal()
        {
            int total = 0;
            int numero = cuadro.Circuitos.Count == 0 ? 1 : cuadro.Circuitos.Max(c => c.Numero) + 1;
            int siguiente = numero;
            foreach (DataGridViewRow r in grid.Rows)
            {
                int cant = ScParseInt(Convert.ToString(r.Cells["Cant"].Value) ?? "", 0);
                r.Cells["Rango"].Value = cant > 0 ? $"{siguiente} – {siguiente + cant - 1}" : "—";
                siguiente += cant;
                total += cant;
            }
            int yaCreados = cuadro.Circuitos.Count;
            bool excede = (total + yaCreados) > cuadro.CircuitosProyectados;
            lblTotal.Text = excede
                ? $"⚠  Total a crear: {total}  ·  existentes: {yaCreados}  ·  EXCEDE los {cuadro.CircuitosProyectados} espacios proyectados del tablero"
                : $"✓  Total a crear: {total}  ·  existentes: {yaCreados}  ·  proyectados: {cuadro.CircuitosProyectados}";
            lblTotal.BackColor = excede ? Color.FromArgb(252, 235, 235) : ScTealBg;
            lblTotal.ForeColor = excede ? Color.FromArgb(121, 31, 31) : ScTealFg;
        }
        grid.CellValueChanged += (_, _) => UpdateTotal();
        UpdateTotal();

        var btnGrupo = ActionButton("+ Agregar grupo", Color.White, AppTheme.Navy, 136);
        btnGrupo.SetBounds(16, 372, 136, 38);
        btnGrupo.Click += (_, _) => { grid.Rows.Add("1", "Alumbrado", sistemaDefault, "PVCLH", "20mm", "H07V-U", "1.5mm2", ""); UpdateTotal(); };
        dialog.Controls.Add(btnGrupo);

        var btnQuitarGrupo = ActionButton("Quitar grupo", Color.White, AppTheme.Muted, 116);
        btnQuitarGrupo.SetBounds(160, 372, 116, 38);
        btnQuitarGrupo.Click += (_, _) => { if (grid.CurrentRow != null && grid.Rows.Count > 1) { grid.Rows.Remove(grid.CurrentRow); UpdateTotal(); } };
        dialog.Controls.Add(btnQuitarGrupo);

        var btnCancelar = ActionButton("Cancelar", Color.White, AppTheme.Muted, 100);
        btnCancelar.SetBounds(688, 372, 100, 38);
        btnCancelar.DialogResult = DialogResult.Cancel;
        dialog.Controls.Add(btnCancelar);
        dialog.CancelButton = btnCancelar;

        var btnCrear = ActionButton("Crear circuitos", AppTheme.Green, Color.White, 148);
        btnCrear.SetBounds(796, 372, 148, 38);
        btnCrear.DialogResult = DialogResult.OK;
        dialog.Controls.Add(btnCrear);
        dialog.AcceptButton = btnCrear;

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        int numeroBase = cuadro.Circuitos.Count == 0 ? 1 : cuadro.Circuitos.Max(c => c.Numero) + 1;
        int creados = 0;
        foreach (DataGridViewRow r in grid.Rows)
        {
            int cant = ScParseInt(Convert.ToString(r.Cells["Cant"].Value) ?? "", 0);
            string tipo = Convert.ToString(r.Cells["Tipo"].Value) ?? "Alumbrado";
            string sistema = Convert.ToString(r.Cells["Sistema"].Value) ?? sistemaDefault;
            bool disponible = string.Equals(tipo, "Disponible", StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < cant; i++)
            {
                var nuevo = new CircuitoSCRow
                {
                    Numero = numeroBase++,
                    Tipo = disponible ? "" : tipo,
                    Estado = disponible ? "Disponible" : "Activo",
                    TipoTuberia = Convert.ToString(r.Cells["Tub"].Value) ?? "PVCLH",
                    SeccionTuberia = Convert.ToString(r.Cells["TubSec"].Value) ?? "20mm",
                    ConductorDistribucion = Convert.ToString(r.Cells["Cond"].Value) ?? "H07V-U",
                    SeccionDistribucion = Convert.ToString(r.Cells["Sec"].Value) ?? "1.5mm2",
                    Cajas100x65 = disponible ? 0 : 1
                };
                ApplySistemaToCircuito(nuevo, sistema);
                cuadro.Circuitos.Add(nuevo);
                creados++;
            }
        }

        if (creados > 0)
        {
            MarkProjectDirty("cubicacion");
            ReloadCircuitosSCGrid();
            ShowToast("Circuitos creados", $"{creados} circuitos agregados a {cuadro.Nombre}. Solo falta completar distancias, largos y artefactos.", ToastKind.Success);
        }
    }

    // ── ReloadTablerosSCList ──────────────────────────────────────────────────
    private void ReloadTablerosSCList()
    {
        listTablerosSC.BeginUpdate();
        listTablerosSC.Items.Clear();
        foreach (var cuadro in CubicacionScData)
            listTablerosSC.Items.Add(cuadro.Nombre);
        listTablerosSC.EndUpdate();
        if (cubicacionScSelectedIndex >= CubicacionScData.Count)
            cubicacionScSelectedIndex = CubicacionScData.Count - 1;
        if (cubicacionScSelectedIndex >= 0)
            listTablerosSC.SelectedIndex = cubicacionScSelectedIndex;
        ReloadCircuitosSCGrid();
    }

    // ── ReloadCircuitosSCGrid ─────────────────────────────────────────────────
    private void ReloadCircuitosSCGrid()
    {
        cubicacionScLoadingGrid = true;
        try
        {
            gridCircuitosSC.Rows.Clear();
            var cuadro = CurrentCuadroSC;
            panelEmptySC.Visible = cuadro == null;
            if (cuadro == null)
            {
                UpdateTableroSCHeaderTexts();
                RefreshResumenSC();
                return;
            }

            foreach (var c in cuadro.Circuitos.OrderBy(x => x.Numero))
            {
                int idx = gridCircuitosSC.Rows.Add(
                    c.Numero.ToString(CultureInfo.InvariantCulture),
                    c.Tipo,
                    c.Estado,
                    c.Sistema,
                    ScNum(c.DistanciaTablero),
                    ScNum(c.LargoCircuito),
                    c.TipoTuberia,
                    c.SeccionTuberia,
                    ScNum(c.LargoTuberia),
                    c.ConductorDerivacion,
                    c.SeccionDerivacion,
                    ScNum(c.LargoDerivacion),
                    c.ConductorDistribucion,
                    c.SeccionDistribucion,
                    ScNum(c.NumConductores),
                    ScNum(c.LargoDistribucion),
                    ScArtefactosResumen(c));
                gridCircuitosSC.Rows[idx].Tag = c.Id;
                ApplyCircuitoSCRowStyle(gridCircuitosSC.Rows[idx], c);
            }

            UpdateTableroSCHeaderTexts();
            RefreshResumenSC();
        }
        finally
        {
            cubicacionScLoadingGrid = false;
        }

        LoadArtefactosDetailSC();
    }

    // ── Utilidades estáticas de parsing y estilo ──────────────────────────────
    private static string ScNum(decimal v) =>
        v == 0m ? "" : v.ToString("0.##", CultureInfo.CurrentCulture);

    private static string ScAbbrev(string nombre)
    {
        nombre = (nombre ?? "").Trim();
        return nombre.Length == 0 ? "?" : nombre.Substring(0, 1).ToUpperInvariant();
    }

    private static void ApplyCircuitoSCRowStyle(DataGridViewRow row, CircuitoSCRow c)
    {
        Color fore = c.EsActivo ? AppTheme.TextDark : (c.EsReservaEquipada ? ScAmberFg : ScFaint);
        row.DefaultCellStyle.ForeColor = fore;
    }

    private static int ScParseInt(string raw, int fallback)
        => int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out int v) ? v : fallback;

    private static decimal ScParseDec(string raw, decimal fallback)
    {
        raw = raw.Trim();
        if (raw.Length == 0) return 0m;
        if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal v)) return v;
        if (decimal.TryParse(raw.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out v)) return v;
        return fallback;
    }

    // ── ActionButton ──────────────────────────────────────────────────────────
    private static Button ActionButton(string text, Color bg, Color fg, int width) =>
        new Button
        {
            Text = text,
            Width = width,
            Height = 34,
            BackColor = bg,
            ForeColor = fg,
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 0 },
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            Margin = AppTheme.Pad(0, 0, 0, 4)
        };

    // ── MakeGrid ──────────────────────────────────────────────────────────────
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
        g.AlternatingRowsDefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        EnableDoubleBuffer(g);
        InstallGridHover(g);
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        g.AllowUserToResizeRows = false;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        AppTheme.ApplyProfessionalGridTheme(g);
        ProfessionalUiStyles.ApplyTableGrid(g);
        AppTheme.ApplyGridHeaderTypography(g);
        return g;
    }

    private static void InstallGridHover(DataGridView grid)
    {
        var originalColors = new Dictionary<DataGridViewRow, Color>();
        DataGridViewRow? hoveredRow = null;

        void Restore()
        {
            if (hoveredRow != null && !hoveredRow.IsNewRow && originalColors.TryGetValue(hoveredRow, out var c))
            {
                hoveredRow.DefaultCellStyle.BackColor = c;
                originalColors.Remove(hoveredRow);
            }
            hoveredRow = null;
        }

        grid.CellMouseEnter += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
            var row = grid.Rows[e.RowIndex];
            if (row.IsNewRow || ReferenceEquals(row, hoveredRow)) return;
            Restore();
            hoveredRow = row;
            originalColors[row] = row.DefaultCellStyle.BackColor;
            row.DefaultCellStyle.BackColor = AppTheme.GridHover;
        };
        grid.MouseLeave += (_, _) => Restore();
        grid.RowsRemoved += (_, _) => { originalColors.Clear(); hoveredRow = null; };
        grid.Disposed += (_, _) => originalColors.Clear();
    }

    // ── CleanCard ─────────────────────────────────────────────────────────────
    private static Panel CleanCard(string title, string subtitle = "")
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
            Text = title, Location = new Point(18, 14), AutoSize = false,
            Size = new Size(320, 22), Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel, AutoEllipsis = true
        };
        p.Controls.Add(lbl);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle, Location = new Point(18, 36), AutoSize = false,
                Size = new Size(320, 18), Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted, BackColor = AppTheme.Panel, AutoEllipsis = true
            };
            p.Controls.Add(sub);
        }
        return p;
    }

    // ── EnableDoubleBuffer / BeginSmoothUpdate / EndSmoothUpdate ──────────────
    private static void EnableDoubleBuffer(Control control)
    {
        typeof(Control).InvokeMember("DoubleBuffered",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
            null, control, new object[] { true });
    }

    private static void BeginSmoothUpdate(Control control)
    {
        if (control == null || control.IsDisposed) return;
        control.SuspendLayout();
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
    }

    private static void EndSmoothUpdate(Control control)
    {
        if (control == null || control.IsDisposed) return;
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
        control.ResumeLayout(true);
        if (control.IsDisposed) return;
        control.Invalidate(true);
        if (control.IsHandleCreated)
            control.Update();
    }

    // ── RoundedRectSC ─────────────────────────────────────────────────────────
    private static GraphicsPath RoundedRectSC(Rectangle r, int radius)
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
}

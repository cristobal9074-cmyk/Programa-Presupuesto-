using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Diálogo para crear circuitos en lote en un cuadro de carga C.SC.
/// Los circuitos resultantes ya tienen <see cref="CubicacionSCEngine.ApplySistema"/> aplicado.
/// </summary>
internal sealed class CubicacionSCBatchDialog : Form
{
    private static Color ScTealBg  => AppTheme.SuccessSoft;
    private static Color ScTealFg  => AppTheme.SuccessFg;
    private static Color ScGrayBg  => AppTheme.PanelSoft;
    private static Color ScCalcBg  => AppTheme.Bg;
    private static Color ScFaint   => AppTheme.Muted;
    private static Color ScLine    => AppTheme.Border;

    public IReadOnlyList<CircuitoSCRow> CreatedCircuits => _created;
    private readonly List<CircuitoSCRow> _created = new();

    public CubicacionSCBatchDialog(CuadroCargaSCRow cuadro, CubicacionScConfig config)
    {
        Text            = $"Agregar circuitos en lote — {cuadro.Nombre}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition   = FormStartPosition.CenterParent;
        MinimizeBox     = false;
        MaximizeBox     = false;
        ClientSize      = new Size(960, 430);
        Font            = AppTheme.Fonts.Body();
        BackColor       = AppTheme.Panel;

        var header = new Label
        {
            Dock      = DockStyle.Top,
            Height    = 58,
            Text      = "Defina grupos por tipo y sistema, y cree todos los circuitos de una vez con numeración automática.\nLuego solo completará distancias, largos y artefactos de cada circuito en la grilla.",
            Font      = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            BackColor = ScGrayBg,
            Padding   = AppTheme.Pad(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        Controls.Add(header);

        var grid = MakeGrid();
        grid.ReadOnly = false;
        grid.AllowUserToAddRows = false;
        grid.Dock = DockStyle.None;
        grid.SetBounds(16, 72, 928, 226);
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.EditMode            = DataGridViewEditMode.EditOnEnter;
        grid.DataError          += (_, e) => e.ThrowException = false;

        DataGridViewComboBoxColumn BatchCombo(string name, string hdr, int width, IList<string> items) => new()
        {
            Name         = name,
            HeaderText   = hdr,
            Width        = width,
            FlatStyle    = FlatStyle.Flat,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,
            DataSource   = items
        };

        var sistemasBatch   = config.Sistemas.Select(s => s.Nombre).ToList();
        string sistemaDefault = sistemasBatch.FirstOrDefault() ?? "";
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cant", HeaderText = "Cantidad", Width = 70, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        grid.Columns.Add(BatchCombo("Tipo",   "Tipo de circuito",      130, new List<string> { "Alumbrado", "Enchufe", "Clima", "Disponible" }));
        grid.Columns.Add(BatchCombo("Sistema","Sistema",                116, sistemasBatch));
        grid.Columns.Add(BatchCombo("Tub",    "Tubería",                 96, config.TiposTuberia.ToList()));
        grid.Columns.Add(BatchCombo("TubSec", "Sección tubería",        110, config.DiametrosTuberia.ToList()));
        grid.Columns.Add(BatchCombo("Cond",   "Conductor distribución", 150, config.TiposConductor.ToList()));
        grid.Columns.Add(BatchCombo("Sec",    "Sección distrib.",       110, config.SeccionesConductor.ToList()));
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Rango", HeaderText = "Numeración", Width = 96, ReadOnly = true, DefaultCellStyle = { BackColor = ScCalcBg, ForeColor = ScFaint } });
        grid.Rows.Add("15", "Alumbrado",  sistemaDefault, "PVCLH", "20mm", "H07V-U", "1.5mm2", "");
        grid.Rows.Add("15", "Enchufe",    sistemaDefault, "PVCLH", "20mm", "H07V-U", "2.5mm2", "");
        grid.Rows.Add("10", "Disponible", sistemaDefault, "PVCLH", "20mm", "H07V-U", "1.5mm2", "");
        Controls.Add(grid);

        var lblTotal = new Label
        {
            Left = 16, Top = 312, Width = 928, Height = 34,
            Font      = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.Muted,
            BackColor = ScTealBg,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding   = AppTheme.Pad(12, 0, 0, 0)
        };
        Controls.Add(lblTotal);

        void UpdateTotal()
        {
            int total    = 0;
            int numero   = cuadro.Circuitos.Count == 0 ? 1 : cuadro.Circuitos.Max(c => c.Numero) + 1;
            int siguiente = numero;
            foreach (DataGridViewRow r in grid.Rows)
            {
                int cant = ParseInt(Convert.ToString(r.Cells["Cant"].Value) ?? "", 0);
                r.Cells["Rango"].Value = cant > 0 ? $"{siguiente} – {siguiente + cant - 1}" : "—";
                siguiente += cant;
                total += cant;
            }
            int yaCreados = cuadro.Circuitos.Count;
            bool excede   = (total + yaCreados) > cuadro.CircuitosProyectados;
            lblTotal.Text      = excede
                ? $"⚠  Total a crear: {total}  ·  existentes: {yaCreados}  ·  EXCEDE los {cuadro.CircuitosProyectados} espacios proyectados del tablero"
                : $"✓  Total a crear: {total}  ·  existentes: {yaCreados}  ·  proyectados: {cuadro.CircuitosProyectados}";
            lblTotal.BackColor = excede ? AppTheme.ErrorSoft : ScTealBg;
            lblTotal.ForeColor = excede ? AppTheme.ErrorFg   : ScTealFg;
        }
        grid.CellValueChanged += (_, _) => UpdateTotal();
        UpdateTotal();

        var btnGrupo = MakeButton("+ Agregar grupo", AppTheme.Panel, AppTheme.Navy, 136);
        btnGrupo.SetBounds(16, 372, 136, 38);
        btnGrupo.Click += (_, _) => { grid.Rows.Add("1", "Alumbrado", sistemaDefault, "PVCLH", "20mm", "H07V-U", "1.5mm2", ""); UpdateTotal(); };
        Controls.Add(btnGrupo);

        var btnQuitarGrupo = MakeButton("Quitar grupo", AppTheme.Panel, AppTheme.Muted, 116);
        btnQuitarGrupo.SetBounds(160, 372, 116, 38);
        btnQuitarGrupo.Click += (_, _) => { if (grid.CurrentRow != null && grid.Rows.Count > 1) { grid.Rows.Remove(grid.CurrentRow); UpdateTotal(); } };
        Controls.Add(btnQuitarGrupo);

        var btnCancelar = MakeButton("Cancelar", AppTheme.Panel, AppTheme.Muted, 100);
        btnCancelar.SetBounds(688, 372, 100, 38);
        btnCancelar.DialogResult = DialogResult.Cancel;
        Controls.Add(btnCancelar);
        CancelButton = btnCancelar;

        var btnCrear = MakeButton("Crear circuitos", AppTheme.Green, AppTheme.OnPrimary, 148);
        btnCrear.SetBounds(796, 372, 148, 38);
        Controls.Add(btnCrear);
        AcceptButton = btnCrear;

        btnCrear.Click += (_, _) =>
        {
            int numeroBase = cuadro.Circuitos.Count == 0 ? 1 : cuadro.Circuitos.Max(c => c.Numero) + 1;
            _created.Clear();
            foreach (DataGridViewRow r in grid.Rows)
            {
                int cant       = ParseInt(Convert.ToString(r.Cells["Cant"].Value) ?? "", 0);
                string tipo    = Convert.ToString(r.Cells["Tipo"].Value) ?? "Alumbrado";
                string sistema = Convert.ToString(r.Cells["Sistema"].Value) ?? sistemaDefault;
                bool disponible = string.Equals(tipo, "Disponible", StringComparison.OrdinalIgnoreCase);
                for (int i = 0; i < cant; i++)
                {
                    var nuevo = new CircuitoSCRow
                    {
                        Numero                = numeroBase++,
                        Tipo                  = disponible ? "" : tipo,
                        Estado                = disponible ? "Disponible" : "Activo",
                        TipoTuberia           = Convert.ToString(r.Cells["Tub"].Value) ?? "PVCLH",
                        SeccionTuberia        = Convert.ToString(r.Cells["TubSec"].Value) ?? "20mm",
                        ConductorDistribucion = Convert.ToString(r.Cells["Cond"].Value) ?? "H07V-U",
                        SeccionDistribucion   = Convert.ToString(r.Cells["Sec"].Value) ?? "1.5mm2",
                        Cajas100x65           = disponible ? 0 : 1
                    };
                    CubicacionSCEngine.ApplySistema(nuevo, sistema, config);
                    _created.Add(nuevo);
                }
            }
            if (_created.Count > 0)
                DialogResult = DialogResult.OK;
        };
    }

    private static int ParseInt(string raw, int fallback)
    {
        raw = raw.Trim();
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.CurrentCulture, out int v) ? v : fallback;
    }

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
        b.FlatAppearance.BorderSize            = 0;
        b.FlatAppearance.MouseOverBackColor    = bg == AppTheme.Navy  ? AppTheme.Blue :
                                                 bg == AppTheme.Green ? AppTheme.Green :
                                                 AppTheme.PanelSoft;
        return b;
    }

    private static DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            AllowUserToAddRows     = false,
            AllowUserToDeleteRows  = false,
            AllowUserToResizeRows  = false,
            RowHeadersVisible      = false,
            AutoSizeColumnsMode    = DataGridViewAutoSizeColumnsMode.None,
            SelectionMode          = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor        = AppTheme.Panel,
            GridColor              = ScLine,
            BorderStyle            = BorderStyle.None,
            ColumnHeadersHeight    = 32,
            RowTemplate            = { Height = 28 },
            Font                   = AppTheme.Fonts.Body()
        };
        g.ColumnHeadersDefaultCellStyle.BackColor  = AppTheme.PanelSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor  = AppTheme.Navy;
        g.ColumnHeadersDefaultCellStyle.Font       = AppTheme.Fonts.Body(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment  = DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersBorderStyle                 = DataGridViewHeaderBorderStyle.None;
        g.DefaultCellStyle.BackColor               = AppTheme.Panel;
        g.DefaultCellStyle.ForeColor               = AppTheme.TextDark;
        g.DefaultCellStyle.SelectionBackColor      = AppTheme.InfoSoft;
        g.DefaultCellStyle.SelectionForeColor      = AppTheme.Navy;
        return g;
    }
}

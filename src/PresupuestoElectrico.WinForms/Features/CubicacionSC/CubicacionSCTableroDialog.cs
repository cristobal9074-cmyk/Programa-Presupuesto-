using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Diálogo para crear o editar un cuadro de carga C.SC.
/// Devuelve DialogResult.OK cuando el usuario confirma.
/// Las propiedades Nombre y CircuitosProyectados contienen los valores elegidos.
/// </summary>
internal sealed class CubicacionSCTableroDialog : Form
{
    private static Color ScGrayBg => AppTheme.PanelSoft;
    private static Color ScFaint  => AppTheme.Muted;

    public string NombreTablero { get; private set; } = "";
    public int CircuitosProyectados { get; private set; } = 40;

    public CubicacionSCTableroDialog(int tableroCount, CuadroCargaSCRow? existing)
    {
        bool esNuevo = existing == null;
        Text = esNuevo ? "Nuevo cuadro de carga" : $"Editar {existing!.Nombre}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition   = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize  = new Size(460, 264);
        Font        = AppTheme.Fonts.Body();
        BackColor   = AppTheme.Panel;
        Padding     = AppTheme.Pad(0);

        var header = new Label
        {
            Dock    = DockStyle.Top,
            Height  = 58,
            Text    = esNuevo
                ? "Defina el tablero y cuántos espacios de circuito proyecta el plano.\nDespués podrá crearlos en lote por tipo (alumbrado / enchufe / fuerza)."
                : "Modifique el nombre del tablero o la cantidad de circuitos proyectados.",
            Font      = AppTheme.Fonts.Caption(),
            ForeColor = AppTheme.Muted,
            BackColor = ScGrayBg,
            Padding   = AppTheme.Pad(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        Controls.Add(header);

        var lblNombre = new Label { Text = "Nombre del tablero", Left = 18, Top = 74, Width = 250, Font = AppTheme.Fonts.Caption(FontStyle.Bold), ForeColor = AppTheme.TextDark };
        var txtNombre = new TextBox
        {
            Left = 18, Top = 96, Width = 424,
            Font = AppTheme.Fonts.Body(),
            Text = esNuevo ? $"TDA SC {tableroCount + 1}" : existing!.Nombre
        };
        var lblProy = new Label { Text = "Circuitos proyectados (espacios del cuadro de carga)", Left = 18, Top = 134, Width = 330, Font = AppTheme.Fonts.Caption(FontStyle.Bold), ForeColor = AppTheme.TextDark };
        var nudProy = new NumericUpDown
        {
            Left = 18, Top = 156, Width = 96,
            Minimum = 1, Maximum = 300,
            Font  = AppTheme.Fonts.Body(),
            Value = esNuevo ? 40 : Math.Max(1, existing!.CircuitosProyectados)
        };
        var hint = new Label
        {
            Left = 126, Top = 158, Width = 320, Height = 30,
            Text      = "Ej.: 40 espacios = 15 alumbrado + 15 enchufe + 10 disponibles",
            Font      = AppTheme.Fonts.Caption(),
            ForeColor = ScFaint
        };

        var cancel = MakeButton("Cancelar", AppTheme.Panel, AppTheme.Muted, 100);
        cancel.SetBounds(232, 208, 100, 36);
        cancel.DialogResult = DialogResult.Cancel;

        var ok = MakeButton(esNuevo ? "Crear tablero" : "Guardar cambios", AppTheme.Navy, AppTheme.OnPrimary, 136);
        ok.SetBounds(340, 208, 136, 36);
        ok.Left         = ClientSize.Width - ok.Width - 18;
        cancel.Left     = ok.Left - cancel.Width - 8;
        ok.DialogResult = DialogResult.OK;

        Controls.AddRange(new Control[] { lblNombre, txtNombre, lblProy, nudProy, hint, cancel, ok });
        AcceptButton = ok;
        CancelButton = cancel;
        txtNombre.SelectAll();

        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtNombre.Text)) return;
            NombreTablero = txtNombre.Text.Trim().ToUpperInvariant();
            CircuitosProyectados = (int)nudProy.Value;
        };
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
        b.FlatAppearance.BorderSize  = 0;
        b.FlatAppearance.MouseOverBackColor = bg == AppTheme.Navy ? AppTheme.Blue : AppTheme.PanelSoft;
        return b;
    }
}

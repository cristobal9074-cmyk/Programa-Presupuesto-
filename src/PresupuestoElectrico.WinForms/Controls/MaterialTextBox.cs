using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class MaterialTextBox : TextBox
{
    private readonly Color underlineNormal = AppTheme.Border;
    private readonly Color underlineFocus = AppTheme.Blue;
    private readonly Color underlineError = AppTheme.Red;
    private bool hasErrorState;

    public MaterialTextBox()
    {
        BorderStyle = BorderStyle.None;
        BackColor = AppTheme.Panel;
        ForeColor = AppTheme.TextDark;
        Font = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Body(FontStyle.Regular));
        Height = 36;
        MinimumSize = new Size(0, 36);
        Margin = AppTheme.Pad(2, 4, 2, 6);
        PlaceholderText = "Escribe aquí...";
    }

    public bool HasErrorState
    {
        get => hasErrorState;
        set
        {
            hasErrorState = value;
            DrawUnderline();
        }
    }

    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        if (!Multiline && Height < 36) Height = 36;
        DrawUnderline();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        DrawUnderline();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        DrawUnderline();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        DrawUnderline();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        DrawUnderline();
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);

        const int WM_PAINT = 0x000F;
        const int WM_NCPAINT = 0x0085;
        const int WM_SETFOCUS = 0x0007;
        const int WM_KILLFOCUS = 0x0008;
        const int WM_SIZE = 0x0005;

        if (m.Msg == WM_PAINT || m.Msg == WM_NCPAINT || m.Msg == WM_SETFOCUS || m.Msg == WM_KILLFOCUS || m.Msg == WM_SIZE)
            DrawUnderline();
    }

    private void DrawUnderline()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0 || IsDisposed) return;

        try
        {
            using Graphics g = CreateGraphics();
            int y = Height - 2;
            Color line = hasErrorState ? underlineError : Focused ? underlineFocus : underlineNormal;
            int thickness = Focused || hasErrorState ? 2 : 1;

            using var clearPen = new Pen(BackColor, 3);
            g.DrawLine(clearPen, 0, y, Width, y);

            using var pen = new Pen(line, thickness);
            g.DrawLine(pen, 0, y, Width, y);
        }
        catch
        {
            // El input sigue funcionando aunque Windows esté repintando el control.
        }
    }
}

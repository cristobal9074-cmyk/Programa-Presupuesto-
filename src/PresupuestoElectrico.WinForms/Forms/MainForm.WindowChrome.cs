using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void SaveCurrentUiStateSafe()
    {
        try
        {
            if (currentPage == "Cubicacion")
            {
                // Hist.: al cambiar de pestaña no se recalcula toda la cubicación visible.
                // EndEdit dispara CellEndEdit y guarda sólo la fila realmente editada.
                // Hist.: si el usuario está escribiendo en una celda AHORA MISMO,
                // no cortar su edición: el modelo virtual ya tiene los valores confirmados
                // y la celda en curso se guardará al salir con Enter/Tab.
                bool activelyTyping = gridFixed != null && !gridFixed.IsDisposed &&
                    gridFixed.IsCurrentCellInEditMode && gridFixed.ContainsFocus;
                if (!activelyTyping)
                    EndCubicacionGridEdits();
                SaveQtyHeaderValues();
            }
            else if (currentPage == "Itemizado")
            {
                // Evita reescribir todo el itemizado y marcar dirty sólo por navegar.
                if (gridItemizado != null && !gridItemizado.IsDisposed && gridItemizado.IsCurrentCellInEditMode)
                    gridItemizado.EndEdit();
            }
            else if (currentPage == "Buscador")
            {
                FlushPendingMaterialGridSearch();
                SaveMaterialesFromGrid();
            }
            else if (currentPage == "Calculadora")
            {
                SaveCalculadoraFromGrid();
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Guardado preventivo de pantalla", showUser: false);
        }
    }



    private void BeginSmoothUpdate(Control control)
    {
        if (control == null || control.IsDisposed) return;
        control.SuspendLayout();
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
    }

    private void EndSmoothUpdate(Control control)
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

    private void EnableDoubleBuffer(Control control)
    {
        try
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(control, true, null);
        }
        catch
        {
            // Si Windows Forms no permite activar DoubleBuffered por reflexión, la app sigue funcionando normal.
        }
    }

    private const int WM_SETREDRAW = 0x000B;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int WM_NCHITTEST = 0x0084;
    private const int HTCAPTION = 0x0002;
    private const int HTLEFT = 10;
    private const int HTRIGHT = 11;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int HTBOTTOM = 15;
    private const int HTBOTTOMLEFT = 16;
    private const int HTBOTTOMRIGHT = 17;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int WM_GETMINMAXINFO = 0x0024;

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public Point ptReserved;
        public Point ptMaxSize;
        public Point ptMaxPosition;
        public Point ptMinTrackSize;
        public Point ptMaxTrackSize;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ReleaseCapture();

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyNativeRoundedCorners();
    }

    protected override void WndProc(ref Message m)
    {
        // Hist.: con FormBorderStyle.None, al maximizar Windows cubría la barra de tareas y
        // dejaba la barra de estado inferior oculta tras ella. Limitar el tamaño maximizado al
        // área de trabajo del monitor (sin taskbar) la mantiene siempre visible.
        if (m.Msg == WM_GETMINMAXINFO)
        {
            base.WndProc(ref m);
            ConstrainMaximizedSizeToWorkingArea(m.LParam);
            return;
        }

        base.WndProc(ref m);

        if (m.Msg != WM_NCHITTEST || WindowState == FormWindowState.Maximized)
            return;

        const int resizeBorder = 8;
        long lParam = m.LParam.ToInt64();
        int x = (short)(lParam & 0xFFFF);
        int y = (short)((lParam >> 16) & 0xFFFF);
        Point point = PointToClient(new Point(x, y));

        bool left = point.X <= resizeBorder;
        bool right = point.X >= ClientSize.Width - resizeBorder;
        bool top = point.Y <= resizeBorder;
        bool bottom = point.Y >= ClientSize.Height - resizeBorder;

        if (left && top) m.Result = (IntPtr)HTTOPLEFT;
        else if (right && top) m.Result = (IntPtr)HTTOPRIGHT;
        else if (left && bottom) m.Result = (IntPtr)HTBOTTOMLEFT;
        else if (right && bottom) m.Result = (IntPtr)HTBOTTOMRIGHT;
        else if (left) m.Result = (IntPtr)HTLEFT;
        else if (right) m.Result = (IntPtr)HTRIGHT;
        else if (top) m.Result = (IntPtr)HTTOP;
        else if (bottom) m.Result = (IntPtr)HTBOTTOM;
    }

    // Hist.: respuesta a WM_GETMINMAXINFO. Limita el tamaño/posición de la ventana maximizada
    // al área de trabajo del monitor actual (excluye la barra de tareas), de forma segura en
    // configuraciones multi-monitor. Evita que la barra de estado inferior quede tapada.
    private void ConstrainMaximizedSizeToWorkingArea(IntPtr lParam)
    {
        try
        {
            Screen screen = Screen.FromHandle(Handle);
            Rectangle workingArea = screen.WorkingArea;
            Rectangle bounds = screen.Bounds;

            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMaxPosition = new Point(workingArea.Left - bounds.Left, workingArea.Top - bounds.Top);
            mmi.ptMaxSize = new Point(workingArea.Width, workingArea.Height);
            mmi.ptMaxTrackSize = new Point(workingArea.Width, workingArea.Height);
            Marshal.StructureToPtr(mmi, lParam, true);
        }
        catch
        {
            // Si falla, WinForms usa su comportamiento por defecto.
        }
    }





}

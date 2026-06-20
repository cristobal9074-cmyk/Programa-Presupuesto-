using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class WindowChromeService
{
    private const int WM_SETREDRAW = 0x000B;
    private const int WM_NCHITTEST = 0x0084;
    private const int WM_SYSCOMMAND = 0x0112;
    private const int SC_MAXIMIZE = 0xF030;
    private const int SC_RESTORE = 0xF120;
    private const int SC_MINIMIZE = 0xF020;
    private const int HTCAPTION = 0x0002;
    private const int HTMINBUTTON = 8;
    private const int HTMAXBUTTON = 9;
    private const int HTCLOSE = 20;
    private const int HTLEFT = 10;
    private const int HTRIGHT = 11;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int HTBOTTOM = 15;
    private const int HTBOTTOMLEFT = 16;
    private const int HTBOTTOMRIGHT = 17;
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

    private readonly IProjectLifecycleShell _shell;

    internal WindowChromeService(IProjectLifecycleShell shell) => _shell = shell;

    internal void SaveCurrentUiStateSafe()
    {
        try
        {
            if (_shell.ShellState.CurrentPage == "Cubicacion")
            {
                var gridFixed = _shell.ShellNavigation.CubicacionPage.GridFixed;
                bool activelyTyping = gridFixed != null && !gridFixed.IsDisposed &&
                    gridFixed.IsCurrentCellInEditMode && gridFixed.ContainsFocus;
                if (!activelyTyping)
                    _shell.ShellNavigation.CubicacionPage.EndCubicacionGridEdits();
                _shell.ShellNavigation.CubicacionPage.SaveQtyHeaderValues();
            }
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Guardado preventivo de pantalla", showUser: false);
        }
    }

    internal void BeginSmoothUpdate(Control control)
    {
        if (control == null || control.IsDisposed) return;
        control.SuspendLayout();
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
    }

    internal void EndSmoothUpdate(Control control)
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

    internal void EnableDoubleBuffer(Control control)
    {
        try
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(control, true, null);
        }
        catch
        {
        }
    }

    internal CreateParams AugmentCreateParams(CreateParams cp)
    {
        cp.Style |= 0x00010000;
        cp.Style |= 0x00020000;
        return cp;
    }

    internal void OnHandleCreated() => _shell.ShellLayout.ApplyNativeRoundedCorners();

    internal delegate void WndProcBaseHandler(ref Message m);

    internal void ProcessWndProc(ref Message m, WndProcBaseHandler baseWndProc)
    {
        if (m.Msg == WM_GETMINMAXINFO)
        {
            baseWndProc(ref m);
            ConstrainMaximizedSizeToWorkingArea(m.LParam);
            return;
        }

        var titleBar = _shell.ShellLayout.AppTitleBar;
        if (m.Msg == WM_NCHITTEST && titleBar != null && titleBar.Visible)
        {
            int lp32 = m.LParam.ToInt32();
            int sx = (short)(lp32 & 0xFFFF);
            int sy = (short)((lp32 >> 16) & 0xFFFF);
            var pt = titleBar.PointToClient(new Point(sx, sy));
            if (pt.Y >= 0 && pt.Y < titleBar.Height)
            {
                int fr = titleBar.Width - pt.X;
                if (fr >= 0 && fr < 48) { m.Result = (IntPtr)HTCLOSE; return; }
                if (fr >= 48 && fr < 96) { m.Result = (IntPtr)HTMAXBUTTON; return; }
                if (fr >= 96 && fr < 144) { m.Result = (IntPtr)HTMINBUTTON; return; }
            }
        }

        if (m.Msg == WM_SYSCOMMAND)
        {
            int sc = m.WParam.ToInt32() & 0xFFF0;
            if (sc == SC_MAXIMIZE || sc == SC_RESTORE) { _shell.ShellLayout.ToggleCustomWindowState(); return; }
            if (sc == SC_MINIMIZE) { _shell.ShellForm.WindowState = FormWindowState.Minimized; return; }
        }

        baseWndProc(ref m);

        if (m.Msg != WM_NCHITTEST || _shell.ShellForm.WindowState == FormWindowState.Maximized)
            return;

        const int resizeBorder = 8;
        long lParam = m.LParam.ToInt64();
        int x = (short)(lParam & 0xFFFF);
        int y = (short)((lParam >> 16) & 0xFFFF);
        Point point = _shell.ShellForm.PointToClient(new Point(x, y));

        bool left = point.X <= resizeBorder;
        bool right = point.X >= _shell.ShellLayout.ClientSize.Width - resizeBorder;
        bool top = point.Y <= resizeBorder;
        bool bottom = point.Y >= _shell.ShellLayout.ClientSize.Height - resizeBorder;

        if (left && top) m.Result = (IntPtr)HTTOPLEFT;
        else if (right && top) m.Result = (IntPtr)HTTOPRIGHT;
        else if (left && bottom) m.Result = (IntPtr)HTBOTTOMLEFT;
        else if (right && bottom) m.Result = (IntPtr)HTBOTTOMRIGHT;
        else if (left) m.Result = (IntPtr)HTLEFT;
        else if (right) m.Result = (IntPtr)HTRIGHT;
        else if (top) m.Result = (IntPtr)HTTOP;
        else if (bottom) m.Result = (IntPtr)HTBOTTOM;
    }

    private void ConstrainMaximizedSizeToWorkingArea(IntPtr lParam)
    {
        try
        {
            Screen screen = Screen.FromHandle(_shell.ShellForm.Handle);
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
        }
    }
}

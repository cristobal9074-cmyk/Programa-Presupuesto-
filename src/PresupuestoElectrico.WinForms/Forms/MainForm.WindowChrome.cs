using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private WindowChromeService? windowChrome;

    private WindowChromeService WindowChrome => windowChrome ??= new WindowChromeService(this);

    private void InitializeWindowChrome() => _ = WindowChrome;

    private void SaveCurrentUiStateSafe() => WindowChrome.SaveCurrentUiStateSafe();

    private void BeginSmoothUpdate(Control control) => WindowChrome.BeginSmoothUpdate(control);

    private void EndSmoothUpdate(Control control) => WindowChrome.EndSmoothUpdate(control);

    private void EnableDoubleBuffer(Control control) => WindowChrome.EnableDoubleBuffer(control);

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            return WindowChrome.AugmentCreateParams(cp);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowChrome.OnHandleCreated();
    }

    protected override void WndProc(ref Message m)
    {
        WindowChrome.ProcessWndProc(ref m, BaseWndProc);
    }

    private void BaseWndProc(ref Message msg) => base.WndProc(ref msg);
}

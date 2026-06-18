using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private enum ToastKind
    {
        Info,
        Success,
        Warning,
        Error
    }

    private void ShowToast(string title, string message = "", ToastKind kind = ToastKind.Info, int visibleMilliseconds = 4200)
    {
        if (toastHost == null) return;
        var hostKind = kind switch
        {
            ToastKind.Success => AppToastHostKind.Success,
            ToastKind.Warning => AppToastHostKind.Warning,
            ToastKind.Error => AppToastHostKind.Error,
            _ => AppToastHostKind.Info
        };
        toastHost.Show(title, message, hostKind, visibleMilliseconds);
    }

    private void CloseAllToasts() => toastHost?.CloseAll();
}

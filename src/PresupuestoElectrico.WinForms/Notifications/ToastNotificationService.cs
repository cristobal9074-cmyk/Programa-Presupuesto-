using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class ToastNotificationService : INotificationService
{
    private readonly Control _parent;

    public ToastNotificationService(Control parent)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
    }

    public void ShowSuccess(string title, string message)
    {
        _parent.BeginInvoke(() => ShowToastInternal("Correcto", title, message));
    }

    public void ShowWarning(string title, string message)
    {
        _parent.BeginInvoke(() => ShowToastInternal("Advertencia", title, message));
    }

    public void ShowError(string title, string message)
    {
        _parent.BeginInvoke(() => ShowToastInternal("Error", title, message));
    }

    public void ShowInfo(string title, string message)
    {
        _parent.BeginInvoke(() => ShowToastInternal("Información", title, message));
    }

    private void ShowToastInternal(string severity, string title, string message)
    {
        if (_parent.IsDisposed) return;
        _parent.BringToFront();
    }
}

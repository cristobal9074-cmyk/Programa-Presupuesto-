using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public enum AppToastKind { Info, Success, Warning, Error }

/// <summary>
/// Sistema de notificaciones no bloqueantes (toast).
/// La UI registra un handler con Register(); el resto de la app llama Show() sin saber
/// nada de WinForms. Si no hay handler registrado, el mensaje se descarta silenciosamente
/// (nunca bloquea el hilo ni tira una excepción).
/// </summary>
public static class AppToast
{
    private static Action<string, AppToastKind>? _handler;

    /// <summary>Registra el handler que la UI usará para mostrar el toast.</summary>
    public static void Register(Action<string, AppToastKind> handler) => _handler = handler;

    public static void Show(string message, AppToastKind kind = AppToastKind.Info)
        => _handler?.Invoke(message, kind);

    public static void ShowInfo(string message)    => Show(message, AppToastKind.Info);
    public static void ShowSuccess(string message) => Show(message, AppToastKind.Success);
    public static void ShowWarning(string message) => Show(message, AppToastKind.Warning);
    public static void ShowError(string message)   => Show(message, AppToastKind.Error);
}

/// <summary>
/// Panel de toast que vive en la esquina inferior derecha del workspace.
/// Se muestra por 3.5 s y luego desaparece. Si llegan varios mensajes seguidos
/// se reemplaza el anterior sin apilar.
/// </summary>
public sealed class AppToastPanel : Panel
{
    private readonly Label _lbl;
    private readonly System.Windows.Forms.Timer _timer;
    private static (Color bg, Color fg, string prefix) ResolveStyle(AppToastKind kind) => kind switch
    {
        AppToastKind.Info => (AppTheme.State.Info.Background, AppTheme.State.Info.Foreground, "ℹ"),
        AppToastKind.Success => (AppTheme.State.Success.Background, AppTheme.State.Success.Foreground, "✓"),
        AppToastKind.Warning => (AppTheme.State.Warning.Background, AppTheme.State.Warning.Foreground, "⚠"),
        AppToastKind.Error => (AppTheme.State.Error.Background, AppTheme.State.Error.Foreground, "✕"),
        _ => (AppTheme.Navy, AppTheme.OnPrimary, "•"),
    };

    public AppToastPanel()
    {
        _lbl = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0),
            Font = AppTheme.Fonts.Body(FontStyle.Regular),
            BackColor = Color.Transparent
        };
        _timer = new System.Windows.Forms.Timer { Interval = 3500 };
        _timer.Tick += (_, _) => Hide();

        Height = 44;
        Width = 420;
        Visible = false;
        Controls.Add(_lbl);
        ResizeRedraw = true;
    }

    public void Display(string message, AppToastKind kind)
    {
        _timer.Stop();
        var (bg, fg, prefix) = ResolveStyle(kind);
        BackColor = bg;
        _lbl.ForeColor = fg;
        _lbl.Text = $"{prefix}  {message}";
        if (Parent != null)
        {
            Location = new Point(
                Parent.ClientSize.Width - Width - 16,
                Parent.ClientSize.Height - Height - 16);
        }
        BringToFront();
        Show();
        _timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(AppTheme.WithAlpha(AppTheme.OnPrimary, 60));
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}

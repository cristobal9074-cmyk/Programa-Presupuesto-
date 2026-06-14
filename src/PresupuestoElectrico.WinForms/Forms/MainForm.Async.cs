using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private int busyOperationDepth = 0;
    private int materialGridSearchRequestId = 0;

    private IDisposable BeginBusyOperation(string message)
    {
        busyOperationDepth++;
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            if (status != null && !status.IsDisposed)
                status.Text = message;
            SetActionControlsEnabled(false);
        }
        catch
        {
            // El indicador de carga no debe impedir la operación principal.
        }

        return new BusyOperationScope(this);
    }

    private void EndBusyOperation()
    {
        busyOperationDepth = Math.Max(0, busyOperationDepth - 1);
        if (busyOperationDepth > 0) return;

        try
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
            SetActionControlsEnabled(true);
            UpdateSidebarFooterStatus();
        }
        catch
        {
            // La restauración visual no debe lanzar errores secundarios.
        }
    }

    private void SetActionControlsEnabled(bool enabled)
    {
        if (workspace != null && !workspace.IsDisposed)
            workspace.Enabled = enabled;
    }

    private async Task RunBackgroundAsync(string context, Action action, bool showProgressDialog = false)
    {
        using var progress = showProgressDialog ? new BackgroundProgressScope(this, context) : null;
        ErrorReporter.Info(context, "Inicio de operación en segundo plano");
        await Task.Run(() =>
        {
            action();
            ErrorReporter.Info(context, "Operación en segundo plano finalizada");
        });
    }

    private async Task<T> RunBackgroundAsync<T>(string context, Func<T> action, bool showProgressDialog = false)
    {
        using var progress = showProgressDialog ? new BackgroundProgressScope(this, context) : null;
        ErrorReporter.Info(context, "Inicio de operación en segundo plano");
        return await Task.Run(() =>
        {
            T result = action();
            ErrorReporter.Info(context, "Operación en segundo plano finalizada");
            return result;
        });
    }

    private sealed class BusyOperationScope : IDisposable
    {
        private MainForm? owner;

        public BusyOperationScope(MainForm owner)
        {
            this.owner = owner;
        }

        public void Dispose()
        {
            owner?.EndBusyOperation();
            owner = null;
        }
    }

    private sealed class BackgroundProgressScope : IDisposable
    {
        private Form? dialog;

        public BackgroundProgressScope(Form owner, string context)
        {
            try
            {
                dialog = new Form
                {
                    Text = context,
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MinimizeBox = false,
                    MaximizeBox = false,
                    ShowInTaskbar = false,
                    Size = new Size(390, 132),
                    BackColor = Color.White,
                    TopMost = false
                };

                var label = new Label
                {
                    Dock = DockStyle.Top,
                    Height = 48,
                    Text = $"{context}\nLa operación se ejecuta en segundo plano.",
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = AppTheme.Pad(AppTheme.SpaceMD, AppTheme.SpaceSM),
                    ForeColor = AppTheme.TextDark,
                    Font = AppTheme.Fonts.Body()
                };

                var bar = new ProgressBar
                {
                    Dock = DockStyle.Top,
                    Height = 18,
                    Style = ProgressBarStyle.Marquee,
                    MarqueeAnimationSpeed = 28,
                    Margin = AppTheme.InsetMd
                };

                var hint = new Label
                {
                    Dock = DockStyle.Fill,
                    Text = "Puedes esperar sin que la interfaz quede congelada.",
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = AppTheme.Pad(AppTheme.SpaceMD, 0, AppTheme.SpaceMD, AppTheme.SpaceSM),
                    ForeColor = AppTheme.Muted,
                    Font = AppTheme.Fonts.BodySmall()
                };

                dialog.Controls.Add(hint);
                dialog.Controls.Add(bar);
                dialog.Controls.Add(label);
                dialog.Show(owner);
                dialog.Refresh();
            }
            catch
            {
                dialog = null;
            }
        }

        public void Dispose()
        {
            try
            {
                if (dialog != null && !dialog.IsDisposed)
                {
                    dialog.Close();
                    dialog.Dispose();
                }
            }
            catch
            {
                // El cierre del progreso no debe ocultar errores de exportación.
            }
            finally
            {
                dialog = null;
            }
        }
    }
}

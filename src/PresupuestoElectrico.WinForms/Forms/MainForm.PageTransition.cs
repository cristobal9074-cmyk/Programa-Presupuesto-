using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private Bitmap? CaptureWorkspaceTransitionSnapshot()
    {
        try
        {
            if (workspace == null || workspace.IsDisposed || !workspace.IsHandleCreated) return null;
            if (workspace.Width < 8 || workspace.Height < 8) return null;

            var bitmap = new Bitmap(workspace.Width, workspace.Height);
            workspace.DrawToBitmap(bitmap, new Rectangle(Point.Empty, workspace.Size));
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private void StartWorkspacePageFadeTransition(Bitmap? previousSnapshot)
    {
        if (workspace == null || workspace.IsDisposed || !workspace.IsHandleCreated)
        {
            previousSnapshot?.Dispose();
            return;
        }

        try
        {
            var overlay = new PageTransitionOverlay(previousSnapshot, 120)
            {
                Name = "pageFadeTransitionOverlay"
            };

            overlay.FadeCompleted += (_, _) =>
            {
                try
                {
                    if (!overlay.IsDisposed)
                    {
                        workspace.Controls.Remove(overlay);
                        overlay.Dispose();
                    }
                }
                catch
                {
                    // La transición nunca debe bloquear la navegación.
                }
            };

            workspace.Controls.Add(overlay);
            overlay.BringToFront();
        }
        catch
        {
            previousSnapshot?.Dispose();
        }
    }
}

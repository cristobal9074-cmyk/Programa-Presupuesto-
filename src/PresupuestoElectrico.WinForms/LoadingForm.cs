using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Ventana de carga animada con barra de progreso.
/// Mostrar con ShowLoading(), actualizar con Report(), cerrar con CloseLoading().
/// </summary>
public sealed class LoadingForm : Form
{
    // ── Controles ──────────────────────────────────────────────────────────
    private readonly Label _lblProject   = new();
    private readonly Label _lblStep      = new();
    private readonly Label _lblPct       = new();
    private readonly Panel _track        = new();   // contenedor barra
    private readonly Panel _fill         = new();   // relleno animado
    private readonly System.Windows.Forms.Timer _smoothTimer  = new();   // suavizado de barra

    // ── Estado ─────────────────────────────────────────────────────────────
    private float _targetPct   = 0f;   // porcentaje pedido (0-100)
    private float _currentPct  = 0f;   // porcentaje actualmente dibujado
    private const int TrackW   = 420;
    private const int TrackH   = 5;

    // ── Constructor ────────────────────────────────────────────────────────
    public LoadingForm(string projectFileName)
    {
        // Ventana
        FormBorderStyle  = FormBorderStyle.None;
        StartPosition    = FormStartPosition.CenterParent;
        Size             = new Size(500, 240);
        BackColor        = AppTheme.Navy;
        ShowInTaskbar    = false;
        TopMost          = false;

        // Hist. FIX ACCESSVIOLATION:
        // No se llama a dwmapi.dll desde el constructor para evitar errores nativos
        // System.AccessViolationException en algunos equipos.

        BuildLayout(projectFileName);
        BuildSmoothTimer();
    }

    // ── Layout ─────────────────────────────────────────────────────────────
    private void BuildLayout(string projectFileName)
    {
        int cx = Width / 2;

        // Logo vectorial de la app
        int logoSize = 52;
        var logoPanel = AppLogo.BuildPanel(logoSize, BackColor);
        logoPanel.Location = new Point(cx - logoSize / 2, 24);
        logoPanel.Size = new Size(logoSize, logoSize);
        Controls.Add(logoPanel);

        // Nombre de archivo
        _lblProject.Text      = TruncateName(projectFileName, 44);
        _lblProject.Font      = AppTheme.Fonts.Subtitle(FontStyle.Bold);
        _lblProject.ForeColor = AppTheme.OnPrimary;
        _lblProject.AutoSize  = false;
        _lblProject.Size      = new Size(460, 22);
        _lblProject.TextAlign = ContentAlignment.MiddleCenter;
        _lblProject.Location  = new Point(cx - 230, 96);
        Controls.Add(_lblProject);

        // Línea separadora sutil
        var sep = new Panel
        {
            BackColor = AppTheme.WithAlpha(AppTheme.OnPrimary, 40),
            Size      = new Size(TrackW, 1),
            Location  = new Point(cx - TrackW / 2, 124),
        };
        Controls.Add(sep);

        // Track de la barra de progreso
        _track.BackColor = AppTheme.WithAlpha(AppTheme.OnPrimary, 30);
        _track.Size      = new Size(TrackW, TrackH);
        _track.Location  = new Point(cx - TrackW / 2, 134);
        Controls.Add(_track);

        // Relleno de la barra (empieza en 0 ancho)
        _fill.BackColor = AppTheme.SidebarAccent;
        _fill.Size      = new Size(0, TrackH);
        _fill.Location  = new Point(0, 0);
        _track.Controls.Add(_fill);

        // Porcentaje
        _lblPct.Text      = "0 %";
        _lblPct.Font      = AppTheme.Fonts.Caption();
        _lblPct.ForeColor = AppTheme.WithAlpha(AppTheme.OnPrimary, 120);
        _lblPct.AutoSize  = false;
        _lblPct.Size      = new Size(60, 18);
        _lblPct.TextAlign = ContentAlignment.MiddleRight;
        _lblPct.Location  = new Point(cx + TrackW / 2 - 60, 144);
        Controls.Add(_lblPct);

        // Paso actual
        _lblStep.Text      = "Iniciando…";
        _lblStep.Font      = AppTheme.Fonts.Body();
        _lblStep.ForeColor = AppTheme.Surfaces.KpiOnPrimaryMuted;
        _lblStep.AutoSize  = false;
        _lblStep.Size      = new Size(460, 20);
        _lblStep.TextAlign = ContentAlignment.MiddleCenter;
        _lblStep.Location  = new Point(cx - 230, 168);
        Controls.Add(_lblStep);

        // Versión / marca de agua
        var lblVer = new Label
        {
            Text      = "PresupuestoElectricoPRO",
            Font      = AppTheme.Fonts.Micro(),
            ForeColor = AppTheme.WithAlpha(AppTheme.Surfaces.KpiOnPrimaryMuted, 60),
            AutoSize  = false,
            Size      = new Size(460, 16),
            TextAlign = ContentAlignment.MiddleCenter,
            Location  = new Point(cx - 230, 208),
        };
        Controls.Add(lblVer);

        // Arrastrar ventana con click
        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, 0xA1 /*WM_NCLBUTTONDOWN*/, new IntPtr(0x2) /*HTCAPTION*/, IntPtr.Zero);
            }
        };
    }

    private void BuildSmoothTimer()
    {
        _smoothTimer.Interval = 16; // ~60 fps
        _smoothTimer.Tick += (_, _) =>
        {
            if (Math.Abs(_currentPct - _targetPct) < 0.3f)
            {
                _currentPct = _targetPct;
                _smoothTimer.Stop();
            }
            else
            {
                // Ease-out: avanza 18 % de la distancia restante
                _currentPct += (_targetPct - _currentPct) * 0.18f;
            }

            int fillW = (int)(_currentPct / 100f * TrackW);
            _fill.Width   = Math.Max(0, Math.Min(fillW, TrackW));
            _lblPct.Text  = $"{(int)_currentPct} %";
        };
    }

    // ── API pública ────────────────────────────────────────────────────────

    /// <summary>Actualiza el paso y el porcentaje mostrado (thread-safe).</summary>
    public void Report(float pct, string step)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { Invoke((Action)(() => Report(pct, step))); } catch (Exception ex) { AppLog.Warning("LoadingForm", "Report/Invoke", ex); }
            return;
        }

        _targetPct    = Math.Max(0, Math.Min(pct, 100));
        _lblStep.Text = step;
        _lblStep.Update();
        if (!_smoothTimer.Enabled) _smoothTimer.Start();
    }

    // ── Ayudas ─────────────────────────────────────────────────────────────
    private static string TruncateName(string name, int maxChars)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Proyecto";
        return name.Length <= maxChars ? name : "…" + name[^(maxChars - 1)..];
    }

    // ── Win32 para arrastre y esquinas ─────────────────────────────────────
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _smoothTimer.Stop();
            _smoothTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class AppTitleBar : UserControl
{
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 2;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    public event EventHandler? CloseClicked;
    public event EventHandler? MinimizeClicked;
    public event EventHandler? MaximizeRestoreClicked;
    public event EventHandler? NotificationsClicked;

    private Label? lblMaximize;
    private Label? lblProjectLabel;
    private Label? lblAlerts;

    public Control? LogoControl { get; set; }

    public string ProjectText
    {
        set
        {
            if (lblProjectLabel != null)
                lblProjectLabel.Text = value ?? "";
        }
    }

    public AppTitleBar()
    {
        BuildContent();
    }

    private void BuildContent()
    {
        SuspendLayout();
        BackColor = AppTheme.SidebarDark;
        Height = AppTheme.Metrics.TitleBarHeight;

        var controls = new Panel
        {
            Dock = DockStyle.Right,
            Width = 226,
            BackColor = AppTheme.SidebarDark
        };

        lblAlerts = TitleBarButton("Alertas", "Centro de notificaciones");
        lblAlerts.Width = 76;
        lblAlerts.Click += (_, _) => NotificationsClicked?.Invoke(this, EventArgs.Empty);

        var btnClose = TitleBarButton("\uE8BB", "Cerrar");
        btnClose.MouseEnter += (_, _) => btnClose.BackColor = Color.FromArgb(232, 17, 35);
        btnClose.MouseLeave += (_, _) => btnClose.BackColor = AppTheme.SidebarDark;
        btnClose.Click += (_, _) => CloseClicked?.Invoke(this, EventArgs.Empty);

        lblMaximize = TitleBarButton("\uE922", "Maximizar / restaurar");
        lblMaximize.Click += (_, _) => MaximizeRestoreClicked?.Invoke(this, EventArgs.Empty);

        var btnMinimize = TitleBarButton("\uE921", "Minimizar");
        btnMinimize.Click += (_, _) => MinimizeClicked?.Invoke(this, EventArgs.Empty);

        controls.Controls.Add(btnClose);
        controls.Controls.Add(lblMaximize);
        controls.Controls.Add(btnMinimize);
        controls.Controls.Add(lblAlerts);

        var titleArea = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SidebarDark
        };

        var appName = new Label
        {
            Dock = DockStyle.Left,
            Width = 232,
            Text = "Presupuesto El\u00E9ctrico PRO",
            ForeColor = Color.White,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.SidebarDark
        };

        lblProjectLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "",
            ForeColor = AppTheme.SidebarText,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.SidebarDark,
            Padding = AppTheme.Pad(10, 0, 0, 0)
        };

        titleArea.Controls.Add(lblProjectLabel);
        titleArea.Controls.Add(appName);

        AttachDrag(titleArea);
        AttachDrag(appName);

        Controls.Add(titleArea);
        Controls.Add(controls);

        Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(40, AppTheme.SidebarAccent));
            e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        };

        ResumeLayout(true);
    }

    public void UpdateWindowState(bool isMaximized)
    {
        if (lblMaximize != null)
            lblMaximize.Text = isMaximized ? "\uE923" : "\uE922";
    }

    public void UpdateChromeVisibility(bool visible, int height)
    {
        Visible = visible;
        Height = height;
    }

    public void UpdateAlertsBadge(int count)
    {
        if (lblAlerts != null && !lblAlerts.IsDisposed)
        {
            lblAlerts.Text = count == 0 ? "Alertas" : $"Alertas {count}";
            lblAlerts.ForeColor = count == 0 ? AppTheme.SidebarText : Color.White;
            lblAlerts.BackColor = count == 0 ? AppTheme.SidebarDark : AppTheme.SidebarHover;
        }
    }

    private Label TitleBarButton(string glyph, string accessibleName)
    {
        var btn = new Label
        {
            Dock = DockStyle.Right,
            Width = 48,
            Text = glyph,
            ForeColor = Color.White,
            Font = glyph.Length > 2 ? AppTheme.Fonts.Table(FontStyle.Bold) : AppTheme.Fonts.Icon(10.5F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = AppTheme.SidebarDark,
            Cursor = Cursors.Hand,
            AccessibleName = accessibleName
        };

        btn.MouseEnter += (_, _) =>
        {
            if (accessibleName != "Cerrar")
                btn.BackColor = AppTheme.SidebarHover;
        };
        btn.MouseLeave += (_, _) =>
        {
            if (accessibleName != "Cerrar")
                btn.BackColor = AppTheme.SidebarDark;
        };

        return btn;
    }

    private void AttachDrag(Control control)
    {
        control.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || !Visible) return;
            ReleaseCapture();
            SendMessage(Parent?.Handle ?? Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        };

        control.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                MaximizeRestoreClicked?.Invoke(this, EventArgs.Empty);
        };
    }

    private void AttachChildDragRecursive(Control parent)
    {
        AttachDrag(parent);
        foreach (Control child in parent.Controls)
            AttachChildDragRecursive(child);
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        AttachChildDragRecursive(e.Control);
    }
}

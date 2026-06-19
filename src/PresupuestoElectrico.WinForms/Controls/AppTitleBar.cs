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
            Width = 120,
            BackColor = AppTheme.SidebarDark
        };

        var btnClose = TitleBarButton("\uE8BB", "Cerrar");
        btnClose.MouseEnter += (_, _) => btnClose.BackColor = AppTheme.Surfaces.TitleBarClose;
        btnClose.MouseLeave += (_, _) => btnClose.BackColor = AppTheme.SidebarDark;
        btnClose.Click += (_, _) => CloseClicked?.Invoke(this, EventArgs.Empty);

        lblMaximize = TitleBarButton("\uE922", "Maximizar / restaurar");
        lblMaximize.Click += (_, _) => MaximizeRestoreClicked?.Invoke(this, EventArgs.Empty);

        var btnMinimize = TitleBarButton("\uE921", "Minimizar");
        btnMinimize.Click += (_, _) => MinimizeClicked?.Invoke(this, EventArgs.Empty);

        controls.Controls.Add(btnClose);
        controls.Controls.Add(lblMaximize);
        controls.Controls.Add(btnMinimize);

        var titleArea = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SidebarDark
        };

        lblProjectLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "",
            ForeColor = AppTheme.SidebarText,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.SidebarDark,
            Padding = AppTheme.Pad(12, 0, 0, 0),
            AutoEllipsis = true
        };

        titleArea.Controls.Add(lblProjectLabel);

        AttachDrag(titleArea);
        AttachDrag(lblProjectLabel);

        Controls.Add(titleArea);
        Controls.Add(controls);

        Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Surfaces.TitleBarDivider);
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
    }

    private Label TitleBarButton(string glyph, string accessibleName)
    {
        var btn = new Label
        {
            Dock = DockStyle.Right,
            Width = AppTheme.Metrics.TitleBarButtonWidth,
            Text = glyph,
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Icon(10F, FontStyle.Regular),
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

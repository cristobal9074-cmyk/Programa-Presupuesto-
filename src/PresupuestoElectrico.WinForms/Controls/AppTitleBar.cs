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
    public event EventHandler? SaveClicked;
    public event EventHandler? UndoClicked;
    public event EventHandler? RedoClicked;
    public event EventHandler? ExportClicked;
    public event EventHandler? MoreClicked;

    private Label? lblMaximize;
    private Label? lblProjectLabel;
    private FlowLayoutPanel? _quickActions;
    private Panel? _logoHost;
    private Control? _logoControl;

    public Control? LogoControl
    {
        get => _logoControl;
        set
        {
            _logoControl = value;
            ApplyLogoControl();
        }
    }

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

        var titleArea = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SidebarDark,
            ColumnCount = 4,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        titleArea.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AppTheme.Metrics.SidebarCompactWidth));
        titleArea.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        titleArea.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        titleArea.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var quickActionsHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SidebarDark,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        _quickActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = AppTheme.SidebarDark,
            Margin = Padding.Empty,
            Padding = AppTheme.Pad(0, 2, 0, 2),
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight
        };

        _quickActions.Controls.Add(BuildActionButton("\uE74E", "Guardar", AppTheme.SidebarDark, AppTheme.OnPrimary, 30, () => SaveClicked?.Invoke(this, EventArgs.Empty), "Guardar proyecto (Ctrl+S)", solid: false));
        _quickActions.Controls.Add(BuildActionButton("\uE7A7", "Deshacer", AppTheme.SidebarDark, AppTheme.SidebarText, 30, () => UndoClicked?.Invoke(this, EventArgs.Empty), "Deshacer (Ctrl+Z)"));
        _quickActions.Controls.Add(BuildActionButton("\uE7A6", "Rehacer", AppTheme.SidebarDark, AppTheme.SidebarText, 30, () => RedoClicked?.Invoke(this, EventArgs.Empty), "Rehacer (Ctrl+Y)"));
        _quickActions.Controls.Add(BuildActionButton("\uE74A", "Exportar", AppTheme.SidebarDark, AppTheme.SidebarText, 30, () => ExportClicked?.Invoke(this, EventArgs.Empty), "Exportar (Excel / PDF / Word)"));
        _quickActions.Controls.Add(BuildActionButton("\uE712", "Más", AppTheme.SidebarDark, AppTheme.SidebarText, 30, () => MoreClicked?.Invoke(this, EventArgs.Empty), "Más acciones"));
        quickActionsHost.Controls.Add(_quickActions);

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

        _logoHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SidebarDark,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        ApplyLogoControl();
        AttachDrag(_logoHost);

        var titleHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.SidebarDark,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        titleHost.Controls.Add(lblProjectLabel);
        AttachDrag(titleHost);
        AttachDrag(lblProjectLabel);

        titleArea.Controls.Add(_logoHost, 0, 0);
        titleArea.Controls.Add(titleHost, 1, 0);
        titleArea.Controls.Add(quickActionsHost, 2, 0);

        AttachDrag(titleArea);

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

    private void ApplyLogoControl()
    {
        if (_logoHost == null)
            return;

        _logoHost.Controls.Clear();
        if (_logoControl == null)
            return;

        _logoControl.Dock = DockStyle.Left;
        _logoHost.Controls.Add(_logoControl);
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

    private ModernActionButton BuildActionButton(string glyph, string accessibleName, Color back, Color fore, int width, Action onClick, string tooltip, bool solid = false)
    {
        var button = new ModernActionButton
        {
            Text = string.Empty,
            IconGlyph = glyph,
            IconOnly = true,
            DrawBorder = false,
            Width = width,
            Height = 22,
            MinimumSize = new Size(width, 22),
            CornerRadius = 5,
            Margin = AppTheme.Pad(2, 1, 0, 1),
            Cursor = Cursors.Hand,
            AccessibleName = accessibleName
        };

        button.Configure(
            back,
            fore,
            solid ? back : AppTheme.SidebarDark,
            solid ? AppTheme.Darken(AppTheme.Blue, 0.08F) : AppTheme.SidebarHover,
            solid ? AppTheme.Blue : AppTheme.SidebarHover,
            solid ? AppTheme.Darken(AppTheme.Blue, 0.18F) : AppTheme.SidebarHover,
            ghost: !solid);
        button.Click += (_, _) => onClick();
        return button;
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

    private void AttachChildDragRecursive(Control? parent)
    {
        if (parent == null)
            return;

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

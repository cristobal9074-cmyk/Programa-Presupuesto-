using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
    public event EventHandler? SearchRequested;
    public event EventHandler? ProjectSwitcherRequested;
    public event EventHandler? ReviewClicked;
    public event EventHandler? NotificationsClicked;
    public event EventHandler? SettingsClicked;

    private Label? lblMaximize;
    private Label? lblProjectLabel;
    private Label? lblProjectSubtitle;
    private Label? lblSaveState;
    private Label? lblSaveDot;
    private Control? _logoControl;
    private Panel? _logoHost;
    private SearchBox? _searchBox;
    private readonly ToolTip _tip = new();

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
                lblProjectLabel.Text = string.IsNullOrWhiteSpace(value) ? "Proyecto sin nombre" : value;
        }
    }

    public AppTitleBar()
    {
        BuildContent();
    }

    private void BuildContent()
    {
        SuspendLayout();
        BackColor = AppTheme.Qubi.HeaderTop;
        Height = AppTheme.Metrics.TitleBarHeight;
        MinimumSize = new Size(0, AppTheme.Metrics.TitleBarHeight);

        var controls = new Panel
        {
            Dock = DockStyle.Right,
            Width = 116,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        var btnClose = TitleBarButton("\uE8BB", "Cerrar");
        btnClose.MouseEnter += (_, _) => btnClose.BackColor = AppTheme.Surfaces.TitleBarClose;
        btnClose.MouseLeave += (_, _) => btnClose.BackColor = AppTheme.Qubi.HeaderTop;
        btnClose.Click += (_, _) => CloseClicked?.Invoke(this, EventArgs.Empty);

        lblMaximize = TitleBarButton("\uE922", "Maximizar / restaurar");
        lblMaximize.Click += (_, _) => MaximizeRestoreClicked?.Invoke(this, EventArgs.Empty);

        var btnMinimize = TitleBarButton("\uE921", "Minimizar");
        btnMinimize.Click += (_, _) => MinimizeClicked?.Invoke(this, EventArgs.Empty);

        controls.Controls.Add(btnClose);
        controls.Controls.Add(lblMaximize);
        controls.Controls.Add(btnMinimize);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = new Padding(14, 0, 12, 0),
            ColumnCount = 2,
            RowCount = 1
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var dragSpacer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        var actionHost = BuildActionHost();

        root.Controls.Add(dragSpacer, 0, 0);
        root.Controls.Add(actionHost, 1, 0);

        AttachDrag(root);
        AttachDrag(dragSpacer);

        Controls.Add(root);
        Controls.Add(controls);

        Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.Surfaces.TitleBarDivider);
            e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        };

        ResumeLayout(true);
    }

    private Control BuildBrandHost()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        var logoWrap = new Panel
        {
            Dock = DockStyle.Left,
            Width = 42,
            BackColor = AppTheme.Qubi.HeaderTop
        };
        _logoHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        ApplyLogoControl();
        logoWrap.Controls.Add(_logoHost);

        var textWrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Padding = new Padding(0, 6, 0, 0)
        };

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 14,
            Text = "Presupuesto Eléctrico PRO",
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.Qubi.HeaderTop,
            AutoEllipsis = true
        };

        var subtitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 11,
            Text = "Software profesional de presupuestos",
            ForeColor = AppTheme.Qubi.NavText,
            Font = AppTheme.Fonts.Micro(FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.Qubi.HeaderTop,
            AutoEllipsis = true
        };

        textWrap.Controls.Add(subtitle);
        textWrap.Controls.Add(title);

        host.Controls.Add(textWrap);
        host.Controls.Add(logoWrap);
        return host;
    }

    private Control BuildProjectSwitch()
    {
        var btn = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Cursor = Cursors.Hand
        };

        bool hov = false;
        lblProjectLabel = new Label
        {
            Left = 10,
            Top = 8,
            Width = 185,
            Height = 13,
            Text = "Proyecto",
            ForeColor = AppTheme.Qubi.NavText,
            Font = AppTheme.Fonts.Micro(FontStyle.Regular),
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            UseMnemonic = false
        };
        lblProjectSubtitle = new Label
        {
            Left = 10,
            Top = 21,
            Width = 198,
            Height = 15,
            Text = "Proyecto sin nombre",
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            UseMnemonic = false
        };

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 8, btn.Width - 2, 30);
            using var path = AppTheme.RoundedRect(rect, 8);
            using var fill = new SolidBrush(Color.FromArgb(hov ? 18 : 12, 255, 255, 255));
            using var border = new Pen(Color.FromArgb(hov ? 28 : 18, 255, 255, 255));
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(border, path);

            TextRenderer.DrawText(e.Graphics, "▾",
                AppTheme.Fonts.Body(FontStyle.Bold),
                new Rectangle(btn.Width - 22, 0, 14, btn.Height),
                AppTheme.Qubi.NavText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        btn.MouseEnter += (_, _) => { hov = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };
        btn.Click += (_, _) => ProjectSwitcherRequested?.Invoke(this, EventArgs.Empty);
        lblProjectLabel.Click += (_, _) => ProjectSwitcherRequested?.Invoke(this, EventArgs.Empty);
        lblProjectSubtitle.Click += (_, _) => ProjectSwitcherRequested?.Invoke(this, EventArgs.Empty);

        btn.Controls.Add(lblProjectSubtitle);
        btn.Controls.Add(lblProjectLabel);
        return btn;
    }

    private Control BuildSearchHost()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = Padding.Empty,
            Padding = new Padding(16, 7, 16, 7)
        };

        _searchBox = new SearchBox
        {
            ChromeStyle = true,
            CommandPaletteMode = true,
            PlaceholderText = "Buscar",
            Height = 32,
            MinimumSize = new Size(220, 32),
            MaximumSize = new Size(420, 32),
            BackColor = Color.FromArgb(16, 27, 44)
        };
        _searchBox.SearchRequested += (_, _) => SearchRequested?.Invoke(this, EventArgs.Empty);

        void Relayout()
        {
            if (host.ClientSize.Width <= 0) return;
            int w = Math.Min(_searchBox.MaximumSize.Width, Math.Max(_searchBox.MinimumSize.Width, host.ClientSize.Width - 8));
            _searchBox.Width = w;
            _searchBox.Left = Math.Max(0, (host.ClientSize.Width - w) / 2);
            _searchBox.Top = 0;
        }

        host.Controls.Add(_searchBox);
        host.Resize += (_, _) => Relayout();
        host.HandleCreated += (_, _) => Relayout();
        host.Layout += (_, _) => Relayout();
        return host;
    }

    private Control BuildActionHost()
    {
        var host = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = AppTheme.Qubi.HeaderTop
        };

        host.Controls.Add(BuildAvatarButton());
        host.Controls.Add(BuildReviewButton());
        host.Controls.Add(BuildTopIconBtn("\uE713", "Configuración", () => SettingsClicked?.Invoke(this, EventArgs.Empty)));
        host.Controls.Add(BuildTopIconBtn("\uE7ED", "Notificaciones", () => NotificationsClicked?.Invoke(this, EventArgs.Empty)));
        host.Controls.Add(BuildSaveStatePanel());
        return host;
    }

    private Control BuildSaveStatePanel()
    {
        var panel = new Panel
        {
            Width = 128,
            Height = AppTheme.Metrics.TitleBarHeight,
            BackColor = AppTheme.Qubi.HeaderTop,
            Margin = new Padding(0, 0, 4, 0)
        };

        lblSaveDot = new Label
        {
            Width = 6,
            Height = 6,
            BackColor = AppTheme.Qubi.SaveGreen,
            Text = string.Empty
        };

        lblSaveState = new Label
        {
            AutoSize = true,
            Text = "Guardado",
            ForeColor = AppTheme.Qubi.NavText,
            Font = AppTheme.Fonts.Micro(FontStyle.Regular),
            BackColor = Color.Transparent
        };

        void Relayout()
        {
            int cy = panel.ClientSize.Height / 2;
            lblSaveDot.Location = new Point(6, cy - 3);
            lblSaveState.Location = new Point(16, cy - (lblSaveState.Height / 2));
        }

        panel.Controls.Add(lblSaveDot);
        panel.Controls.Add(lblSaveState);
        panel.Layout += (_, _) => Relayout();
        panel.Resize += (_, _) => Relayout();
        panel.HandleCreated += (_, _) => Relayout();
        return panel;
    }

    private Control BuildAvatarButton()
    {
        var btn = new Panel
        {
            Width = 36,
            Height = AppTheme.Metrics.TitleBarHeight,
            BackColor = AppTheme.Qubi.HeaderTop,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 4, 0)
        };

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(4, 9, 26, 26);
            using var path = AppTheme.RoundedRect(r, 13);
            using var fill = new LinearGradientBrush(r, AppTheme.Qubi.Blue, AppTheme.Qubi.BlueHover, 135F);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, "CS",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                r, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        btn.Click += (_, _) => MoreClicked?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(btn, "Usuario");
        return btn;
    }

    private Control BuildReviewButton()
    {
        var btn = new Panel
        {
            Width = 162,
            Height = AppTheme.Metrics.TitleBarHeight,
            BackColor = AppTheme.Qubi.HeaderTop,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 0)
        };
        bool hov = false;

        btn.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 10, btn.Width, 28);
            using var path = AppTheme.RoundedRect(rect, 8);
            using var fill = new SolidBrush(hov ? AppTheme.Qubi.BlueHover : AppTheme.Qubi.Blue);
            e.Graphics.FillPath(fill, path);
            TextRenderer.DrawText(e.Graphics, "Revisar presupuesto",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                rect, AppTheme.OnPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        btn.MouseEnter += (_, _) => { hov = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };
        btn.Click += (_, _) => ReviewClicked?.Invoke(this, EventArgs.Empty);
        _tip.SetToolTip(btn, "Revisión final");
        return btn;
    }

    private Control BuildTopIconBtn(string glyph, string tooltip, Action onClick)
    {
        var btn = new Panel
        {
            Width = 34,
            Height = AppTheme.Metrics.TitleBarHeight,
            BackColor = AppTheme.Qubi.HeaderTop,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty
        };
        bool hov = false;
        btn.Paint += (_, e) =>
        {
            if (hov)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(3, 10, 28, 24);
                using var path = AppTheme.RoundedRect(r, 6);
                using var fill = new SolidBrush(Color.FromArgb(20, 255, 255, 255));
                e.Graphics.FillPath(fill, path);
            }
            TextRenderer.DrawText(e.Graphics, glyph,
                AppTheme.Fonts.Icon(14F, FontStyle.Regular),
                btn.ClientRectangle,
                hov ? AppTheme.OnPrimary : AppTheme.Qubi.NavText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        btn.MouseEnter += (_, _) => { hov = true; btn.Invalidate(); };
        btn.MouseLeave += (_, _) => { hov = false; btn.Invalidate(); };
        btn.Click += (_, _) => onClick();
        _tip.SetToolTip(btn, tooltip);
        return btn;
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

    public void UpdateSaveState(bool unsaved, string? detail = null)
    {
        if (lblSaveDot == null || lblSaveState == null) return;

        if (unsaved)
        {
            lblSaveDot.BackColor = AppTheme.Qubi.WarningText;
            lblSaveState.Text = "Sin guardar";
            lblSaveState.ForeColor = AppTheme.Qubi.WarningText;
        }
        else
        {
            lblSaveDot.BackColor = AppTheme.Qubi.SaveGreen;
            lblSaveState.Text = string.IsNullOrWhiteSpace(detail) ? "Guardado" : detail;
            lblSaveState.ForeColor = AppTheme.Qubi.NavText;
        }
    }

    public void UpdateAutoSaveState(bool enabled, string? detail = null)
    {
        if (lblSaveState == null) return;
        if (!string.IsNullOrWhiteSpace(detail))
            lblSaveState.Text = detail;
        lblSaveDot?.Invalidate();
        if (enabled && lblSaveDot != null)
            lblSaveDot.BackColor = AppTheme.Qubi.SaveGreen;
    }

    private void ApplyLogoControl()
    {
        if (_logoHost == null)
            return;

        _logoHost.Controls.Clear();
        if (_logoControl == null)
            return;

        _logoControl.Dock = DockStyle.Fill;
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
            BackColor = AppTheme.Qubi.HeaderTop,
            Cursor = Cursors.Hand,
            AccessibleName = accessibleName
        };

        btn.MouseEnter += (_, _) =>
        {
            if (accessibleName != "Cerrar")
                btn.BackColor = AppTheme.Qubi.Blue;
        };
        btn.MouseLeave += (_, _) =>
        {
            if (accessibleName != "Cerrar")
                btn.BackColor = AppTheme.Qubi.HeaderTop;
        };

        return btn;
    }

    private void AttachDrag(Control control)
    {
        control.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;

            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        };
    }
}

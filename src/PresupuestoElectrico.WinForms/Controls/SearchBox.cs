using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class SearchBox : UserControl
{
    private readonly TextBox input;
    private readonly Label clearButton;
    private readonly System.Windows.Forms.Timer animationTimer;
    private float placeholderProgress = 0F;
    private bool hoveringClear = false;
    private string placeholder = "Buscar...";
    private bool chromeStyle = false;
    private bool commandPaletteMode = false;

    public event EventHandler? SearchRequested;

    public SearchBox()
    {
        SetStyle(
            ControlStyles.SupportsTransparentBackColor |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        Height = 42;
        MinimumSize = new Size(180, 42);
        BackColor = AppTheme.Panel;
        Padding = AppTheme.Pad(40, 10, 36, 7);
        TabStop = true;

        input = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Body(FontStyle.Regular)),
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.TextDark,
            PlaceholderText = "",
            Margin = AppTheme.Pad(0)
        };

        clearButton = new Label
        {
            Dock = DockStyle.Right,
            Width = 28,
            Text = "",
            Font = AppTheme.Fonts.Safe(() => AppTheme.Fonts.Icon(8.5F, FontStyle.Regular)),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            Visible = false,
            BackColor = Color.Transparent
        };

        clearButton.MouseEnter += HandleClearMouseEnter;
        clearButton.MouseLeave += HandleClearMouseLeave;
        clearButton.Click += HandleClearClick;

        input.TextChanged += HandleInputTextChanged;
        input.GotFocus += HandleInputFocusChanged;
        input.LostFocus += HandleInputFocusChanged;
        input.KeyDown += HandleInputKeyDown;
        input.Click += HandleInputClick;
        input.MouseDown += (_, _) => input.Focus();

        animationTimer = new System.Windows.Forms.Timer { Interval = 15 };
        animationTimer.Tick += HandleAnimationTimerTick;

        ApplyStyle();

        Controls.Add(input);
        Controls.Add(clearButton);
    }

    public bool ChromeStyle
    {
        get => chromeStyle;
        set
        {
            if (chromeStyle == value) return;
            chromeStyle = value;
            ApplyStyle();
            Invalidate();
        }
    }

    public bool CommandPaletteMode
    {
        get => commandPaletteMode;
        set
        {
            if (commandPaletteMode == value) return;
            commandPaletteMode = value;
            ApplyStyle();
            Invalidate();
        }
    }

    private void HandleClearMouseEnter(object? sender, EventArgs e)
    {
        hoveringClear = true;
        clearButton.ForeColor = AppTheme.Red;
        Invalidate();
    }

    private void HandleClearMouseLeave(object? sender, EventArgs e)
    {
        hoveringClear = false;
        clearButton.ForeColor = AppTheme.Muted;
        Invalidate();
    }

    private void HandleClearClick(object? sender, EventArgs e)
    {
        Text = "";
        input.Focus();
    }

    private void HandleInputTextChanged(object? sender, EventArgs e)
    {
        if (!string.Equals(base.Text, input.Text, StringComparison.Ordinal))
            base.Text = input.Text;

        clearButton.Visible = input.TextLength > 0;
        StartPlaceholderAnimation();
        Invalidate();
    }

    private void HandleInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (commandPaletteMode)
        {
            if (e.KeyCode is Keys.Enter or Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SearchRequested?.Invoke(this, EventArgs.Empty);
            }
            return;
        }

        if (e.KeyCode != Keys.Enter) return;
        e.Handled = true;
        e.SuppressKeyPress = true;
        SearchRequested?.Invoke(this, EventArgs.Empty);
    }

    private void HandleInputClick(object? sender, EventArgs e)
    {
        if (commandPaletteMode)
        {
            SearchRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        input.Focus();
    }

    private void HandleInputFocusChanged(object? sender, EventArgs e)
    {
        StartPlaceholderAnimation();
        Invalidate();
    }

    private void HandleAnimationTimerTick(object? sender, EventArgs e)
    {
        float target = input.Focused || input.TextLength > 0 ? 1F : 0F;
        float delta = target > placeholderProgress ? 0.18F : -0.18F;
        placeholderProgress = Math.Max(0F, Math.Min(1F, placeholderProgress + delta));

        if (Math.Abs(placeholderProgress - target) < 0.02F)
        {
            placeholderProgress = target;
            animationTimer.Stop();
        }

        Invalidate();
    }

    public string PlaceholderText
    {
        get => placeholder;
        set
        {
            placeholder = string.IsNullOrWhiteSpace(value) ? "Buscar..." : value;
            Invalidate();
        }
    }

    [AllowNull]
    public override string Text
    {
        get => input.Text;
        set
        {
            input.Text = value ?? "";
            base.Text = input.Text;
            clearButton.Visible = input.TextLength > 0;
            StartPlaceholderAnimation();
            Invalidate();
        }
    }

    public int TextLength => input.TextLength;

    public void SelectAllText()
    {
        input.SelectAll();
    }

    public new bool Focus()
    {
        return input.Focus();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            clearButton.MouseEnter -= HandleClearMouseEnter;
            clearButton.MouseLeave -= HandleClearMouseLeave;
            clearButton.Click -= HandleClearClick;

            input.TextChanged -= HandleInputTextChanged;
            input.GotFocus -= HandleInputFocusChanged;
            input.LostFocus -= HandleInputFocusChanged;

            animationTimer.Stop();
            animationTimer.Tick -= HandleAnimationTimerTick;
            animationTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (commandPaletteMode)
        {
            SearchRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        input.Focus();
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        input.Focus();
        StartPlaceholderAnimation();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? (chromeStyle ? AppTheme.SidebarDark : AppTheme.Panel));

        Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
        bool active = input.Focused || input.TextLength > 0;
        Color border = input.Focused
            ? AppTheme.Blue
            : chromeStyle ? AppTheme.Surfaces.TitleBarDivider : AppTheme.Border;
        Color fill = chromeStyle ? AppTheme.SidebarDark : AppTheme.Panel;
        Color chipFill = AppTheme.Darken(AppTheme.SidebarDark, 0.10F);
        Color chipBorder = AppTheme.Surfaces.TitleBarDivider;

        using (GraphicsPath path = RoundedRect(rect, 12))
        using (SolidBrush brush = new SolidBrush(fill))
        using (Pen pen = new Pen(border, input.Focused ? 1.8F : 1F))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }

        DrawSearchIcon(e.Graphics, input.Focused ? AppTheme.Blue : chromeStyle ? AppTheme.SidebarText : AppTheme.Muted);

        if (input.TextLength == 0)
        {
            int normalY = commandPaletteMode ? 7 : chromeStyle ? 8 : 12;
            int floatingY = commandPaletteMode ? 1 : chromeStyle ? 2 : 3;
            int y = (int)(normalY - ((normalY - floatingY) * placeholderProgress));
            float fontSize = commandPaletteMode
                ? (8.8F - (0.8F * placeholderProgress))
                : chromeStyle ? (8.8F - (1.1F * placeholderProgress)) : (9.2F - (1.5F * placeholderProgress));
            Color color = input.Focused ? AppTheme.Blue : chromeStyle ? AppTheme.SidebarText : AppTheme.InkSecondary;

            using var font = AppTheme.Fonts.Segoe(fontSize, FontStyle.Regular);
            using var brush = new SolidBrush(color);
            e.Graphics.DrawString(placeholder, font, brush, commandPaletteMode ? 32 : chromeStyle ? 34 : 40, y);
        }

        if (chromeStyle && commandPaletteMode)
        {
            Rectangle chipRect = new Rectangle(Math.Max(Width - 72, 40), 5, 58, Height - 10);
            using var chipPath = RoundedRect(chipRect, 9);
            using var chipBrush = new SolidBrush(chipFill);
            using var chipPen = new Pen(chipBorder, 1F);
            e.Graphics.FillPath(chipBrush, chipPath);
            e.Graphics.DrawPath(chipPen, chipPath);
            TextRenderer.DrawText(
                e.Graphics,
                "Ctrl+K",
                AppTheme.Fonts.Micro(FontStyle.Bold),
                chipRect,
                AppTheme.SidebarText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        if (clearButton.Visible && hoveringClear)
        {
            Rectangle clearRect = chromeStyle ? new Rectangle(Width - (commandPaletteMode ? 74 : 24), 5, 18, 18) : new Rectangle(Width - 31, 7, 22, 22);
            using var brush = new SolidBrush(AppTheme.ErrorSoft);
            e.Graphics.FillEllipse(brush, clearRect);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    private void StartPlaceholderAnimation()
    {
        animationTimer.Start();
    }

    private void ApplyStyle()
    {
        if (chromeStyle)
        {
            if (commandPaletteMode)
            {
                Height = 28;
                MinimumSize = new Size(220, 28);
                BackColor = AppTheme.SidebarDark;
                Padding = AppTheme.Pad(30, 3, 58, 3);
                input.BackColor = AppTheme.SidebarDark;
                input.ForeColor = AppTheme.SidebarText;
                input.ReadOnly = true;
                clearButton.ForeColor = AppTheme.SidebarText;
            }
            else
            {
                Height = 30;
                MinimumSize = new Size(208, 30);
                BackColor = AppTheme.SidebarDark;
                Padding = AppTheme.Pad(32, 5, 26, 5);
                input.BackColor = AppTheme.SidebarDark;
                input.ForeColor = AppTheme.SidebarText;
                input.ReadOnly = false;
                clearButton.ForeColor = AppTheme.SidebarText;
            }
        }
        else
        {
            Height = 42;
            MinimumSize = new Size(180, 42);
            BackColor = AppTheme.Panel;
            Padding = AppTheme.Pad(40, 10, 36, 7);
            input.BackColor = AppTheme.Panel;
            input.ForeColor = AppTheme.TextDark;
            input.ReadOnly = false;
            clearButton.ForeColor = AppTheme.Muted;
        }
    }

    private void DrawSearchIcon(Graphics g, Color color)
    {
        using var pen = new Pen(color, 1.8F);
        pen.StartCap = LineCap.Round;
        pen.EndCap = LineCap.Round;

        Rectangle circle = chromeStyle ? new Rectangle(11, 7, 12, 12) : new Rectangle(17, 13, 13, 13);
        g.DrawEllipse(pen, circle);
        if (chromeStyle)
            g.DrawLine(pen, 20, 18, 24, 22);
        else
            g.DrawLine(pen, 28, 24, 33, 29);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}

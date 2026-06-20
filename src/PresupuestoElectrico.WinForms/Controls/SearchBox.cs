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

        animationTimer = new System.Windows.Forms.Timer { Interval = 15 };
        animationTimer.Tick += HandleAnimationTimerTick;

        Controls.Add(input);
        Controls.Add(clearButton);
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
        e.Graphics.Clear(Parent?.BackColor ?? AppTheme.Panel);

        Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
        bool active = input.Focused || input.TextLength > 0;
        Color border = input.Focused ? AppTheme.Blue : AppTheme.Border;
        Color fill = AppTheme.Panel;

        using (GraphicsPath path = RoundedRect(rect, 12))
        using (SolidBrush brush = new SolidBrush(fill))
        using (Pen pen = new Pen(border, input.Focused ? 1.8F : 1F))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }

        DrawSearchIcon(e.Graphics, input.Focused ? AppTheme.Blue : AppTheme.Muted);

        if (input.TextLength == 0)
        {
            int normalY = 12;
            int floatingY = 3;
            int y = (int)(normalY - ((normalY - floatingY) * placeholderProgress));
            float fontSize = 9.2F - (1.5F * placeholderProgress);
            Color color = input.Focused ? AppTheme.Blue : AppTheme.InkSecondary;

            using var font = AppTheme.Fonts.Segoe(fontSize, FontStyle.Regular);
            using var brush = new SolidBrush(color);
            e.Graphics.DrawString(placeholder, font, brush, 40, y);
        }

        if (clearButton.Visible && hoveringClear)
        {
            Rectangle clearRect = new Rectangle(Width - 31, 7, 22, 22);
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

    private void DrawSearchIcon(Graphics g, Color color)
    {
        using var pen = new Pen(color, 1.8F);
        pen.StartCap = LineCap.Round;
        pen.EndCap = LineCap.Round;

        Rectangle circle = new Rectangle(17, 13, 13, 13);
        g.DrawEllipse(pen, circle);
        g.DrawLine(pen, 28, 24, 33, 29);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}

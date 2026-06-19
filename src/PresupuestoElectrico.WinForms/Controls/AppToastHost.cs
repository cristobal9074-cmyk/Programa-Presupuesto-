using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public enum AppToastHostKind
{
    Info,
    Success,
    Warning,
    Error
}

public sealed class AppToastHost
{
    private readonly Control _parent;
    private readonly List<Control> _activeCards = new();

    public event EventHandler<EventArgs>? ToastShown;
    public event EventHandler<EventArgs>? ToastDismissed;

    public AppToastHost(Control parent)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
    }

    public void Show(string title, string message = "", AppToastHostKind kind = AppToastHostKind.Info, int visibleMs = 4200)
    {
        try
        {
            if (_parent == null || _parent.IsDisposed || !_parent.IsHandleCreated) return;

            var accent = kind switch
            {
                AppToastHostKind.Success => AppTheme.Green,
                AppToastHostKind.Warning => AppTheme.Orange,
                AppToastHostKind.Error => AppTheme.Red,
                _ => AppTheme.Blue
            };

            var icon = kind switch
            {
                AppToastHostKind.Success => "\u2713",
                AppToastHostKind.Warning => "\u26A0",
                AppToastHostKind.Error => "!",
                _ => "i"
            };

            var card = new SmoothPanel
            {
                Width = 390,
                Height = string.IsNullOrWhiteSpace(message) ? 58 : 82,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(12, 10, 12, 10),
                Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
                Name = "toastSnackbarCard"
            };
            card.Paint += (_, e) => DrawToastCard(card, e.Graphics, accent);

            var close = new Label
            {
                Dock = DockStyle.Right,
                Width = 28,
                Text = "\u00D7",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
                TextAlign = ContentAlignment.TopCenter,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent
            };
            close.Click += (_, _) => Dismiss(card);

            var glyph = new Label
            {
                Dock = DockStyle.Left,
                Width = 34,
                Text = icon,
                ForeColor = accent,
                Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
                TextAlign = ContentAlignment.TopCenter,
                BackColor = Color.Transparent
            };

            var textPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent,
                Padding = AppTheme.Pad(4, 0, 4, 0)
            };
            textPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            textPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var lblTitle = new Label
            {
                Dock = DockStyle.Fill,
                Text = title,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.Body(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            var lblMessage = new Label
            {
                Dock = DockStyle.Fill,
                Text = message,
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.BodySmall(),
                TextAlign = ContentAlignment.TopLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            textPanel.Controls.Add(lblTitle, 0, 0);
            textPanel.Controls.Add(lblMessage, 0, 1);

            card.Controls.Add(textPanel);
            card.Controls.Add(close);
            card.Controls.Add(glyph);
            _parent.Controls.Add(card);
            _activeCards.Add(card);
            Layout();
            card.BringToFront();

            var timer = new System.Windows.Forms.Timer { Interval = Math.Max(1200, visibleMs) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                timer.Dispose();
                Dismiss(card);
            };
            timer.Start();

            ToastShown?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
        }
    }

    public void CloseAll()
    {
        foreach (var card in _activeCards.ToList())
            Dismiss(card);
        _activeCards.Clear();
    }

    private void Dismiss(Control? card)
    {
        try
        {
            if (card == null) return;
            _activeCards.Remove(card);
            if (!card.IsDisposed)
            {
                _parent.Controls.Remove(card);
                card.Dispose();
            }
            Layout();
            ToastDismissed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Toast: error al cerrar notificaci\u00F3n: {ex.Message}"); }
    }

    public void Layout()
    {
        if (_parent == null || _parent.IsDisposed) return;
        int y = _parent.ClientSize.Height - 18;
        foreach (var card in _activeCards.Where(x => x != null && !x.IsDisposed).Reverse().ToList())
        {
            y -= card.Height;
            card.Location = new Point(Math.Max(12, _parent.ClientSize.Width - card.Width - 18), Math.Max(12, y));
            y -= 10;
        }
    }

    private static void DrawToastCard(Control card, Graphics g, Color accent)
    {
        if (card.Width <= 2 || card.Height <= 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 14);
        using var shadow = new SolidBrush(AppTheme.WithAlpha(Color.Black, AppTheme.IsDarkMode ? 90 : 34));
        using var fill = new SolidBrush(AppTheme.Panel);
        using var border = new Pen(AppTheme.WithAlpha(AppTheme.Border, 180), 1F);
        using var accentPen = new Pen(accent, 4F);
        var shadowRect = new Rectangle(rect.X + 2, rect.Y + 3, rect.Width - 2, rect.Height - 2);
        using var shadowPath = AppTheme.RoundedRect(shadowRect, 14);
        g.FillPath(shadow, shadowPath);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        g.DrawLine(accentPen, 0, 13, 0, card.Height - 14);
    }
}

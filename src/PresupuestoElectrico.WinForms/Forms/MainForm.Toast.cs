using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly List<Control> activeToastCards = new();

    private enum ToastKind
    {
        Info,
        Success,
        Warning,
        Error
    }

    private void ShowToast(string title, string message = "", ToastKind kind = ToastKind.Info, int visibleMilliseconds = 4200)
    {
        try
        {
            if (main == null || main.IsDisposed || !main.IsHandleCreated) return;

            var accent = kind switch
            {
                ToastKind.Success => AppTheme.Green,
                ToastKind.Warning => AppTheme.Orange,
                ToastKind.Error => AppTheme.Red,
                _ => AppTheme.Blue
            };

            var icon = kind switch
            {
                ToastKind.Success => "✓",
                ToastKind.Warning => "⚠",
                ToastKind.Error => "!",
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
                Text = "×",
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
                TextAlign = ContentAlignment.TopCenter,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent
            };
            close.Click += (_, _) => DismissToast(card);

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
            main.Controls.Add(card);
            activeToastCards.Add(card);
            LayoutToastCards();
            card.BringToFront();

            var timer = new System.Windows.Forms.Timer { Interval = Math.Max(1200, visibleMilliseconds) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                timer.Dispose();
                DismissToast(card);
            };
            timer.Start();
        }
        catch
        {
            // Las notificaciones no deben interrumpir el flujo principal.
        }
    }

    private void DrawToastCard(Control card, Graphics g, Color accent)
    {
        if (card.Width <= 2 || card.Height <= 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
        using var path = RoundedRect(rect, 14);
        using var shadow = new SolidBrush(Color.FromArgb(AppTheme.IsDarkMode ? 90 : 34, Color.Black));
        using var fill = new SolidBrush(AppTheme.Panel);
        using var border = new Pen(Color.FromArgb(180, AppTheme.Border), 1F);
        using var accentPen = new Pen(accent, 4F);
        g.FillPath(shadow, RoundedRect(new Rectangle(rect.X + 2, rect.Y + 3, rect.Width - 2, rect.Height - 2), 14));
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        g.DrawLine(accentPen, 0, 13, 0, card.Height - 14);
    }

    private void LayoutToastCards()
    {
        if (main == null || main.IsDisposed) return;
        int y = main.ClientSize.Height - 18;
        foreach (var card in activeToastCards.Where(x => x != null && !x.IsDisposed).Reverse().ToList())
        {
            y -= card.Height;
            card.Location = new Point(Math.Max(12, main.ClientSize.Width - card.Width - 18), Math.Max(12, y));
            y -= 10;
        }
    }

    private void DismissToast(Control? card)
    {
        try
        {
            if (card == null) return;
            activeToastCards.Remove(card);
            if (!card.IsDisposed)
            {
                main.Controls.Remove(card);
                card.Dispose();
            }
            LayoutToastCards();
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Toast: error al cerrar notificación: {ex.Message}"); }
    }

    private void CloseAllToasts()
    {
        foreach (var card in activeToastCards.ToList())
            DismissToast(card);
        activeToastCards.Clear();
    }
}

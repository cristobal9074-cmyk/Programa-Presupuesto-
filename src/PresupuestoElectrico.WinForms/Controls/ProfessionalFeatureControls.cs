using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class GlobalSearchItem
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Module { get; set; } = "";
    public string Page { get; set; } = "";
    public string TargetId { get; set; } = "";
    public string Shortcut { get; set; } = "";
    public bool IsRecentCommand { get; set; } = false;
}

public sealed class GlobalCommandPalette : Form
{
    private readonly List<GlobalSearchItem> allItems;
    private readonly List<string> commandHistory;
    private readonly Action<GlobalSearchItem> activate;
    private readonly Control? anchorControl;
    private readonly TextBox searchBox = new();
    private readonly ListBox results = new();

    public GlobalCommandPalette(IEnumerable<GlobalSearchItem> items, Action<GlobalSearchItem> activate, Control? anchorControl = null, IEnumerable<string>? recentCommands = null)
    {
        allItems = items?.ToList() ?? new List<GlobalSearchItem>();
        commandHistory = recentCommands?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList() ?? new List<string>();
        this.activate = activate ?? (_ => { });
        this.anchorControl = anchorControl;

        Text = "B\u00fasqueda global";
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        KeyPreview = true;
        Width = 480;
        Height = 332;
        BackColor = AppTheme.SidebarDark;
        Padding = AppTheme.Pad(8);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = BackColor,
            Padding = AppTheme.Pad(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        searchBox.Dock = DockStyle.Fill;
        searchBox.BorderStyle = BorderStyle.FixedSingle;
        searchBox.Font = AppTheme.Fonts.Body(FontStyle.Regular);
        searchBox.PlaceholderText = "Buscar partidas, materiales, APU, configuraci\u00f3n...";
        searchBox.BackColor = AppTheme.PanelSoft;
        searchBox.ForeColor = AppTheme.TextDark;
        searchBox.TextChanged += (_, _) => RefreshResults();
        root.Controls.Add(searchBox, 0, 0);

        var hint = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Ctrl+K \u00b7 Enter abrir \u00b7 Esc cerrar \u00b7 \u2191\u2193 navegar",
            Font = AppTheme.Fonts.Table(),
            ForeColor = AppTheme.Muted,
            BackColor = BackColor,
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(hint, 0, 1);

        results.Dock = DockStyle.Fill;
        results.BorderStyle = BorderStyle.None;
        results.DrawMode = DrawMode.OwnerDrawFixed;
        results.ItemHeight = 52;
        results.Font = AppTheme.Fonts.Body();
        results.BackColor = AppTheme.PanelSoft;
        results.ForeColor = AppTheme.TextDark;
        results.DrawItem += DrawResultItem;
        results.DoubleClick += (_, _) => ActivateCurrent();
        root.Controls.Add(results, 0, 2);

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                ActivateCurrent();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Down && results.Items.Count > 0)
            {
                results.SelectedIndex = Math.Min(results.Items.Count - 1, results.SelectedIndex + 1);
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up && results.Items.Count > 0)
            {
                results.SelectedIndex = Math.Max(0, results.SelectedIndex - 1);
                e.SuppressKeyPress = true;
            }
        };

        Deactivate += (_, _) => Close();
        Shown += (_, _) =>
        {
            RefreshResults();
            searchBox.Focus();
            AlignNearAnchor();
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(AppTheme.Surfaces.TitleBarDivider, 1);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        AlignNearAnchor();
    }


    public void PositionNearAnchor()
    {
        AlignNearAnchor();
    }

    private void AlignNearAnchor()
    {
        if (anchorControl == null || anchorControl.IsDisposed || !anchorControl.IsHandleCreated)
        {
            CenterToParent();
            return;
        }

        var origin = anchorControl.PointToScreen(new Point(0, anchorControl.Height + 6));
        var working = Screen.FromControl(anchorControl).WorkingArea;

        int x = Math.Max(working.Left + 12, Math.Min(origin.X, working.Right - Width - 12));
        int y = origin.Y;

        if (y + Height > working.Bottom - 12)
            y = Math.Max(working.Top + 12, anchorControl.PointToScreen(Point.Empty).Y - Height - 6);

        Location = new Point(x, y);
    }

    private void RefreshResults()
    {
        string q = Normalize(searchBox.Text);
        IEnumerable<GlobalSearchItem> filtered;
        if (string.IsNullOrWhiteSpace(q))
        {
            var recent = allItems
                .Where(x => commandHistory.Contains(CommandKey(x), StringComparer.OrdinalIgnoreCase))
                .Select(x => new GlobalSearchItem
                {
                    Title = x.Title,
                    Subtitle = "Acci\u00f3n reciente \u00b7 " + x.Subtitle,
                    Module = x.Module,
                    Page = x.Page,
                    TargetId = x.TargetId,
                    Shortcut = x.Shortcut,
                    IsRecentCommand = true
                })
                .OrderBy(x => commandHistory.IndexOf(CommandKey(x)));

            filtered = recent
                .Concat(allItems.Where(x => !commandHistory.Contains(CommandKey(x), StringComparer.OrdinalIgnoreCase)))
                .Take(8);
        }
        else
        {
            filtered = allItems
                .Select(x => new { Item = x, Score = Score(x, q) + (commandHistory.Contains(CommandKey(x), StringComparer.OrdinalIgnoreCase) ? 80 : 0) })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Item.Module)
                .Take(8)
                .Select(x => x.Item);
        }

        results.BeginUpdate();
        results.Items.Clear();
        foreach (var item in filtered) results.Items.Add(item);
        if (results.Items.Count > 0) results.SelectedIndex = 0;
        results.EndUpdate();
    }

    private static int Score(GlobalSearchItem item, string query)
    {
        string haystack = Normalize($"{item.Title} {item.Subtitle} {item.Module}");
        if (haystack.Contains(query)) return 1000 - haystack.IndexOf(query, StringComparison.Ordinal);

        int total = 0;
        foreach (string token in query.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (haystack.Contains(token)) total += 100;
            else
            {
                int fuzzy = FuzzyTokenScore(haystack, token);
                if (fuzzy <= 0) return 0;
                total += fuzzy;
            }
        }
        return total;
    }

    private static int FuzzyTokenScore(string haystack, string token)
    {
        if (string.IsNullOrWhiteSpace(haystack) || string.IsNullOrWhiteSpace(token) || token.Length < 3) return 0;
        var words = haystack.Split(new[] { ' ', '|', '/', '-', '\u00b7', '.', '_' }, StringSplitOptions.RemoveEmptyEntries);
        int best = words.Select(w => LevenshteinDistance(w, token)).DefaultIfEmpty(99).Min();
        return best <= 1 ? 55 : best == 2 && token.Length >= 5 ? 35 : 0;
    }

    private static int LevenshteinDistance(string left, string right)
    {
        if (left == right) return 0;
        if (left.Length == 0) return right.Length;
        if (right.Length == 0) return left.Length;
        var dp = new int[left.Length + 1, right.Length + 1];
        for (int i = 0; i <= left.Length; i++) dp[i, 0] = i;
        for (int j = 0; j <= right.Length; j++) dp[0, j] = j;
        for (int i = 1; i <= left.Length; i++)
        for (int j = 1; j <= right.Length; j++)
        {
            int cost = left[i - 1] == right[j - 1] ? 0 : 1;
            dp[i, j] = Math.Min(Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1), dp[i - 1, j - 1] + cost);
        }
        return dp[left.Length, right.Length];
    }

    private void ActivateCurrent()
    {
        if (results.SelectedItem is GlobalSearchItem item)
        {
            activate(item);
            Close();
        }
    }

    private void DrawResultItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= results.Items.Count) return;
        var item = (GlobalSearchItem)results.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color back = selected ? AppTheme.InfoSoft : results.BackColor;
        using (var brush = new SolidBrush(back)) e.Graphics.FillRectangle(brush, e.Bounds);

        var titleRect = new Rectangle(e.Bounds.Left + 14, e.Bounds.Top + 8, e.Bounds.Width - 130, 22);
        var subRect = new Rectangle(e.Bounds.Left + 14, e.Bounds.Top + 31, e.Bounds.Width - 130, 20);
        var moduleColor = item.IsRecentCommand ? AppTheme.Green : AppTheme.Muted;
        TextRenderer.DrawText(e.Graphics, item.Title, AppTheme.Fonts.Body(FontStyle.Bold), titleRect, AppTheme.TextDark, TextFormatFlags.EndEllipsis | TextFormatFlags.Left);
        TextRenderer.DrawText(e.Graphics, $"{(item.IsRecentCommand ? "Reciente \u00b7 " : "")}{item.Module} \u00b7 {item.Subtitle}", AppTheme.Fonts.Table(), subRect, moduleColor, TextFormatFlags.EndEllipsis | TextFormatFlags.Left);

        string shortcut = string.IsNullOrWhiteSpace(item.Shortcut) ? item.Page : item.Shortcut;
        var pillRect = new Rectangle(e.Bounds.Right - 108, e.Bounds.Top + 18, 92, 22);
        using var pillPath = RoundedRect(pillRect, 9);
        using var pillBrush = new SolidBrush(selected ? AppTheme.WithAlpha(AppTheme.OnPrimary, 60) : AppTheme.DisabledSurface);
        using var pillPen = new Pen(AppTheme.BorderSoft);
        e.Graphics.FillPath(pillBrush, pillPath);
        e.Graphics.DrawPath(pillPen, pillPath);
        TextRenderer.DrawText(e.Graphics, shortcut, AppTheme.Fonts.Micro(FontStyle.Bold), pillRect, AppTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static string Normalize(string text)
    {
        text ??= string.Empty;
        return text.Trim().ToLowerInvariant();
    }

    private static string CommandKey(GlobalSearchItem item)
        => string.IsNullOrWhiteSpace(item.TargetId)
            ? $"{item.Page}|{item.Title}"
            : $"{item.Page}|{item.TargetId}|{item.Title}";

    private static GraphicsPath RoundedRect(Rectangle rect, int radius)
        => AppTheme.RoundedRect(rect, radius);
}


public sealed class ElevatedCard : SmoothPanel
{
    public int CornerRadius { get; set; } = AppTheme.Radius.Lg;
    public int Elevation { get; set; } = AppTheme.Elevation.Card;
    public Color BorderColor { get; set; } = AppTheme.Border;
    public Color FillColor { get; set; } = AppTheme.Panel;

    public ElevatedCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Padding = AppTheme.Pad(AppTheme.SpaceMD);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        AppTheme.DrawElevatedCard(e.Graphics, ClientRectangle, CornerRadius, Elevation, FillColor, BorderColor);
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        Invalidate();
    }
}

public sealed class SidebarProjectCard : SmoothPanel
{
    private readonly Label iconLabel;
    private readonly Label projectLabel;
    private readonly Label clientLabel;
    private readonly Label metaLabel;
    private decimal workflowProgress;

    public SidebarProjectCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Height = 104;
        BackColor = AppTheme.SidebarDark;
        Padding = AppTheme.Pad(12, 8, 12, 10);
        Cursor = Cursors.Hand;

        iconLabel = new Label
        {
            Text = "⚡",
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            ForeColor = AppTheme.OnPrimary,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleCenter
        };

        projectLabel = new Label
        {
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        clientLabel = new Label
        {
            Font = AppTheme.Fonts.Table(),
            ForeColor = AppTheme.Muted,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        metaLabel = new Label
        {
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            ForeColor = AppTheme.Blue,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        iconLabel.Text = "PE";
        Controls.Add(iconLabel);
        Controls.Add(projectLabel);
        Controls.Add(clientLabel);
        Controls.Add(metaLabel);
    }

    public void Configure(string projectName, string clientName, string currency, string status, decimal progressPct)
    {
        projectLabel.Text = string.IsNullOrWhiteSpace(projectName) ? "Proyecto sin nombre" : projectName.Trim();
        clientLabel.Text = string.IsNullOrWhiteSpace(clientName) ? "Cliente sin nombre" : clientName.Trim();
        metaLabel.Text = $"{(string.IsNullOrWhiteSpace(currency) ? "UF" : currency.Trim())} · {(string.IsNullOrWhiteSpace(status) ? "Borrador" : status.Trim())}";
        workflowProgress = Math.Clamp(progressPct, 0m, 100m);
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);

        // OnResize puede ejecutarse durante el constructor por cambios de Height/Size,
        // antes de que los labels readonly hayan sido creados. Sin este guard,
        // el arranque de MainForm puede fallar con NullReferenceException.
        if (iconLabel is null || projectLabel is null || clientLabel is null || metaLabel is null)
            return;

        int left = AppTheme.Metrics.SidebarCompactWidth + 6;
        iconLabel.SetBounds(12, 14, AppTheme.Metrics.SidebarCompactWidth - 12, 42);
        projectLabel.SetBounds(left, 11, Math.Max(30, Width - left - 12), 24);
        clientLabel.SetBounds(left, 35, Math.Max(30, Width - left - 12), 20);
        metaLabel.SetBounds(left, 57, Math.Max(30, Width - left - 12), 18);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var card = new Rectangle(10, 6, Width - 20, Height - 14);
        using var path = AppTheme.RoundedRect(card, AppTheme.Radius.Md);
        using var back = new SolidBrush(AppTheme.PanelSoft);
        using var border = new Pen(AppTheme.Blue, 1F);
        e.Graphics.FillPath(back, path);
        e.Graphics.DrawPath(border, path);

        var logoRect = new Rectangle(18, 17, 34, 34);
        using (var logoPath = AppTheme.RoundedRect(logoRect, 11))
        using (var logoBrush = new LinearGradientBrush(logoRect, AppTheme.Blue, AppTheme.Navy, 135F))
        {
            e.Graphics.FillPath(logoBrush, logoPath);
        }

        int barX = AppTheme.Metrics.SidebarCompactWidth + 18;
        int barY = Height - 22;
        int barW = Math.Max(20, Width - barX - 18);
        var barRect = new Rectangle(barX, barY, barW, 5);
        using var bg = new SolidBrush(AppTheme.InfoSoft);
        using var fg = new SolidBrush(AppTheme.Blue);
        using var barPath = AppTheme.RoundedRect(barRect, 3);
        e.Graphics.FillPath(bg, barPath);
        int filledW = Math.Max(4, (int)Math.Round(barW * (double)workflowProgress / 100D));
        using var fgPath = AppTheme.RoundedRect(new Rectangle(barX, barY, filledW, 5), 3);
        e.Graphics.FillPath(fg, fgPath);
    }
}

public sealed class GanttSchedulePanel : Panel
{
    public IReadOnlyList<(string Item, string Description, DateTime Start, DateTime End, decimal Progress)> Rows { get; set; } = Array.Empty<(string, string, DateTime, DateTime, decimal)>();

    public GanttSchedulePanel()
    {
        DoubleBuffered = true;
        AutoScroll = true;
        BackColor = AppTheme.Panel;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rows = Rows?.ToList() ?? new();
        if (rows.Count == 0)
        {
            TextRenderer.DrawText(e.Graphics, "No hay partidas para graficar.", AppTheme.Fonts.Body(), ClientRectangle, AppTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        int left = 270;
        int top = 42;
        int rowH = 34;
        int barH = 16;
        int chartW = Math.Max(320, Width - left - 28);
        DateTime min = rows.Min(r => r.Start).Date;
        DateTime max = rows.Max(r => r.End).Date;
        if (max <= min) max = min.AddDays(1);
        double totalDays = Math.Max(1, (max - min).TotalDays);

        using var gridPen = new Pen(AppTheme.BorderSoft);
        using var textBrush = new SolidBrush(AppTheme.TextDark);
        using var mutedBrush = new SolidBrush(AppTheme.Muted);
        using var barBrush = new SolidBrush(AppTheme.Blue);
        using var progressBrush = new SolidBrush(AppTheme.Green);

        TextRenderer.DrawText(e.Graphics, "Partida", AppTheme.Fonts.Table(FontStyle.Bold), new Rectangle(16, 10, 120, 22), AppTheme.Muted);
        TextRenderer.DrawText(e.Graphics, $"{min:dd/MM/yyyy}  →  {max:dd/MM/yyyy}", AppTheme.Fonts.Table(FontStyle.Bold), new Rectangle(left, 10, chartW, 22), AppTheme.Muted);
        e.Graphics.DrawLine(gridPen, 12, 36, Width - 14, 36);

        for (int i = 0; i < rows.Count; i++)
        {
            int y = top + i * rowH;
            if (y > Height) break;
            var r = rows[i];
            if (i % 2 == 0)
            {
                using var alt = new SolidBrush(AppTheme.PanelSoft);
                e.Graphics.FillRectangle(alt, 8, y - 4, Width - 20, rowH);
            }

            string label = string.IsNullOrWhiteSpace(r.Item) ? r.Description : $"{r.Item} · {r.Description}";
            TextRenderer.DrawText(e.Graphics, label, AppTheme.Fonts.Table(), new Rectangle(16, y, left - 28, 24), AppTheme.TextDark, TextFormatFlags.EndEllipsis | TextFormatFlags.Left);

            int x1 = left + (int)Math.Round((r.Start.Date - min).TotalDays / totalDays * chartW);
            int x2 = left + (int)Math.Round((r.End.Date - min).TotalDays / totalDays * chartW);
            int w = Math.Max(12, x2 - x1);
            var rect = new Rectangle(x1, y + 4, w, barH);
            using var path = RoundedRect(rect, 8);
            e.Graphics.FillPath(barBrush, path);
            int pw = Math.Max(0, Math.Min(w, (int)Math.Round(w * Math.Clamp(r.Progress, 0m, 100m) / 100m)));
            if (pw > 0)
            {
                using var ppath = RoundedRect(new Rectangle(x1, y + 4, pw, barH), 8);
                e.Graphics.FillPath(progressBrush, ppath);
            }
        }
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}


public sealed class EmptyStatePanel : Panel
{
    private readonly Label titleLabel;
    private readonly Label messageLabel;
    private readonly Button ctaButton;
    private Action? ctaAction;

    public EmptyStatePanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = AppTheme.Panel;
        Padding = AppTheme.Pad(AppTheme.SpaceXL);

        titleLabel = new Label
        {
            AutoSize = false,
            Height = 28,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.MiddleCenter
        };

        messageLabel = new Label
        {
            AutoSize = false,
            Height = 46,
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = AppTheme.Muted,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.TopCenter
        };

        ctaButton = new Button
        {
            AutoSize = false,
            Height = 36,
            Width = 150,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            BackColor = AppTheme.Blue,
            ForeColor = AppTheme.OnPrimary,
            TextAlign = ContentAlignment.MiddleCenter
        };
        ctaButton.FlatAppearance.BorderSize = 0;
        ctaButton.Click += (_, _) => ctaAction?.Invoke();

        Controls.Add(titleLabel);
        Controls.Add(messageLabel);
        Controls.Add(ctaButton);
    }

    public void Configure(string title, string message, string ctaText = "", Action? action = null)
    {
        titleLabel.Text = title ?? "";
        messageLabel.Text = message ?? "";
        ctaButton.Text = ctaText ?? "";
        ctaButton.Visible = !string.IsNullOrWhiteSpace(ctaButton.Text) && action != null;
        ctaAction = action;
        ApplyTheme();
        LayoutChildren();
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        LayoutChildren();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        using var backBrush = new SolidBrush(AppTheme.Panel);
        e.Graphics.FillRectangle(backBrush, ClientRectangle);

        int iconSize = Math.Min(112, Math.Max(72, Math.Min(Width, Height) / 5));
        int iconX = (Width - iconSize) / 2;
        int iconY = Math.Max(24, (Height - iconSize - 128) / 2);
        var iconRect = new Rectangle(iconX, iconY, iconSize, iconSize);

        using var shadow = new SolidBrush(AppTheme.InfoSoft);
        using var fill = new SolidBrush(AppTheme.PanelSoft);
        using var pen = new Pen(AppTheme.Border, 1.4F);
        using var accentPen = new Pen(AppTheme.Blue, 2.0F);
        using var accentBrush = new SolidBrush(AppTheme.Blue);

        e.Graphics.FillEllipse(shadow, iconRect);
        var doc = new Rectangle(iconX + iconSize / 4, iconY + iconSize / 5, iconSize / 2, iconSize * 3 / 5);
        using (var path = RoundedRect(doc, 10))
        {
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }

        int lineY = doc.Top + doc.Height / 4;
        for (int i = 0; i < 3; i++)
        {
            int y = lineY + i * Math.Max(10, iconSize / 10);
            e.Graphics.DrawLine(accentPen, doc.Left + 12, y, doc.Right - 12, y);
        }

        e.Graphics.FillEllipse(accentBrush, doc.Right - 13, doc.Bottom - 13, 20, 20);
        TextRenderer.DrawText(e.Graphics, "+", AppTheme.Fonts.Body(FontStyle.Bold), new Rectangle(doc.Right - 13, doc.Bottom - 15, 20, 22), AppTheme.OnPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private void LayoutChildren()
    {
        int contentW = Math.Min(520, Math.Max(240, Width - AppTheme.SpaceXL * 2));
        int x = Math.Max(AppTheme.SpaceMD, (Width - contentW) / 2);
        int iconSize = Math.Min(112, Math.Max(72, Math.Min(Width, Height) / 5));
        int iconY = Math.Max(24, (Height - iconSize - 128) / 2);
        int y = iconY + iconSize + AppTheme.SpaceMD;

        titleLabel.SetBounds(x, y, contentW, 30);
        messageLabel.SetBounds(x, titleLabel.Bottom + 4, contentW, 48);
        ctaButton.SetBounds((Width - ctaButton.Width) / 2, messageLabel.Bottom + AppTheme.SpaceSM, ctaButton.Width, ctaButton.Height);
    }

    private void ApplyTheme()
    {
        BackColor = AppTheme.Panel;
        titleLabel.BackColor = AppTheme.Panel;
        messageLabel.BackColor = AppTheme.Panel;
        titleLabel.ForeColor = AppTheme.TextDark;
        messageLabel.ForeColor = AppTheme.Muted;
        ctaButton.BackColor = AppTheme.Blue;
        ctaButton.ForeColor = AppTheme.OnPrimary;
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        => AppTheme.RoundedRect(bounds, radius);
}

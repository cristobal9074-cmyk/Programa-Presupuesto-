using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Constructores de UI que replican el prototipo HTML Qubi Cost Electrical.
/// </summary>
internal static class QBuilder
{
    // ─── Colors ────────────────────────────────────────────────────────────────
    public static Color Canvas  => AppTheme.Qubi.Canvas;
    public static Color White   => AppTheme.OnPrimary;
    public static Color Line    => AppTheme.Qubi.ContextBorder;
    public static Color Muted   => AppTheme.Qubi.MutedText;
    public static Color Ink     => AppTheme.Qubi.PageTitle;
    public static Color Ink2    => AppTheme.Qubi.BodyText;
    public static Color Blue    => AppTheme.Qubi.Blue;
    public static Color Green   => AppTheme.Green;
    public static Color Amber   => AppTheme.Amber;
    public static Color Red     => AppTheme.Red;

    // ─── Fonts ─────────────────────────────────────────────────────────────────
    public static Font FontMono20 => new Font("JetBrains Mono", 14f, FontStyle.Bold); // kpi-value
    public static Font FontMono12 => new Font("JetBrains Mono", 9f,  FontStyle.Bold); // metric strong
    public static Font FontLabel  => new Font("Segoe UI", 6.5f, FontStyle.Bold);       // 9px label uppercase
    public static Font FontMeta   => new Font("Segoe UI", 6.5f, FontStyle.Regular);    // 9px meta
    public static Font FontBody   => new Font("Segoe UI", 8f,   FontStyle.Regular);    // body
    public static Font FontBodyB  => new Font("Segoe UI", 8f,   FontStyle.Bold);
    public static Font FontTitle  => new Font("Segoe UI", 15f,  FontStyle.Bold);       // h1
    public static Font FontH3     => new Font("Segoe UI", 8.5f, FontStyle.Bold);       // card-header h3
    public static Font FontSmall  => new Font("Segoe UI", 6f,   FontStyle.Regular);    // 8px

    // ─── Constants ─────────────────────────────────────────────────────────────
    public const int Radius    = 14;   // --radius
    public const int RadiusSm  = 9;    // --radius-sm
    public const int RadiusPill= 12;   // status pill

    // ── Root scrollable page ───────────────────────────────────────────────────
    public static Panel PageRoot()
    {
        var p = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Canvas,
            AutoScroll = true,
            Padding = new Padding(22, 20, 22, 40)
        };
        return p;
    }

    // ── View header ────────────────────────────────────────────────────────────
    // HTML: .view-header { display:flex; align-items:flex-start; justify-content:space-between; margin-bottom:16px }
    //       h1 { font-size:20px; font-weight:700 }  p { font-size:11px; color:muted }
    public static Control ViewHeader(string h1, string subtitle, params Control[] actions)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 56,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 16)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var left = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var lblH1 = new Label
        {
            Text = h1,
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = Ink,
            AutoSize = true,
            Dock = DockStyle.Top
        };
        var lblSub = new Label
        {
            Text = subtitle,
            Font = new Font("Segoe UI", 8f),
            ForeColor = Muted,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(0, 2, 0, 0)
        };
        left.Controls.Add(lblSub);
        left.Controls.Add(lblH1);

        var right = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 10, 0, 0)
        };
        foreach (var a in actions)
            right.Controls.Add(a);

        panel.Controls.Add(left, 0, 0);
        panel.Controls.Add(right, 1, 0);
        return panel;
    }

    // ── Buttons ────────────────────────────────────────────────────────────────
    public static Button PrimaryBtn(string text, Action? onClick = null)
    {
        var b = new Button
        {
            Text = text,
            Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
            ForeColor = AppTheme.OnPrimary,
            BackColor = Blue,
            FlatStyle = FlatStyle.Flat,
            Height = 30,
            Width = MeasureButtonWidth(text) + 20,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 0, 0)
        };
        b.FlatAppearance.BorderSize = 0;
        if (onClick != null) b.Click += (_, _) => onClick();
        return b;
    }

    public static Button SecondaryBtn(string text, Action? onClick = null)
    {
        var b = new Button
        {
            Text = text,
            Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(0x33, 0x4A, 0x62),
            BackColor = AppTheme.Panel,
            FlatStyle = FlatStyle.Flat,
            Height = 30,
            Width = MeasureButtonWidth(text) + 20,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 0, 0)
        };
        b.FlatAppearance.BorderColor = Line;
        b.FlatAppearance.BorderSize = 1;
        if (onClick != null) b.Click += (_, _) => onClick();
        return b;
    }

    public static Button GhostBtn(string text, Action? onClick = null)
    {
        var b = new Button
        {
            Text = text,
            Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(0x4D, 0x62, 0x78),
            BackColor = Color.FromArgb(0xF2, 0xF5, 0xF9),
            FlatStyle = FlatStyle.Flat,
            Height = 30,
            Width = MeasureButtonWidth(text) + 20,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 0, 0)
        };
        b.FlatAppearance.BorderSize = 0;
        if (onClick != null) b.Click += (_, _) => onClick();
        return b;
    }

    // ── Status pill ────────────────────────────────────────────────────────────
    public enum PillKind { Ok, Warn, Bad, Info, Neutral }

    public static Control StatusPill(string text, PillKind kind)
    {
        (Color bg, Color fg) = kind switch
        {
            PillKind.Ok      => (Color.FromArgb(0xEA, 0xF8, 0xEF), Color.FromArgb(0x15, 0x80, 0x3D)),
            PillKind.Warn    => (Color.FromArgb(0xFF, 0xF5, 0xDD), Color.FromArgb(0xB4, 0x53, 0x09)),
            PillKind.Bad     => (Color.FromArgb(0xFF, 0xF0, 0xF0), Color.FromArgb(0xC2, 0x41, 0x41)),
            PillKind.Info    => (Color.FromArgb(0xEA, 0xF1, 0xFF), Color.FromArgb(0x2E, 0x62, 0xCD)),
            PillKind.Neutral => (Color.FromArgb(0xEE, 0xF2, 0xF6), Color.FromArgb(0x64, 0x74, 0x8B)),
            _                => (Color.FromArgb(0xEE, 0xF2, 0xF6), Color.FromArgb(0x64, 0x74, 0x8B))
        };
        var pill = new SmoothPanel
        {
            Height = 22,
            Width = TextRenderer.MeasureText(text, new Font("Segoe UI", 6.5f, FontStyle.Bold)).Width + 20,
            BackColor = Color.Transparent,
            Margin = new Padding(4, 4, 0, 0)
        };
        var captured = (bg, fg, text);
        pill.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, pill.Width - 1, pill.Height - 1), RadiusPill);
            using var fill = new SolidBrush(captured.bg);
            e.Graphics.FillPath(fill, path);
            // dot
            using var dotBrush = new SolidBrush(captured.fg);
            e.Graphics.FillEllipse(dotBrush, 6, (pill.Height - 5) / 2, 5, 5);
            using var sf = new StringFormat { LineAlignment = StringAlignment.Center };
            using var textBrush = new SolidBrush(captured.fg);
            e.Graphics.DrawString(captured.text, new Font("Segoe UI", 6.5f, FontStyle.Bold),
                textBrush, new RectangleF(15, 0, pill.Width - 15, pill.Height), sf);
        };
        return pill;
    }

    // ── Card (white, border, radius 14) ────────────────────────────────────────
    // HTML: .card { background:#fff; border:1px solid #dfe5ee; border-radius:14px; box-shadow:0 2px 8px rgba(22,34,53,0.025) }
    public static SmoothPanel Card()
    {
        var card = new SmoothPanel { Dock = DockStyle.Fill, BackColor = White, Margin = Padding.Empty };
        card.Resize += (_, _) =>
        {
            if (card.Width < 4 || card.Height < 4) return;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, card.Width, card.Height), Radius);
            card.Region = new Region(path);
        };
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var p = new Pen(Line);
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), Radius);
            e.Graphics.DrawPath(p, path);
        };
        return card;
    }

    // Card with margin for grid layouts
    public static SmoothPanel CardMargin(Padding margin)
    {
        var c = Card();
        c.Margin = margin;
        return c;
    }

    // ── Card header ────────────────────────────────────────────────────────────
    // HTML: .card-header { display:flex; align-items:center; justify-content:space-between; padding:14px 16px 10px; border-bottom:1px solid #edf0f5 }
    //       h3 { font-size:11px; font-weight:650 }  span { font-size:9px; color:muted }
    public static Control CardHeader(string title, string subtitle = "")
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = White,
            Padding = new Padding(16, 14, 16, 10),
            Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
        };
        row.Controls.Add(new Label
        {
            Text = title,
            Font = FontH3,
            ForeColor = Ink,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        if (!string.IsNullOrEmpty(subtitle))
            row.Controls.Add(new Label
            {
                Text = subtitle,
                Font = FontSmall,
                ForeColor = Muted,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Right
            }, 1, 0);
        return row;
    }

    // ── KPI card ───────────────────────────────────────────────────────────────
    // HTML: .kpi { padding:16px; position:relative; overflow:hidden }
    //       .kpi-label { font-size:9px; color:muted; font-weight:600; text-transform:uppercase; letter-spacing:.6px }
    //       .kpi-value { font-size:20px; font-weight:800; font-family:JetBrains Mono }
    //       .kpi-meta  { margin-top:6px; font-size:9px; color:#7b8b9e }
    public static Control KpiCard(string label, string value, string meta, bool positive = false, bool negative = false)
    {
        var card = Card();
        card.Padding = new Padding(16);

        var inner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));

        inner.Controls.Add(new Label
        {
            Text = label.ToUpperInvariant(),
            Font = new Font("Segoe UI", 6.5f, FontStyle.Bold),
            ForeColor = Muted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
            AutoEllipsis = true
        }, 0, 0);

        inner.Controls.Add(new Label
        {
            Text = value,
            Font = FontMono20,
            ForeColor = Ink,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 1);

        inner.Controls.Add(new Label
        {
            Text = meta,
            Font = new Font("Segoe UI", 6.5f),
            ForeColor = positive ? Color.FromArgb(0x15, 0x80, 0x3D) : (negative ? Color.FromArgb(0xC2, 0x41, 0x41) : Color.FromArgb(0x7B, 0x8B, 0x9E)),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        }, 0, 2);

        card.Controls.Add(inner);
        return card;
    }

    // ── Metric strip ───────────────────────────────────────────────────────────
    // HTML: .metric-strip { display:grid; grid-template-columns:repeat(4,1fr); border-top:1px solid #dfe5ee }
    //       .metric-cell { padding:12px 14px; border-right:1px solid #dfe5ee }
    public static Control MetricStrip(params (string label, string value, bool negative)[] cells)
    {
        var strip = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 50,
            ColumnCount = cells.Length,
            RowCount = 1,
            BackColor = White,
            Margin = Padding.Empty
        };
        for (int i = 0; i < cells.Length; i++)
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / cells.Length));
        strip.Paint += (_, e) =>
        {
            using var pen = new Pen(Line);
            e.Graphics.DrawLine(pen, 0, 0, strip.Width, 0);
        };
        for (int i = 0; i < cells.Length; i++)
        {
            int idx = i;
            bool isLast = i == cells.Length - 1;
            var cell = new Panel { Dock = DockStyle.Fill, BackColor = White, Padding = new Padding(14, 10, 14, 10) };
            if (!isLast)
            {
                cell.Paint += (_, e) =>
                {
                    using var pen = new Pen(Line);
                    e.Graphics.DrawLine(pen, cell.Width - 1, 0, cell.Width - 1, cell.Height);
                };
            }
            var lbl = new Label { Text = cells[idx].label, Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Top, Height = 14, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            var val = new Label { Text = cells[idx].value, Font = FontBodyB, ForeColor = cells[idx].negative ? Color.FromArgb(0xC2, 0x41, 0x41) : Ink, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            cell.Controls.Add(val);
            cell.Controls.Add(lbl);
            strip.Controls.Add(cell, i, 0);
        }
        return strip;
    }

    // ── Toolbar ────────────────────────────────────────────────────────────────
    // HTML: .toolbar { display:flex; align-items:center; gap:6px; background:#fff; border:1px solid #dfe5ee; border-radius:14px; padding:8px; margin-bottom:10px }
    public static Panel Toolbar(params Control[] items)
    {
        var bar = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = White,
            Padding = new Padding(8),
            Margin = new Padding(0, 0, 0, 10)
        };
        bar.Resize += (_, _) =>
        {
            if (bar.Width < 4) return;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, bar.Width, bar.Height), Radius);
            bar.Region = new Region(path);
        };
        bar.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Line);
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, bar.Width - 1, bar.Height - 1), Radius);
            e.Graphics.DrawPath(pen, path);
        };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };
        foreach (var item in items)
        {
            item.Margin = new Padding(0, 0, 4, 0);
            flow.Controls.Add(item);
        }
        bar.Controls.Add(flow);
        return bar;
    }

    // Toolbar divider
    public static Control ToolbarDivider()
    {
        var div = new Panel { Width = 1, Height = 20, BackColor = Line, Margin = new Padding(4, 5, 4, 5) };
        return div;
    }

    // Toolbar search field
    public static (Panel container, TextBox input) ToolbarSearch(string placeholder)
    {
        var box = new SmoothPanel
        {
            Width = 220,
            Height = 30,
            BackColor = Color.FromArgb(0xF9, 0xFA, 0xFC),
            Margin = new Padding(0, 0, 0, 0)
        };
        box.Resize += (_, _) =>
        {
            if (box.Width < 4) return;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, box.Width, box.Height), RadiusSm);
            box.Region = new Region(path);
        };
        box.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Line);
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, box.Width - 1, box.Height - 1), RadiusSm);
            e.Graphics.DrawPath(pen, path);
        };
        var txt = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(0xF9, 0xFA, 0xFC),
            Font = FontBody,
            ForeColor = Ink,
            PlaceholderText = placeholder,
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 0, 6, 0)
        };
        box.Controls.Add(txt);
        return (box, txt);
    }

    // ── Workflow stepper ───────────────────────────────────────────────────────
    // HTML: .workflow { display:grid; grid-template-columns:repeat(5,1fr); padding:16px }
    //       .step.done .step-num { background:blue; color:#fff }
    //       .step.current .step-num { background:#fff; color:blue; border:2px solid blue; box-shadow:0 0 0 4px #e8f0ff }
    public static Control Stepper(params (string label, string sub, bool done, bool current)[] steps)
    {
        var flow = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(16) };
        var tbl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = steps.Length,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        for (int i = 0; i < steps.Length; i++)
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / steps.Length));

        for (int i = 0; i < steps.Length; i++)
        {
            var s = steps[i];
            int idx = i;
            bool isLast = i == steps.Length - 1;

            var col = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, 2, 0, 2) };

            // connector line is drawn over the top
            var numPanel = new SmoothPanel
            {
                Width = 22,
                Height = 22,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 6)
            };
            var cap = s;
            numPanel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color bgC = cap.done ? Blue : (cap.current ? AppTheme.Panel : Color.FromArgb(0xEE, 0xF2, 0xF7));
                Color fgC = cap.done ? AppTheme.OnPrimary : (cap.current ? Blue : Color.FromArgb(0x7B, 0x87, 0x97));
                var rect = new Rectangle(0, 0, numPanel.Width - 1, numPanel.Height - 1);
                using var fill = new SolidBrush(bgC);
                e.Graphics.FillEllipse(fill, rect);
                if (cap.current)
                {
                    using var glow = new Pen(Color.FromArgb(80, Blue), 4);
                    e.Graphics.DrawEllipse(glow, -2, -2, numPanel.Width + 3, numPanel.Height + 3);
                    using var border = new Pen(Blue, 2);
                    e.Graphics.DrawEllipse(border, 1, 1, numPanel.Width - 3, numPanel.Height - 3);
                }
                string numText = cap.done ? "✓" : (idx + 1).ToString();
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var textBrush = new SolidBrush(fgC);
                e.Graphics.DrawString(numText, new Font("Segoe UI", 6.5f, FontStyle.Bold), textBrush, new RectangleF(0, 0, numPanel.Width, numPanel.Height), sf);
            };

            var lbl = new Label { Text = s.label, Font = FontBodyB, ForeColor = Ink, AutoSize = true, Dock = DockStyle.Top };
            var sub = new Label { Text = s.sub, Font = FontSmall, ForeColor = Muted, AutoSize = true, Dock = DockStyle.Top };

            col.Controls.Add(sub);
            col.Controls.Add(lbl);
            col.Controls.Add(numPanel);
            tbl.Controls.Add(col, i, 0);
        }

        flow.Controls.Add(tbl);
        return flow;
    }

    // ── Alert row ──────────────────────────────────────────────────────────────
    // HTML: .alert-row { display:grid; grid-template-columns:26px 1fr auto; padding:10px 0; border-bottom:1px solid #edf0f5 }
    public static Control AlertRow(string title, string sub, string count, PillKind kind)
    {
        (Color bg, Color fg) = kind switch
        {
            PillKind.Bad  => (Color.FromArgb(30, 220, 38, 38),  Color.FromArgb(0xC2, 0x41, 0x41)),
            PillKind.Warn => (Color.FromArgb(30, 217, 119, 6),  Color.FromArgb(0xB4, 0x53, 0x09)),
            PillKind.Info => (Color.FromArgb(30, 37, 99, 235),  Color.FromArgb(0x4B, 0x8D, 0xF7)),
            _             => (Color.FromArgb(30, 100, 116, 139), Color.FromArgb(0x64, 0x74, 0x8B))
        };
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(14, 10, 14, 10)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
        row.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
        };

        var icon = new SmoothPanel { Width = 24, Height = 24, BackColor = Color.Transparent, Margin = new Padding(0, 0, 8, 0) };
        var capColors = (bg, fg);
        icon.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(capColors.bg);
            GraphicsExt.FillRoundedRectangle(e.Graphics, fill, new Rectangle(0, 0, 23, 23), 6);
            using var textBrush = new SolidBrush(capColors.fg);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            e.Graphics.DrawString("!", new Font("Segoe UI", 9f, FontStyle.Bold), textBrush, new RectangleF(0, 0, 24, 24), sf);
        };

        var copy = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        copy.Controls.Add(new Label { Text = sub, Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Bottom, Height = 14, AutoEllipsis = true });
        copy.Controls.Add(new Label { Text = title, Font = FontBodyB, ForeColor = Ink2, Dock = DockStyle.Top, Height = 16, AutoEllipsis = true });

        var countLbl = new Label { Text = count, Font = FontBodyB, ForeColor = Color.FromArgb(0x52, 0x65, 0x7B), TextAlign = ContentAlignment.MiddleRight, Dock = DockStyle.Fill };

        row.Controls.Add(icon, 0, 0);
        row.Controls.Add(copy, 1, 0);
        row.Controls.Add(countLbl, 2, 0);
        return row;
    }

    // ── Score ring (revision page) ─────────────────────────────────────────────
    // HTML: .score-ring { width:80px; height:80px; border-radius:50%; background:conic-gradient }
    public static Control ScoreCard(decimal pct, string title, string sub)
    {
        var card = Card();
        var flow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(18)
        };
        flow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        flow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var ring = new SmoothPanel { Width = 80, Height = 80, BackColor = Color.Transparent, Margin = new Padding(0, 4, 14, 0) };
        var capPct = pct;
        Color ringColor = pct >= 85m ? Color.FromArgb(0x2D, 0x72, 0xEF) : (pct >= 60m ? AppTheme.Amber : AppTheme.Red);
        ring.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float angle = (float)(capPct * 3.6m);
            // bg arc
            using var bgPen = new Pen(Color.FromArgb(0xE8, 0xEC, 0xF3), 10);
            bgPen.StartCap = bgPen.EndCap = LineCap.Round;
            e.Graphics.DrawArc(bgPen, 10, 10, 60, 60, -90, 360);
            // fill arc
            using var fgPen = new Pen(ringColor, 10);
            fgPen.StartCap = fgPen.EndCap = LineCap.Round;
            e.Graphics.DrawArc(fgPen, 10, 10, 60, 60, -90, angle);
            // center text
            string text = $"{(int)capPct}%";
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var br = new SolidBrush(Ink);
            e.Graphics.DrawString(text, new Font("JetBrains Mono", 11f, FontStyle.Bold), br, new RectangleF(0, 0, 80, 80), sf);
        };

        var copy = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, 8, 0, 0) };
        copy.Controls.Add(new Label { Text = sub, Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 0) });
        copy.Controls.Add(new Label { Text = title, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Top, AutoSize = true });

        flow.Controls.Add(ring, 0, 0);
        flow.Controls.Add(copy, 1, 0);
        card.Controls.Add(flow);
        return card;
    }

    // ── Blocker row ────────────────────────────────────────────────────────────
    // HTML: .blocker { display:flex; align-items:center; gap:8px; padding:10px 12px; border:1px solid #f1d5d5; background:#fff7f7; border-radius:9px; margin-bottom:7px }
    public static Control Blocker(string title, string sub, string btnText, Action? onBtn = null)
    {
        var row = new SmoothPanel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = Color.FromArgb(0xFF, 0xF7, 0xF7),
            Margin = new Padding(0, 0, 0, 7)
        };
        row.Resize += (_, _) =>
        {
            if (row.Width < 4) return;
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, row.Width, row.Height), RadiusSm);
            row.Region = new Region(path);
        };
        row.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.FromArgb(0xF1, 0xD5, 0xD5));
            using var path = AppTheme.RoundedRect(new Rectangle(0, 0, row.Width - 1, row.Height - 1), RadiusSm);
            e.Graphics.DrawPath(pen, path);
        };

        var tbl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(12, 10, 12, 10)
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var copy = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        copy.Controls.Add(new Label { Text = sub, Font = FontSmall, ForeColor = Color.FromArgb(0x7D, 0x59, 0x60), Dock = DockStyle.Bottom, Height = 13 });
        copy.Controls.Add(new Label { Text = title, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Top, Height = 16 });

        var btn = new Button
        {
            Text = btnText,
            Font = new Font("Segoe UI", 6.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(0xB1, 0x3C, 0x3C),
            BackColor = AppTheme.Panel,
            FlatStyle = FlatStyle.Flat,
            Height = 26,
            AutoSize = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 3, 0, 3)
        };
        btn.FlatAppearance.BorderColor = Color.FromArgb(0xED, 0xCD, 0xCD);
        if (onBtn != null) btn.Click += (_, _) => onBtn();

        tbl.Controls.Add(copy, 0, 0);
        tbl.Controls.Add(btn, 1, 0);
        row.Controls.Add(tbl);
        return row;
    }

    // ── Check row ──────────────────────────────────────────────────────────────
    public static Control CheckRow(string title, string sub, bool done, string pillText, PillKind pillKind)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(14, 9, 14, 9)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
        };

        var icon = new SmoothPanel { Width = 22, Height = 22, BackColor = Color.Transparent };
        (Color iconBg, Color iconFg) = done
            ? (Color.FromArgb(0xE8, 0xF7, 0xEE), Color.FromArgb(0x16, 0x81, 0x43))
            : (Color.FromArgb(0xFF, 0xF4, 0xDC), Color.FromArgb(0xA9, 0x64, 0x0B));
        var capDone = done;
        var capColors = (iconBg, iconFg);
        icon.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(capColors.iconBg);
            e.Graphics.FillEllipse(fill, 0, 0, 21, 21);
            string txt = capDone ? "✓" : "!";
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var br = new SolidBrush(capColors.iconFg);
            e.Graphics.DrawString(txt, new Font("Segoe UI", 6.5f, FontStyle.Bold), br, new RectangleF(0, 0, 22, 22), sf);
        };

        var copy = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        copy.Controls.Add(new Label { Text = sub, Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Bottom, Height = 13 });
        copy.Controls.Add(new Label { Text = title, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Top, Height = 16 });

        row.Controls.Add(icon, 0, 0);
        row.Controls.Add(copy, 1, 0);
        row.Controls.Add(StatusPill(pillText, pillKind), 2, 0);
        return row;
    }

    // ── Export card ────────────────────────────────────────────────────────────
    // HTML: .export-card { padding:16px; position:relative; min-height:150px }
    //       .export-icon { width:36px; height:36px; border-radius:10px }
    public static Control ExportCard(string iconLabel, string title, string desc, string btnText, Color iconBg, Color iconFg, Action? onBtn = null)
    {
        var card = Card();
        card.Margin = Padding.Empty;
        card.Padding = new Padding(16);

        var icon = new SmoothPanel { Width = 36, Height = 36, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 12) };
        var capIcon = (iconBg, iconFg, iconLabel);
        icon.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(capIcon.iconBg);
            GraphicsExt.FillRoundedRectangle(e.Graphics, fill, new Rectangle(0, 0, 35, 35), 10);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var br = new SolidBrush(capIcon.iconFg);
            e.Graphics.DrawString(capIcon.iconLabel, new Font("Segoe UI", 8f, FontStyle.Bold), br, new RectangleF(0, 0, 36, 36), sf);
        };

        var lblTitle = new Label { Text = title, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Ink, Dock = DockStyle.Top, Height = 22, AutoEllipsis = true };
        var lblDesc  = new Label { Text = desc,  Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Top, AutoSize = false, Height = 40, AutoEllipsis = true };
        var btn = SecondaryBtn(btnText, onBtn);
        btn.Dock = DockStyle.Bottom;
        btn.Margin = new Padding(0, 8, 0, 0);

        var inner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        inner.Controls.Add(icon, 0, 0);
        inner.Controls.Add(lblTitle, 0, 1);
        inner.Controls.Add(lblDesc, 0, 2);
        inner.Controls.Add(btn, 0, 3);

        card.Controls.Add(inner);
        return card;
    }

    // ── Catalog stat card ──────────────────────────────────────────────────────
    // HTML: .catalog-stat { .round (36x36 icon bg) + strong + span }
    public static Control CatalogStatCard(string value, string title, string sub)
    {
        var card = Card();
        card.Padding = new Padding(16);

        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var round = new SmoothPanel { Width = 40, Height = 40, BackColor = Color.Transparent, Margin = new Padding(0, 4, 12, 0) };
        var capVal = value;
        round.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var fill = new SolidBrush(Color.FromArgb(0xED, 0xF4, 0xFF));
            GraphicsExt.FillRoundedRectangle(e.Graphics, fill, new Rectangle(0, 0, 39, 39), 8);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var br = new SolidBrush(Color.FromArgb(0x2C, 0x64, 0xD6));
            e.Graphics.DrawString(capVal, new Font("Segoe UI", capVal.Length > 4 ? 7f : 10f, FontStyle.Bold), br, new RectangleF(0, 0, 40, 40), sf);
        };

        var copy = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, 6, 0, 0) };
        copy.Controls.Add(new Label { Text = sub, Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Bottom, Height = 13 });
        copy.Controls.Add(new Label { Text = title, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Top, Height = 18 });

        row.Controls.Add(round, 0, 0);
        row.Controls.Add(copy, 1, 0);
        card.Controls.Add(row);
        return card;
    }

    // ── Version row ────────────────────────────────────────────────────────────
    // HTML: .version-row { display:grid; grid-template-columns:56px 1.5fr 1fr 1fr 1fr auto; align-items:center; gap:10px; padding:12px 14px }
    public static Control VersionRow(string tag, string title, string sub, string total, string margin, string estado, string fecha, bool isHeader = false)
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = isHeader ? Color.FromArgb(0xF7, 0xF9, 0xFC) : White,
            Padding = new Padding(14, 12, 14, 12)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15F));
        row.Paint += (_, e) =>
        {
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
        };

        if (!isHeader)
        {
            var tagPanel = new SmoothPanel { Width = 46, Height = 30, BackColor = Color.Transparent };
            var capTag = tag;
            tagPanel.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var fill = new SolidBrush(Color.FromArgb(0xED, 0xF3, 0xFF));
                GraphicsExt.FillRoundedRectangle(e.Graphics, fill, new Rectangle(0, 0, 45, 29), 6);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var br = new SolidBrush(Color.FromArgb(0x2B, 0x63, 0xD2));
                e.Graphics.DrawString(capTag, new Font("Segoe UI", 7f, FontStyle.Bold), br, new RectangleF(0, 0, 46, 30), sf);
            };
            row.Controls.Add(tagPanel, 0, 0);

            var copy = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            copy.Controls.Add(new Label { Text = sub, Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Bottom, Height = 13 });
            copy.Controls.Add(new Label { Text = title, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Top, Height = 16 });
            row.Controls.Add(copy, 1, 0);
        }
        else
        {
            row.Controls.Add(new Label { Text = "", Dock = DockStyle.Fill }, 0, 0);
            row.Controls.Add(new Label { Text = title, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Fill }, 1, 0);
        }

        row.Controls.Add(new Label { Text = total,  Font = isHeader ? FontBodyB : FontBodyB, ForeColor = Ink, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 0);
        row.Controls.Add(new Label { Text = margin, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 3, 0);

        if (!isHeader)
            row.Controls.Add(StatusPill(estado, EstadoPillKind(estado)), 4, 0);
        else
            row.Controls.Add(new Label { Text = estado, Font = FontBodyB, ForeColor = Ink, Dock = DockStyle.Fill }, 4, 0);

        row.Controls.Add(new Label { Text = fecha, Font = FontSmall, ForeColor = Muted, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 5, 0);
        return row;
    }

    private static PillKind EstadoPillKind(string estado) => estado.ToLowerInvariant() switch
    {
        "activa" or "actual" or "aprobada" => PillKind.Info,
        "congelada" or "oficial" => PillKind.Ok,
        "rechazada" => PillKind.Bad,
        "archivada" => PillKind.Neutral,
        _ => PillKind.Neutral
    };

    // ── Grid helper (n columns, equal width) ───────────────────────────────────
    public static TableLayoutPanel Grid(int cols, params Control[] cells)
    {
        var tbl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = cols,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        for (int i = 0; i < cols; i++)
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / cols));
        tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        int col = 0;
        foreach (var c in cells)
        {
            c.Margin = col < cells.Length - 1 ? new Padding(0, 0, 14, 0) : Padding.Empty;
            tbl.Controls.Add(c, col % cols, col / cols);
            col++;
        }
        return tbl;
    }

    // ── Helper: measure button width ───────────────────────────────────────────
    private static int MeasureButtonWidth(string text)
    {
        return TextRenderer.MeasureText(text, new Font("Segoe UI", 7.5f, FontStyle.Bold)).Width;
    }
}

// Extension method for Graphics
internal static class GraphicsExt
{
    public static void FillRoundedRectangle(this Graphics g, Brush brush, Rectangle rect, int radius)
    {
        using var path = AppTheme.RoundedRect(rect, radius);
        g.FillPath(brush, path);
    }
}

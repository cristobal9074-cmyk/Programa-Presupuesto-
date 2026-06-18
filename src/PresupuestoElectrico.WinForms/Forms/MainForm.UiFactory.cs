using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private Panel CleanCard(string title, string subtitle = "")
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };
        p.Paint += (_, e) =>
        {
            DrawCleanCard(p, e.Graphics);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };

        var lbl = new Label
        {
            Text = title,
            Location = new Point(18, 14),
            AutoSize = false,
            Size = new Size(320, 22),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            AutoEllipsis = true
        };
        p.Controls.Add(lbl);

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle,
                Location = new Point(18, 36),
                AutoSize = false,
                Size = new Size(320, 18),
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted,
                BackColor = AppTheme.Panel,
                AutoEllipsis = true
            };
            p.Controls.Add(sub);
            p.Resize += (_, _) =>
            {
                lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
                sub.Width = Math.Max(80, p.ClientSize.Width - 36);
            };
        }
        else
        {
            p.Resize += (_, _) => lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
        }

        return p;
    }

    private Panel Card(string title, string subtitle = "")
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(AppTheme.SpaceSM),
            Padding = AppTheme.Pad(14, 56, 14, 14),
            BackColor = AppTheme.Panel
        };
        p.Paint += (_, e) =>
        {
            DrawCard(p, e.Graphics);
            using var pen = new Pen(AppTheme.BorderSoft);
            e.Graphics.DrawLine(pen, 14, 48, Math.Max(14, p.Width - 14), 48);
        };

        var lbl = new Label
        {
            Text = title,
            Location = new Point(18, 14),
            AutoSize = false,
            Size = new Size(320, 22),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            AutoEllipsis = true
        };
        p.Controls.Add(lbl);

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Text = subtitle,
                Location = new Point(18, 36),
                AutoSize = false,
                Size = new Size(320, 18),
                Font = AppTheme.Fonts.BodySmall(),
                ForeColor = AppTheme.Muted,
                AutoEllipsis = true
            };
            p.Controls.Add(sub);
            p.Resize += (_, _) =>
            {
                lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
                sub.Width = Math.Max(80, p.ClientSize.Width - 36);
            };
        }
        else
        {
            p.Resize += (_, _) => lbl.Width = Math.Max(80, p.ClientSize.Width - 36);
        }
        return p;
    }

    private DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderSoft,
            ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            Font = AppTheme.Fonts.Table(),
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };

        g.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersDefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;

        g.DefaultCellStyle.BackColor = AppTheme.Panel;
        g.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        g.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.AlternatingRowsDefaultCellStyle.BackColor = ProfessionalGridAlternateBack();
        g.AlternatingRowsDefaultCellStyle.ForeColor = AppTheme.TextDark;

        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        EnableDoubleBuffer(g);
        InstallProfessionalGridHover(g);
        ApplyLargeGridPerformanceProfile(g);
        ProfessionalUiStyles.ApplyTableGrid(g);
        AppTheme.ApplyGridHeaderTypography(g);
        return g;
    }


    private DataGridView MakeCubicacionGrid(bool gray = false)
    {
        var g = new DataGridView
        {
            BackgroundColor = gray ? AppTheme.DisabledSurface : AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderSoft,
            ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            ScrollBars = ScrollBars.None,
            // Hist.: estilo Excel. Con EditOnKeystrokeOrF2 el usuario navega con flechas
            // entre celdas y empieza a escribir directamente (sin clic ni F2 previos); F2
            // edita el valor existente. Antes (EditOnEnter) había que usar el mouse para
            // volver a entrar a una celda de zona tras moverse con el teclado.
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            StandardTab = false,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };

        g.ColumnHeadersDefaultCellStyle.BackColor = gray ? AppTheme.DisabledSurface : AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.Navy;
        g.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        g.ColumnHeadersDefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;

        g.DefaultCellStyle.BackColor = gray ? AppTheme.DisabledSurface : AppTheme.Panel;
        g.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.Font = AppTheme.Fonts.Table();
        g.DefaultCellStyle.Padding = AppTheme.Pad(6, 2, 6, 2);
        g.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        g.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
        g.AlternatingRowsDefaultCellStyle.BackColor = gray
            ? AppTheme.GridHeaderSoft
            : ProfessionalGridAlternateBack();
        g.AlternatingRowsDefaultCellStyle.ForeColor = AppTheme.TextDark;

        g.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        g.KeyDown += CubicacionGrid_KeyDown;
        g.EditingControlShowing += CubicacionGrid_EditingControlShowing;
        EnableDoubleBuffer(g);
        InstallProfessionalGridHover(g);
        ApplyLargeGridPerformanceProfile(g);
        ProfessionalUiStyles.ApplyExcelGrid(g);
        AppTheme.ApplyGridHeaderTypography(g);
        return g;
    }


    private int ScDpi(int px)
    {
        int dpi = DeviceDpi;
        return dpi == 96 ? px : (int)Math.Round(px * dpi / 96.0);
    }

    private Color ProfessionalGridAlternateBack()
    {
        return AppTheme.IsDarkMode
            ? AppTheme.GridAlt
            : AppTheme.GridAlt;
    }

    private Color ProfessionalGridHoverBack()
    {
        return AppTheme.IsDarkMode
            ? AppTheme.GridHover
            : AppTheme.GridHover;
    }

    private void InstallProfessionalGridHover(DataGridView grid)
    {
        if (grid == null) return;

        var originalColors = new Dictionary<DataGridViewRow, Color>();
        DataGridViewRow? hoveredRow = null;

        void RestoreHover()
        {
            if (hoveredRow != null && !hoveredRow.IsNewRow && originalColors.TryGetValue(hoveredRow, out var original))
            {
                hoveredRow.DefaultCellStyle.BackColor = original;
                originalColors.Remove(hoveredRow);
            }

            hoveredRow = null;
        }

        grid.CellMouseEnter += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= grid.Rows.Count) return;
            var row = grid.Rows[e.RowIndex];
            if (row.IsNewRow || ReferenceEquals(row, hoveredRow)) return;

            RestoreHover();
            hoveredRow = row;
            originalColors[row] = row.DefaultCellStyle.BackColor;
            row.DefaultCellStyle.BackColor = ProfessionalGridHoverBack();
        };

        grid.MouseLeave += (_, _) => RestoreHover();
        grid.RowsRemoved += (_, _) =>
        {
            originalColors.Clear();
            hoveredRow = null;
        };
        grid.Disposed += (_, _) => originalColors.Clear();
    }

    private void ApplyLargeGridPerformanceProfile(DataGridView grid)
    {
        if (grid == null || grid.IsDisposed) return;

        // Hist.: perfil base para grillas grandes. VirtualMode se activa por módulo
        // cuando existe un cache de valores; este perfil elimina autosizing costoso,
        // reduce repaints y mantiene el diseño centralizado en AppTheme.
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        grid.AllowUserToResizeRows = false;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowTemplate.Height = AppTheme.Metrics.GridRowHeight;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        AppTheme.ApplyProfessionalGridTheme(grid);
    }

    private void UpdateGridEmptyState(
        DataGridView grid,
        string key,
        string title,
        string message,
        string ctaText = "",
        Action? ctaAction = null,
        bool forceVisible = false)
    {
        if (grid == null || grid.IsDisposed) return;

        string name = "EmptyState_" + key;
        var panel = grid.Controls.OfType<EmptyStatePanel>().FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.Ordinal));
        if (panel == null)
        {
            panel = new EmptyStatePanel { Name = name, Dock = DockStyle.Fill };
            grid.Controls.Add(panel);
        }

        panel.Configure(title, message, ctaText, ctaAction);

        bool hasDataRows = grid.VirtualMode
            ? grid.RowCount > 0
            : grid.Rows
                .Cast<DataGridViewRow>()
                .Any(row => !row.IsNewRow && row.Cells.Cast<DataGridViewCell>().Any(cell => !string.IsNullOrWhiteSpace(Convert.ToString(cell.Value))));

        panel.Visible = forceVisible || !hasDataRows;
        if (panel.Visible)
        {
            panel.BringToFront();
            try { grid.ClearSelection(); } catch { }
        }
    }


    private void AlignCubicacionGridLayout()
    {
        // Hist.: una sola grilla unificada de cubicación.
        int rowH = AppTheme.Metrics.GridRowHeight;
        int headerH = AppTheme.Metrics.GridHeaderHeight;

        if (gridFixed == null) return;

        gridFixed.Margin = AppTheme.Pad(0);
        gridFixed.Padding = AppTheme.Pad(0);
        gridFixed.BorderStyle = BorderStyle.None;
        gridFixed.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        gridFixed.RowHeadersVisible = false;
        gridFixed.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        gridFixed.RowTemplate.Height = rowH;
        gridFixed.ColumnHeadersVisible = true;
        gridFixed.ColumnHeadersHeight = headerH;
    }

    // ── Superficie de presentación (paleta "Budget") — delegada a BudgetUi ──

    internal static Color BudgetSurface => BudgetUi.Surface;
    internal static Color BudgetCard => BudgetUi.Card;
    internal static Color BudgetCardSoft => BudgetUi.CardSoft;
    internal static Color BudgetLine => BudgetUi.Line;
    internal static Color BudgetInk => BudgetUi.Ink;
    internal static Color BudgetMuted => BudgetUi.Muted;
    internal static Color BudgetBlue => BudgetUi.Blue;

    private TableLayoutPanel BudgetPageShell(int rows, Padding? padding = null) => BudgetUi.PageShell(rows, padding);

    private Panel BudgetPanel(string title, string subtitle = "") => BudgetUi.Panel(title, subtitle);

    private Control BudgetPageHeader(string section, string title, string subtitle, params Button[] buttons)
    {
        var header = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BudgetUi.Card,
            Padding = AppTheme.Pad(16, 10, 16, 10),
            Margin = AppTheme.Pad(6)
        };
        header.Paint += (_, e) => DrawBudgetPanel(header, e.Graphics);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(layout);

        var text = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent,
            Margin = AppTheme.Pad(0)
        };
        text.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        text.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        text.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        text.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = section.ToUpperInvariant(),
            ForeColor = BudgetUi.Blue,
            Font = AppTheme.Fonts.Micro(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 0);
        text.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            ForeColor = BudgetUi.Ink,
            Font = AppTheme.Fonts.TitleSmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        }, 0, 1);
        text.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = subtitle,
            ForeColor = BudgetUi.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        }, 0, 2);
        layout.Controls.Add(text, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Padding = AppTheme.Pad(0, 10, 0, 0),
            Margin = AppTheme.Pad(0)
        };
        foreach (var button in buttons)
            actions.Controls.Add(button);
        layout.Controls.Add(actions, 1, 0);

        return header;
    }

    private Control BudgetKpi(string title, string value, string subtitle, Color accent)
        => BudgetUi.Kpi(title, value, subtitle, accent);

    private Control BudgetInfoPair(string label, string value)
        => BudgetUi.InfoPair(label, value);

    private Button BudgetQuickButton(string text, Action action, bool primary = false, int width = 128)
        => BudgetUi.QuickButton(text, action, primary, width);

    private void DrawBudgetPanel(Control control, Graphics graphics)
    {
        using var border = new Pen(BudgetUi.Line);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 12);
        using var fill = new SolidBrush(control.BackColor);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
    }

    private void DrawBudgetSoftBox(Control control, Graphics graphics)
    {
        using var border = new Pen(BudgetUi.SoftBorder);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 10);
        using var fill = new SolidBrush(control.BackColor);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
    }
}

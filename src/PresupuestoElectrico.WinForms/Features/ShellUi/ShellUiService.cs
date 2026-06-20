using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ShellUiService
{
    private readonly IProjectLifecycleShell _shell;
    private readonly HashSet<IntPtr> _readableLayoutAppliedHandles = new();

    internal ShellUiService(IProjectLifecycleShell shell) => _shell = shell;

    internal void SafeBeginInvoke(Action action, Control? owner = null)
    {
        if (action == null) return;

        Control target = owner ?? _shell.ShellForm;
        if (target.IsDisposed || target.Disposing) return;

        void RunSafely()
        {
            if (target.IsDisposed || target.Disposing) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                _shell.ShellPresentation.ReportHandledException(ex, "Ejecución diferida de interfaz", showUser: false);
            }
        }

        try
        {
            if (target.IsHandleCreated)
            {
                target.BeginInvoke((Action)RunSafely);
                return;
            }

            EventHandler? handler = null;
            handler = (_, _) =>
            {
                target.HandleCreated -= handler;
                if (target.IsDisposed || target.Disposing) return;

                try
                {
                    target.BeginInvoke((Action)RunSafely);
                }
                catch
                {
                    RunSafely();
                }
            };

            target.HandleCreated += handler;
        }
        catch
        {
            RunSafely();
        }
    }

    internal void InstallReadableTextLayoutGuard()
    {
        Application.Idle += (_, _) => ApplyReadableTextLayoutToOpenDialogs();
    }

    private void ApplyReadableTextLayoutToOpenDialogs()
    {
        try
        {
            foreach (Form form in Application.OpenForms.Cast<Form>().ToArray())
            {
                if (form == _shell.ShellForm) continue;
                if (!form.IsHandleCreated || form.IsDisposed) continue;
                if (!_readableLayoutAppliedHandles.Add(form.Handle)) continue;

                ApplyReadableTextLayoutTo(form);

                if (AppTheme.IsDarkMode)
                {
                    if (_shell.ShellPresentation.IsHardcodedLight(form.BackColor)) form.BackColor = AppTheme.Bg;
                    _shell.ShellPresentation.ApplyCurrentVisualTheme(form);
                }

                form.PerformLayout();
            }
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Ajuste visual de ventanas emergentes", showUser: false);
        }
    }

    internal void ApplyReadableTextLayout()
    {
        try
        {
            if (_shell.ShellLayout.Workspace != null && !_shell.ShellLayout.Workspace.IsDisposed)
                ApplyReadableTextLayoutTo(_shell.ShellLayout.Workspace);

            if (_shell.ShellLayout.Header != null && !_shell.ShellLayout.Header.IsDisposed)
                ApplyReadableTextLayoutTo(_shell.ShellLayout.Header);

            if (_shell.ShellLayout.Toolbar != null && !_shell.ShellLayout.Toolbar.IsDisposed)
                ApplyReadableTextLayoutTo(_shell.ShellLayout.Toolbar);

            if (_shell.ShellLayout.ModernStatusBar != null && !_shell.ShellLayout.ModernStatusBar.IsDisposed)
                ApplyReadableTextLayoutTo(_shell.ShellLayout.ModernStatusBar);

            if (string.Equals(_shell.ShellState.CurrentPage, "Cubicacion", StringComparison.OrdinalIgnoreCase))
                ApplyCubicacionReadableLayout();
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Ajuste visual de textos", showUser: false);
        }
    }

    internal static void ApplyReadableTextLayoutTo(Control root)
    {
        root.SuspendLayout();
        try
        {
            AppTheme.ApplyDesignSystem(root);
            AppTheme.NormalizeUnsupportedTransparentBackColors(root);

            var controls = EnumerateControls(root).ToList();

            foreach (var control in controls)
                ConfigureReadableControl(control);

            foreach (var table in controls.OfType<TableLayoutPanel>())
            {
                NormalizeTableColumns(table);
                NormalizeTableRows(table);
            }

            foreach (var grid in controls.OfType<DataGridView>())
                NormalizeReadableGrid(grid);
        }
        finally
        {
            root.ResumeLayout(true);
        }
    }

    private static IEnumerable<Control> EnumerateControls(Control root)
    {
        yield return root;

        foreach (Control child in root.Controls)
        {
            foreach (var nested in EnumerateControls(child))
                yield return nested;
        }
    }

    private static void ConfigureReadableControl(Control control)
    {
        if (control is StatusPill)
            return;

        if (control is GroupBox gb)
        {
            if (!string.IsNullOrWhiteSpace(gb.Text))
            {
                gb.Text = AppTheme.ToDisplaySentenceCase(gb.Text);
            }
        }

        if (control is Label label)
        {
            if (!string.IsNullOrWhiteSpace(label.Text))
            {
                label.Text = AppTheme.ToDisplaySentenceCase(label.Text);
            }
            label.UseMnemonic = false;

            bool compactChromeLabel = label.Parent is FlowLayoutPanel ||
                string.Equals(label.Name, "lblTitleBarProject", StringComparison.OrdinalIgnoreCase);

            if (!label.AutoSize)
                label.AutoEllipsis = compactChromeLabel;

            int textHeight = TextRenderer.MeasureText("Áy", label.Font).Height;
            int minLabelHeight = Math.Max(24, textHeight + 8);

            if (label.Dock is DockStyle.Top or DockStyle.Bottom && label.Height > 0 && label.Height < minLabelHeight)
                label.Height = minLabelHeight;

            if (label.Dock == DockStyle.Fill)
                label.Margin = ExpandPadding(label.Margin, 0, 2, 0, 2);

            return;
        }

        if (control is MaterialTextBox mtb)
        {
            mtb.Font = EnsureMinimumFont(mtb.Font, AppTheme.Fonts.Body().SizeInPoints);
            int mtbMinHeight = AppTheme.Scale(mtb.Multiline ? AppTheme.Metrics.MultilineInputHeight : AppTheme.Metrics.InputHeight, mtb);
            mtb.MinimumSize = new Size(mtb.MinimumSize.Width, mtbMinHeight);
            mtb.Margin = ExpandPadding(mtb.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xs, AppTheme.Spacing.Md);
            if (!mtb.Multiline && mtb.Height < mtbMinHeight) mtb.Height = mtbMinHeight;
            return;
        }

        if (control is TextBox txt)
        {
            txt.Font = EnsureMinimumFont(txt.Font, AppTheme.Fonts.Body().SizeInPoints);
            txt.Margin = ExpandPadding(txt.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xs, AppTheme.Spacing.Md);
            int txtMinHeight = AppTheme.Scale(txt.Multiline ? AppTheme.Metrics.MultilineInputHeight : AppTheme.Metrics.InputHeight, txt);
            txt.MinimumSize = new Size(txt.MinimumSize.Width, txtMinHeight);
            if (!txt.Multiline && txt.Height < txtMinHeight) txt.Height = txtMinHeight;
            return;
        }

        if (control is ComboBox combo)
        {
            combo.Font = EnsureMinimumFont(combo.Font, AppTheme.Fonts.Body().SizeInPoints);
            combo.Margin = ExpandPadding(combo.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xs, AppTheme.Spacing.Md);
            combo.MinimumSize = new Size(combo.MinimumSize.Width, AppTheme.Scale(AppTheme.Metrics.InputHeight, combo));
            return;
        }

        if (control is Button button)
        {
            if (!string.IsNullOrWhiteSpace(button.Text))
            {
                button.Text = AppTheme.ToDisplaySentenceCase(button.Text);
            }
            button.Font = EnsureMinimumFont(button.Font, AppTheme.Fonts.BodySmall().SizeInPoints);
            int buttonMinHeight = AppTheme.Scale(AppTheme.Metrics.ButtonHeight, button);
            button.MinimumSize = new Size(button.MinimumSize.Width, buttonMinHeight);
            if (button.Height < buttonMinHeight) button.Height = buttonMinHeight;
            button.Margin = ExpandPadding(button.Margin, AppTheme.Spacing.Xs, AppTheme.Spacing.Xxs, AppTheme.Spacing.Sm, AppTheme.Spacing.Xxs);
        }
    }

    private static void NormalizeTableColumns(TableLayoutPanel table)
    {
        if (table.ColumnCount < 2 || table.ColumnStyles.Count < 2)
            return;

        var first = table.ColumnStyles[0];
        if (first.SizeType != SizeType.Absolute)
            return;

        bool looksLikeForm = false;
        int maxNeeded = 0;

        foreach (Control child in table.Controls)
        {
            if (table.GetColumn(child) != 0 || child is not Label label)
                continue;

            string text = label.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            maxNeeded = Math.Max(maxNeeded, AppTheme.PreferredLabelWidth(text, label.Font, AppTheme.CompactFormLabelColumnWidth, 280));

            if (text.Length >= 10)
                looksLikeForm = true;
        }

        if (!looksLikeForm || maxNeeded <= 0)
            return;

        if (first.Width < maxNeeded && first.Width <= 230)
            first.Width = maxNeeded;
    }

    private static void NormalizeTableRows(TableLayoutPanel table)
    {
        if (table.RowCount <= 0 || table.RowStyles.Count == 0)
            return;

        int rows = Math.Min(table.RowCount, table.RowStyles.Count);
        for (int row = 0; row < rows; row++)
        {
            var style = table.RowStyles[row];
            if (style.SizeType != SizeType.Absolute)
                continue;

            if (style.Height <= 18)
                continue;

            int minHeight = 0;
            foreach (Control child in table.Controls)
            {
                int childRow = table.GetRow(child);
                int rowSpan = Math.Max(1, table.GetRowSpan(child));
                bool belongsToRow = row >= childRow && row < childRow + rowSpan;
                if (!belongsToRow)
                    continue;

                if (child is TextBox or ComboBox or SearchBox)
                    minHeight = Math.Max(minHeight, AppTheme.Scale(AppTheme.Metrics.InputHeight + 8, child));

                if (child is Button)
                    minHeight = Math.Max(minHeight, AppTheme.Scale(AppTheme.Metrics.ButtonHeight + 8, child));

                if (child is FlowLayoutPanel flow && flow.Controls.OfType<Button>().Any())
                    minHeight = Math.Max(minHeight, AppTheme.Scale(AppTheme.Metrics.ButtonHeight + 12, child));

                if (child is Label label)
                {
                    int manualLines = Math.Max(1, (label.Text ?? string.Empty).Split('\n').Length);
                    int lineHeight = Math.Max(22, TextRenderer.MeasureText("Áy", label.Font).Height + 8);
                    int estimated = lineHeight * manualLines;

                    if ((label.Text?.Length ?? 0) > 70 || manualLines > 1)
                        minHeight = Math.Max(minHeight, Math.Min(AppTheme.Scale(92, label), estimated));
                    else
                        minHeight = Math.Max(minHeight, lineHeight);
                }

                if (table.GetColumnSpan(child) > 1 && child is Label spanLabel && (spanLabel.Text?.Length ?? 0) > 90)
                    minHeight = Math.Max(minHeight, AppTheme.Scale(64, spanLabel));
            }

            if (minHeight > 0 && style.Height < minHeight)
                style.Height = minHeight;
        }
    }

    private static void NormalizeReadableGrid(DataGridView grid)
    {
        if (grid.IsDisposed)
            return;

        try
        {
            typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(grid, true, null);
        }
        catch { }

        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight;
        grid.RowTemplate.Height = AppTheme.Metrics.GridRowHeight;
        AppTheme.ApplyGridHeaderTypography(grid);
        grid.DefaultCellStyle.Padding = MaxPadding(grid.DefaultCellStyle.Padding, AppTheme.Pad(AppTheme.Spacing.Sm, AppTheme.Spacing.Xxs));
        grid.ColumnHeadersDefaultCellStyle.Padding = MaxPadding(grid.ColumnHeadersDefaultCellStyle.Padding, AppTheme.Pad(AppTheme.Spacing.Sm, AppTheme.Spacing.Xxs));
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.HeaderText = AppTheme.ToDisplaySentenceCase(column.HeaderText);
            column.ToolTipText = string.IsNullOrWhiteSpace(column.ToolTipText)
                ? column.HeaderText
                : column.ToolTipText;

            if (column is DataGridViewCheckBoxColumn)
            {
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                continue;
            }

            string nameLower = (column.Name ?? string.Empty).ToLowerInvariant();
            string headerLower = (column.HeaderText ?? string.Empty).ToLowerInvariant();

            bool isText = nameLower.Contains("descripcion") || nameLower.Contains("desc") ||
                          nameLower.Contains("detalle") || nameLower.Contains("nombre") ||
                          nameLower.Contains("proveedor") || nameLower.Contains("marca") ||
                          nameLower.Contains("comentario") || nameLower.Contains("nota") ||
                          nameLower.Contains("material") || nameLower.Contains("insumo") ||
                          nameLower.Contains("codigo") || nameLower.Contains("cod") ||
                          headerLower.Contains("descripcion") || headerLower.Contains("desc") ||
                          headerLower.Contains("detalle") || headerLower.Contains("nombre") ||
                          headerLower.Contains("proveedor") || headerLower.Contains("marca") ||
                          headerLower.Contains("comentario") || headerLower.Contains("nota") ||
                          headerLower.Contains("material") || headerLower.Contains("insumo") ||
                          headerLower.Contains("código") || headerLower.Contains("codigo");

            bool isCenter = nameLower.Equals("unidad") || nameLower.Equals("un") || nameLower.Equals("medida") ||
                            nameLower.Equals("item") || nameLower.Equals("wbs") || nameLower.Equals("orden") ||
                            nameLower.Equals("numero") || nameLower.Equals("num") || nameLower.Equals("estado") ||
                            headerLower.Equals("unidad") || headerLower.Equals("un") || headerLower.Equals("medida") ||
                            headerLower.Equals("item") || headerLower.Equals("wbs") || headerLower.Equals("orden") ||
                            headerLower.Equals("número") || headerLower.Equals("numero") || headerLower.Equals("nº") ||
                            headerLower.Equals("n°") || headerLower.Equals("estado");

            if (isText)
            {
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            }
            else if (isCenter)
            {
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            else
            {
                bool isNumeric = nameLower.Contains("precio") || nameLower.Contains("monto") || nameLower.Contains("total") ||
                                 nameLower.Contains("cantidad") || nameLower.Contains("cant") || nameLower.Contains("costo") ||
                                 nameLower.Contains("valor") || nameLower.Contains("subtotal") || nameLower.Contains("mat") ||
                                 nameLower.Contains("mo") || nameLower.Contains("hh") || nameLower.Contains("uf") ||
                                 nameLower.Contains("clp") || nameLower.Contains("usd") || nameLower.Contains("reajuste") ||
                                 nameLower.Contains("descuento") || nameLower.Contains("factor") || nameLower.Contains("peso") ||
                                 nameLower.Contains("delta") || nameLower.Contains("porcentaje") || nameLower.Contains("pct") ||
                                 nameLower.Contains("riesgo") || nameLower.Contains("utilidad") || nameLower.Contains("gg") ||
                                 headerLower.Contains("precio") || headerLower.Contains("monto") || headerLower.Contains("total") ||
                                 headerLower.Contains("cantidad") || headerLower.Contains("cant") || headerLower.Contains("costo") ||
                                 headerLower.Contains("valor") || headerLower.Contains("subtotal") || headerLower.Contains("mat") ||
                                 headerLower.Contains("mo") || headerLower.Contains("hh") || headerLower.Contains("uf") ||
                                 headerLower.Contains("clp") || headerLower.Contains("usd") || headerLower.Contains("reajuste") ||
                                 headerLower.Contains("descuento") || headerLower.Contains("factor") || headerLower.Contains("peso") ||
                                 headerLower.Contains("delta") || headerLower.Contains("porcentaje") || headerLower.Contains("pct") ||
                                 headerLower.Contains("riesgo") || headerLower.Contains("utilidad") || headerLower.Contains("gg");

                if (isNumeric)
                {
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

                    if (headerLower.Contains("uf") || nameLower.Contains("uf"))
                    {
                        column.DefaultCellStyle.Format = "N4";
                    }
                    else if (headerLower.Contains("clp") || nameLower.Contains("clp") || headerLower.Contains("$") || nameLower.Contains("$"))
                    {
                        column.DefaultCellStyle.Format = "C0";
                    }
                    else if (headerLower.Contains("usd") || nameLower.Contains("usd"))
                    {
                        column.DefaultCellStyle.Format = "C2";
                    }
                    else if (headerLower.Contains("factor") || nameLower.Contains("factor") || headerLower.Contains("peso") || nameLower.Contains("peso"))
                    {
                        column.DefaultCellStyle.Format = "N4";
                    }
                    else if (headerLower.Contains("porcentaje") || headerLower.Contains("pct") || headerLower.Contains("%") || nameLower.Contains("pct") || nameLower.Contains("porcentaje"))
                    {
                        column.DefaultCellStyle.Format = "N2";
                    }
                    else
                    {
                        column.DefaultCellStyle.Format = "N2";
                    }
                }
            }
        }

        foreach (DataGridViewRow row in grid.Rows)
        {
            if (!row.IsNewRow)
                row.Height = grid.RowTemplate.Height;
        }
    }

    internal void ApplyCubicacionReadableLayout()
    {
        const int rowHeight = AppTheme.Metrics.GridRowHeight;
        const int headerHeight = AppTheme.Metrics.GridHeaderHeight;

        var gridFixed = _shell.ShellNavigation.CubicacionPage.GridFixed;
        if (gridFixed != null && !gridFixed.IsDisposed)
        {
            gridFixed.RowTemplate.Height = rowHeight;
            foreach (DataGridViewRow row in gridFixed.Rows)
                row.Height = rowHeight;
            gridFixed.ColumnHeadersHeight = headerHeight;
            gridFixed.ColumnHeadersVisible = true;
        }
    }

    private static Font EnsureMinimumFont(Font current, float minSize)
    {
        if (current.SizeInPoints >= minSize)
            return current;

        return AppTheme.Fonts.FromLegacySize(minSize, current.Style);
    }

    private static Padding ExpandPadding(Padding current, int left, int top, int right, int bottom)
    {
        return AppTheme.Pad(
            Math.Max(current.Left, left),
            Math.Max(current.Top, top),
            Math.Max(current.Right, right),
            Math.Max(current.Bottom, bottom));
    }

    private static Padding MaxPadding(Padding current, Padding min)
    {
        return AppTheme.Pad(
            Math.Max(current.Left, min.Left),
            Math.Max(current.Top, min.Top),
            Math.Max(current.Right, min.Right),
            Math.Max(current.Bottom, min.Bottom));
    }

    internal Panel CleanCard(string title, string subtitle = "")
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
            _shell.ShellPresentation.DrawCleanCard(p, e.Graphics);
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

    internal Panel Card(string title, string subtitle = "")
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
            _shell.ShellPresentation.DrawCard(p, e.Graphics);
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

    internal DataGridView MakeGrid()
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
        _shell.ShellLayout.EnableDoubleBuffer(g);
        InstallProfessionalGridHover(g);
        ApplyLargeGridPerformanceProfile(g);
        ProfessionalUiStyles.ApplyTableGrid(g);
        AppTheme.ApplyGridHeaderTypography(g);
        return g;
    }

    internal DataGridView MakeCubicacionGrid(bool gray = false)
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
        g.KeyDown += (s, e) => _shell.ShellNavigation.CubicacionPage.CubicacionGrid_KeyDown(s, e);
        g.EditingControlShowing += (s, e) => _shell.ShellNavigation.CubicacionPage.CubicacionGrid_EditingControlShowing(s, e);
        _shell.ShellLayout.EnableDoubleBuffer(g);
        InstallProfessionalGridHover(g);
        ApplyLargeGridPerformanceProfile(g);
        ProfessionalUiStyles.ApplyExcelGrid(g);
        AppTheme.ApplyGridHeaderTypography(g);
        return g;
    }

    internal int ScDpi(int px)
    {
        int dpi = _shell.ShellForm.DeviceDpi;
        return dpi == 96 ? px : (int)Math.Round(px * dpi / 96.0);
    }

    private static Color ProfessionalGridAlternateBack() => AppTheme.GridAlt;

    private static Color ProfessionalGridHoverBack() => AppTheme.GridHover;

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

        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        grid.AllowUserToResizeRows = false;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowTemplate.Height = AppTheme.Metrics.GridRowHeight;
        grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        AppTheme.ApplyProfessionalGridTheme(grid);
    }

    internal void UpdateGridEmptyState(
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

    internal void AlignCubicacionGridLayout()
    {
        int rowH = AppTheme.Metrics.GridRowHeight;
        int headerH = AppTheme.Metrics.GridHeaderHeight;

        var gridFixed = _shell.ShellNavigation.CubicacionPage.GridFixed;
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

    internal TableLayoutPanel BudgetPageShell(int rows, Padding? padding = null) => BudgetUi.PageShell(rows, padding);

    internal Panel BudgetPanel(string title, string subtitle = "") => BudgetUi.Panel(title, subtitle);

    internal Control BudgetPageHeader(string section, string title, string subtitle, params Button[] buttons)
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

    internal Control BudgetKpi(string title, string value, string subtitle, Color accent)
        => BudgetUi.Kpi(title, value, subtitle, accent);

    internal Control BudgetInfoPair(string label, string value)
        => BudgetUi.InfoPair(label, value);

    internal Button BudgetQuickButton(string text, Action action, bool primary = false, int width = 128)
        => BudgetUi.QuickButton(text, action, primary, width);

    internal static void DrawBudgetPanel(Control control, Graphics graphics)
    {
        using var border = new Pen(BudgetUi.Line);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = AppTheme.RoundedRect(rect, 12);
        using var fill = new SolidBrush(control.BackColor);
        graphics.FillPath(fill, path);
        graphics.DrawPath(border, path);
    }

    internal static void DrawBudgetSoftBox(Control control, Graphics graphics)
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

using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
namespace PresupuestoElectrico;

internal sealed class CalculadoraPage : UserControl
{
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    private const int WM_SETREDRAW = 0x000B;

    private const int ColCount = 26;
    private const int RowCount = 200;

    private readonly Dictionary<string, string> _raw = new(StringComparer.OrdinalIgnoreCase);
    private readonly Action<string, bool> _pushUndo;
    private readonly Action<Exception, string, bool> _reportError;
    private readonly Action<string> _setStatus;
    private readonly Action _insertBudgetSummary;

    private DataGridView _grid = new();
    private bool _refreshing;
    private bool _undoCaptured;

    public CalculadoraPage(
        List<CalcCellRow>? initialCells,
        Action<string, bool> pushUndo,
        Action<Exception, string, bool> reportError,
        Action<string> setStatus,
        Action insertBudgetSummary)
    {
        _pushUndo = pushUndo;
        _reportError = reportError;
        _setStatus = setStatus;
        _insertBudgetSummary = insertBudgetSummary;

        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;

        LoadSnapshot(initialCells);
        Build();
        RefreshGrid();
    }

    // --- Public API (MainForm bridge) ---

    public List<CalcCellRow> GetSnapshot()
    {
        return _raw
            .Where(x => !string.IsNullOrWhiteSpace(x.Value))
            .Select(x =>
            {
                TryParseAddress(x.Key, out int row, out int col);
                return new CalcCellRow { Row = row, Col = col, Value = x.Value };
            })
            .Where(x => x.Row >= 0 && x.Col >= 0)
            .OrderBy(x => x.Row).ThenBy(x => x.Col)
            .ToList();
    }

    public void LoadSnapshot(List<CalcCellRow>? cells)
    {
        _raw.Clear();
        if (cells == null) return;
        foreach (var c in cells)
        {
            if (c.Row < 0 || c.Col < 0 || c.Row >= RowCount || c.Col >= ColCount) continue;
            if (string.IsNullOrWhiteSpace(c.Value)) continue;
            _raw[Addr(c.Row, c.Col)] = c.Value;
        }
    }

    public void ClearAll()
    {
        _raw.Clear();
        if (!_grid.IsDisposed) RefreshGrid();
    }

    public void SetRaw(int row, int col, string value)
    {
        if (row < 0 || col < 0 || row >= RowCount || col >= ColCount) return;
        string addr = Addr(row, col);
        if (string.IsNullOrWhiteSpace(value)) _raw.Remove(addr);
        else _raw[addr] = value;
    }

    public void RefreshGrid() => DoRefresh();

    public void CommitEdit()
    {
        if (_grid.IsDisposed) return;
        try { _grid.EndEdit(); } catch { }
    }

    // --- UI build ---

    private void Build()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(AppTheme.SpaceSM)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        Controls.Add(root);

        var top = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(16, 12, 16, 10) };
        top.Paint += (_, e) => AppTheme.DrawElevatedCard(e.Graphics,
            new Rectangle(0, 0, top.Width - 1, top.Height - 1),
            AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        root.Controls.Add(top, 0, 0);

        var title = new Label
        {
            Text = "CÁLCULOS TIPO EXCEL",
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        top.Controls.Add(title);

        var subtitle = new Label
        {
            Text = "Hoja interna para cálculos rápidos: cantidades, porcentajes, comparativos, totales y fórmulas. Se guarda dentro del archivo .pepro.",
            Dock = DockStyle.Top,
            Height = 22,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Table(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        top.Controls.Add(subtitle);
        subtitle.BringToFront();
        title.BringToFront();

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 560,
            BackColor = Color.White,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = AppTheme.Pad(0, 16, 0, 0)
        };
        top.Controls.Add(buttons);
        buttons.BringToFront();

        var btnCsv = MakeButton("Exportar CSV", "", Color.White, AppTheme.Navy, 135);
        btnCsv.Click += (_, _) => ExportCsv();

        var btnResumen = MakeButton("Traer presupuesto", "", Color.White, AppTheme.Navy, 165);
        btnResumen.Click += (_, _) => _insertBudgetSummary();

        var btnClear = MakeButton("Limpiar hoja", "", Color.White, AppTheme.Red, 120);
        btnClear.Click += (_, _) => ClearWithConfirmation();

        var btnRecalc = MakeButton("Recalcular", "", AppTheme.Navy, Color.White, 125);
        btnRecalc.Click += (_, _) =>
        {
            DoRefresh();
            _setStatus("Hoja de cálculos recalculada.");
        };

        buttons.Controls.AddRange(new Control[] { btnCsv, btnResumen, btnClear, btnRecalc });

        _grid = MakeGrid();
        root.Controls.Add(_grid, 0, 1);

        var help = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(12, 0, 0, 0),
            Text = "Fórmulas: =A1+C5, =SUMA(A1:A10;C1:C5), =PROMEDIO(B1:B5), =CONTAR(A1:A20), =SI(A1>0;A1*1,19;0), =REDONDEAR(B1/3;2). Ctrl+V pega desde Excel."
        };
        root.Controls.Add(help, 0, 2);
    }

    private static ModernActionButton MakeButton(string text, string icon, Color bg, Color fg, int width)
    {
        bool isGhost = bg.ToArgb() == Color.White.ToArgb() || (bg.A > 0 && bg.R > 245 && bg.G > 245 && bg.B > 245);
        bool isDanger = fg.ToArgb() == AppTheme.Red.ToArgb();

        Color solid = isDanger ? AppTheme.Red : AppTheme.Blue;
        Color solidHover = isDanger ? Color.FromArgb(166, 35, 24) : Color.FromArgb(0, 96, 190);
        Color solidPressed = isDanger ? Color.FromArgb(126, 27, 20) : Color.FromArgb(0, 65, 135);

        Color ghostText = isDanger ? AppTheme.Red : AppTheme.Navy;
        Color ghostBorder = isDanger ? Color.FromArgb(220, 120, 120) : AppTheme.Border;
        Color ghostHoverBack = isDanger
            ? Color.FromArgb(255, 245, 245)
            : Color.FromArgb(239, 246, 255);
        Color ghostHoverBorder = isDanger ? AppTheme.Red : AppTheme.Blue;

        var b = new ModernActionButton
        {
            Text = text,
            IconGlyph = icon,
            Width = width,
            Height = AppTheme.Metrics.ButtonHeight,
            MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight),
            Margin = AppTheme.Pad(3, 1, 6, 1),
            CornerRadius = AppTheme.Radius.Sm,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            AutoEllipsis = true
        };

        int textWidth = TextRenderer.MeasureText(text, b.Font).Width + 31 + 22 + 9;
        b.Width = Math.Max(width, textWidth);
        b.MinimumSize = new Size(b.Width, AppTheme.Metrics.ButtonHeight);

        if (isGhost)
        {
            b.Configure(bg, ghostText, ghostBorder, ghostHoverBack, ghostHoverBorder,
                Color.FromArgb(226, 238, 252), ghost: true);
        }
        else
        {
            b.Configure(solid, Color.White, solid, solidHover, solidHover, solidPressed, ghost: false);
        }

        return b;
    }

    private DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = true,
            RowHeadersWidth = 58,
            RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            EnableHeadersVisualStyles = false,
            GridColor = AppTheme.BorderSoft,
            ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight,
            RowTemplate = { Height = AppTheme.Metrics.GridRowHeight },
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
            StandardTab = false,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText
        };

        g.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        g.RowHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        g.RowHeadersDefaultCellStyle.ForeColor = AppTheme.Navy;
        g.RowHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        g.RowHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        g.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        g.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        g.DefaultCellStyle.SelectionForeColor = AppTheme.TextDark;
        AppTheme.ApplyGridHeaderTypography(g);
        g.DefaultCellStyle.Padding = AppTheme.Pad(4, 0, 4, 0);
        g.AlternatingRowsDefaultCellStyle.BackColor = AppTheme.GridAlt;
        g.CellBorderStyle = DataGridViewCellBorderStyle.Single;

        for (int c = 0; c < ColCount; c++)
        {
            string colName = ColName(c);
            var col = new DataGridViewTextBoxColumn
            {
                Name = colName,
                HeaderText = colName,
                Width = 110,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            g.Columns.Add(col);
        }

        g.Rows.Add(RowCount);
        for (int r = 0; r < RowCount; r++)
            g.Rows[r].HeaderCell.Value = (r + 1).ToString(CultureInfo.InvariantCulture);

        g.CellBeginEdit += Grid_CellBeginEdit;
        g.CellEndEdit += Grid_CellEndEdit;
        g.KeyDown += Grid_KeyDown;
        g.CellMouseDoubleClick += (_, _) => _undoCaptured = false;
        g.EditingControlShowing += (_, e) => { if (e.Control is TextBox tb) tb.BorderStyle = BorderStyle.None; };

        EnableDoubleBuffer(g);
        return g;
    }

    // --- Grid event handlers ---

    private void Grid_CellBeginEdit(object? sender, DataGridViewCellCancelEventArgs e)
    {
        if (_refreshing || e.RowIndex < 0 || e.ColumnIndex < 0) return;

        if (!_undoCaptured)
        {
            _pushUndo("Editar hoja de cálculos", false);
            _undoCaptured = true;
        }

        string addr = Addr(e.RowIndex, e.ColumnIndex);
        if (_raw.TryGetValue(addr, out string? raw))
            _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = raw;
    }

    private void Grid_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (_refreshing || e.RowIndex < 0 || e.ColumnIndex < 0) return;

        string addr = Addr(e.RowIndex, e.ColumnIndex);
        string raw = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString()?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(raw)) _raw.Remove(addr);
        else _raw[addr] = raw;

        _undoCaptured = false;
        DoRefresh();
    }

    private void Grid_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_grid.IsDisposed) return;

        if (e.Control && e.KeyCode == Keys.V)
        {
            PasteFromClipboard();
            e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.Back)
        {
            DeleteSelected();
            e.SuppressKeyPress = true;
            return;
        }

        if (e.KeyCode == Keys.F5)
        {
            DoRefresh();
            e.SuppressKeyPress = true;
        }
    }

    // --- Actions ---

    private void PasteFromClipboard()
    {
        try
        {
            if (_grid.CurrentCell == null) return;
            string text = Clipboard.GetText();
            if (string.IsNullOrEmpty(text)) return;

            _pushUndo("Pegar datos en hoja de cálculos", false);

            int startRow = _grid.CurrentCell.RowIndex;
            int startCol = _grid.CurrentCell.ColumnIndex;
            string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").TrimEnd('\n').Split('\n');

            for (int r = 0; r < lines.Length; r++)
            {
                string[] values = lines[r].Split('\t');
                for (int c = 0; c < values.Length; c++)
                {
                    int row = startRow + r;
                    int col = startCol + c;
                    if (row >= RowCount || col >= ColCount) continue;

                    string value = values[c].Trim();
                    string addr = Addr(row, col);
                    if (string.IsNullOrWhiteSpace(value)) _raw.Remove(addr);
                    else _raw[addr] = value;
                }
            }

            DoRefresh();
            _setStatus("Datos pegados en hoja de cálculos.");
        }
        catch (Exception ex)
        {
            _reportError(ex, "Pegar datos en hoja de cálculos", true);
        }
    }

    private void DeleteSelected()
    {
        if (_grid.SelectedCells.Count == 0) return;

        _pushUndo("Eliminar celdas de hoja de cálculos", false);

        foreach (DataGridViewCell cell in _grid.SelectedCells)
        {
            if (cell.RowIndex < 0 || cell.ColumnIndex < 0) continue;
            _raw.Remove(Addr(cell.RowIndex, cell.ColumnIndex));
        }

        DoRefresh();
        _setStatus("Celdas eliminadas.");
    }

    private void ClearWithConfirmation()
    {
        var resp = MessageBox.Show(
            "¿Limpiar toda la hoja de cálculos?",
            "Limpiar hoja",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (resp != DialogResult.Yes) return;

        _pushUndo("Limpiar hoja de cálculos", false);
        _raw.Clear();
        DoRefresh();
        _setStatus("Hoja de cálculos limpia.");
    }

    private void ExportCsv()
    {
        try
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar hoja de cálculos",
                Filter = "CSV separado por punto y coma (*.csv)|*.csv",
                FileName = "_calculos.csv",
                OverwritePrompt = true
            };

            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

            DoRefresh();

            int lastRow = LastUsedRow();
            int lastCol = LastUsedCol();
            if (lastRow < 0 || lastCol < 0)
            {
                MessageBox.Show("La hoja de cálculos está vacía.", "Exportar CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var sb = new StringBuilder();
            for (int r = 0; r <= lastRow; r++)
            {
                var values = new List<string>();
                for (int c = 0; c <= lastCol; c++)
                    values.Add(CsvEscape(EvalDisplay(Addr(r, c), new HashSet<string>(StringComparer.OrdinalIgnoreCase))));
                sb.AppendLine(string.Join(";", values));
            }

            File.WriteAllText(dialog.FileName, sb.ToString(), Encoding.UTF8);
            _setStatus($"Hoja de cálculos exportada: {Path.GetFileName(dialog.FileName)}");
            MessageBox.Show("CSV exportado correctamente.", "Exportar CSV", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _reportError(ex, "Exportar hoja de cálculos CSV", true);
        }
    }

    // --- Refresh ---

    private void DoRefresh()
    {
        if (_grid == null || _grid.IsDisposed) return;
        try
        {
            _refreshing = true;
            BeginSmooth(_grid);

            for (int r = 0; r < _grid.Rows.Count; r++)
            {
                for (int c = 0; c < _grid.Columns.Count; c++)
                {
                    string addr = Addr(r, c);
                    var cell = _grid.Rows[r].Cells[c];
                    string raw = GetRaw(addr);
                    string display = EvalDisplay(addr, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

                    cell.Value = display;
                    cell.ToolTipText = raw.StartsWith("=", StringComparison.Ordinal) ? raw : "";
                    cell.Style.ForeColor = raw.StartsWith("=", StringComparison.Ordinal) ? AppTheme.Blue : AppTheme.TextDark;
                    cell.Style.BackColor = string.IsNullOrWhiteSpace(raw) ? Color.Empty : Color.White;
                    cell.Style.Alignment = IsText(raw) ? DataGridViewContentAlignment.MiddleLeft : DataGridViewContentAlignment.MiddleRight;
                }
            }
        }
        catch (Exception ex)
        {
            _reportError(ex, "Recalcular hoja de cálculos", false);
        }
        finally
        {
            EndSmooth(_grid);
            _refreshing = false;
        }
    }

    // --- Formula engine ---

    private string EvalDisplay(string address, HashSet<string> visiting)
    {
        string raw = GetRaw(address);
        if (string.IsNullOrWhiteSpace(raw)) return "";
        if (!raw.StartsWith("=", StringComparison.Ordinal)) return raw;

        var next = new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase) { address };
        var eval = EvalFormula(raw, next);
        return eval.Ok ? FmtValue(eval.Value) : eval.Error;
    }

    private decimal EvalAsDecimal(string address, HashSet<string> visiting)
    {
        string raw = GetRaw(address);
        if (string.IsNullOrWhiteSpace(raw)) return 0m;
        if (!raw.StartsWith("=", StringComparison.Ordinal)) return ParseDecimal(raw);

        var next = new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase) { address };
        var eval = EvalFormula(raw, next);
        return eval.Ok ? eval.Value : 0m;
    }

    private (bool Ok, decimal Value, string Error) EvalFormula(string rawFormula, HashSet<string> visiting)
    {
        try
        {
            string expr = rawFormula.Trim();
            if (expr.StartsWith("=", StringComparison.Ordinal))
                expr = expr.Substring(1);

            expr = NormOps(expr);
            expr = EvalFunctions(expr, visiting);
            expr = ReplaceCellRefs(expr, visiting);
            expr = NormOps(expr);

            if (!Regex.IsMatch(expr, @"^[0-9\.\+\-\*/\(\)\s]+$"))
                return (false, 0m, "#ERROR");

            var table = new DataTable();
            object result = table.Compute(expr, "");
            decimal value = Convert.ToDecimal(result, CultureInfo.InvariantCulture);
            return (true, value, "");
        }
        catch (DivideByZeroException) { return (false, 0m, "#DIV/0"); }
        catch { return (false, 0m, "#ERROR"); }
    }

    private string EvalFunctions(string expression, HashSet<string> visiting)
    {
        int guard = 0;
        while (TryFindFunction(expression, out string fn, out int start, out int open, out int close) && guard++ < 100)
        {
            string args = expression.Substring(open + 1, close - open - 1);
            string replacement = EvalFunctionReplacement(fn, args, visiting);
            expression = expression.Substring(0, start) + replacement + expression.Substring(close + 1);
        }
        return expression;
    }

    private bool TryFindFunction(string expression, out string fn, out int start, out int open, out int close)
    {
        fn = ""; start = -1; open = -1; close = -1;
        var regex = new Regex(@"(?<![A-Z0-9_])(?<fn>SUMA|SUM|PROMEDIO|AVERAGE|MAX|MIN|CONTAR|COUNT|SI|IF|REDONDEAR|ROUND)\s*\(", RegexOptions.IgnoreCase);
        foreach (Match match in regex.Matches(expression))
        {
            int lo = expression.IndexOf('(', match.Index);
            if (lo < 0) continue;
            int lc = FindClosingParen(expression, lo);
            if (lc <= lo) continue;
            fn = match.Groups["fn"].Value.ToUpperInvariant();
            start = match.Index; open = lo; close = lc;
            return true;
        }
        return false;
    }

    private int FindClosingParen(string text, int openIndex)
    {
        int depth = 0;
        bool inQuotes = false;
        for (int i = openIndex; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '"') inQuotes = !inQuotes;
            if (inQuotes) continue;
            if (ch == '(') depth++;
            else if (ch == ')') { depth--; if (depth == 0) return i; }
        }
        return -1;
    }

    private string EvalFunctionReplacement(string fn, string args, HashSet<string> visiting)
    {
        if (fn == "SI" || fn == "IF") return EvalIf(args, visiting);
        if (fn == "REDONDEAR" || fn == "ROUND") return EvalRound(args, visiting);
        if (fn == "CONTAR" || fn == "COUNT") return FmtDecimal(CountValues(args, visiting));

        var values = CollectValues(args, visiting);
        decimal result = fn switch
        {
            "SUMA" or "SUM" => values.Sum(),
            "PROMEDIO" or "AVERAGE" => values.Count > 0 ? values.Average() : 0m,
            "MAX" => values.Count > 0 ? values.Max() : 0m,
            "MIN" => values.Count > 0 ? values.Min() : 0m,
            _ => 0m
        };
        return FmtDecimal(result);
    }

    private string EvalIf(string args, HashSet<string> visiting)
    {
        var parts = SplitArgs(args);
        if (parts.Count < 2) return "0";
        bool condition = EvalCondition(parts[0], visiting);
        string selected = condition ? parts[1] : (parts.Count >= 3 ? parts[2] : "0");
        return TryEvalExpr(selected, visiting, out decimal v) ? FmtDecimal(v) : "0";
    }

    private string EvalRound(string args, HashSet<string> visiting)
    {
        var parts = SplitArgs(args);
        if (parts.Count == 0) return "0";
        if (!TryEvalExpr(parts[0], visiting, out decimal value)) return "0";

        int digits = 0;
        if (parts.Count >= 2 && TryEvalExpr(parts[1], visiting, out decimal dv))
            digits = Math.Max(-12, Math.Min(12, (int)Math.Round(dv, 0, MidpointRounding.AwayFromZero)));

        decimal result;
        if (digits >= 0) result = Math.Round(value, digits, MidpointRounding.AwayFromZero);
        else { decimal factor = Pow10(-digits); result = Math.Round(value / factor, 0, MidpointRounding.AwayFromZero) * factor; }

        return FmtDecimal(result);
    }

    private static decimal Pow10(int exp) { decimal r = 1m; for (int i = 0; i < exp; i++) r *= 10m; return r; }

    private bool EvalCondition(string condition, HashSet<string> visiting)
    {
        condition = (condition ?? "").Trim();
        if (string.IsNullOrWhiteSpace(condition)) return false;

        if (TryFindComparisonOp(condition, out int opIndex, out string op))
        {
            string left = condition.Substring(0, opIndex).Trim();
            string right = condition.Substring(opIndex + op.Length).Trim();
            TryEvalExpr(left, visiting, out decimal lv);
            TryEvalExpr(right, visiting, out decimal rv);
            return op switch
            {
                ">=" => lv >= rv, "<=" => lv <= rv, "<>" => lv != rv,
                "!=" => lv != rv, ">" => lv > rv, "<" => lv < rv,
                "=" => lv == rv, _ => false
            };
        }
        return TryEvalExpr(condition, visiting, out decimal val) && val != 0m;
    }

    private bool TryFindComparisonOp(string text, out int index, out string op)
    {
        index = -1; op = "";
        int depth = 0; bool inQ = false;
        string[] ops = { ">=", "<=", "<>", "!=", ">", "<", "=" };
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '"') inQ = !inQ;
            if (inQ) continue;
            if (ch == '(') depth++;
            else if (ch == ')') depth--;
            if (depth != 0) continue;
            foreach (string candidate in ops)
            {
                if (i + candidate.Length <= text.Length &&
                    string.Compare(text, i, candidate, 0, candidate.Length, StringComparison.Ordinal) == 0)
                { index = i; op = candidate; return true; }
            }
        }
        return false;
    }

    private List<string> SplitArgs(string args)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        int depth = 0; bool inQ = false;

        foreach (char ch in args ?? "")
        {
            if (ch == '"') { inQ = !inQ; current.Append(ch); continue; }
            if (!inQ)
            {
                if (ch == '(') depth++;
                else if (ch == ')') depth--;
                if ((ch == ';' || ch == ',') && depth == 0)
                { result.Add(current.ToString().Trim()); current.Clear(); continue; }
            }
            current.Append(ch);
        }
        result.Add(current.ToString().Trim());
        return result.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
    }

    private List<decimal> CollectValues(string args, HashSet<string> visiting)
    {
        var values = new List<decimal>();
        foreach (string rawPart in SplitArgs(args))
        {
            string part = rawPart.Trim();
            if (string.IsNullOrWhiteSpace(part)) continue;

            if (TryParseRange(part, out int r1, out int c1, out int r2, out int c2))
            {
                for (int r = Math.Min(r1, r2); r <= Math.Max(r1, r2); r++)
                    for (int c = Math.Min(c1, c2); c <= Math.Max(c1, c2); c++)
                        if (TryEvalCell(Addr(r, c), new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase), out decimal cv))
                            values.Add(cv);
            }
            else if (TryParseAddress(part, out int row, out int col))
            {
                if (TryEvalCell(Addr(row, col), new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase), out decimal cv))
                    values.Add(cv);
            }
            else if (TryEvalExpr(part, new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase), out decimal ev))
            {
                values.Add(ev);
            }
        }
        return values;
    }

    private decimal CountValues(string args, HashSet<string> visiting)
    {
        decimal count = 0m;
        foreach (string rawPart in SplitArgs(args))
        {
            string part = rawPart.Trim();
            if (string.IsNullOrWhiteSpace(part)) continue;

            if (TryParseRange(part, out int r1, out int c1, out int r2, out int c2))
            {
                for (int r = Math.Min(r1, r2); r <= Math.Max(r1, r2); r++)
                    for (int c = Math.Min(c1, c2); c <= Math.Max(c1, c2); c++)
                        if (TryEvalCell(Addr(r, c), new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase), out _))
                            count++;
            }
            else if (TryParseAddress(part, out int row, out int col))
            {
                if (TryEvalCell(Addr(row, col), new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase), out _))
                    count++;
            }
            else if (TryEvalExpr(part, new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase), out _))
            {
                count++;
            }
        }
        return count;
    }

    private bool TryEvalCell(string address, HashSet<string> visiting, out decimal value)
    {
        value = 0m;
        string raw = GetRaw(address);
        if (string.IsNullOrWhiteSpace(raw)) return false;

        if (!raw.StartsWith("=", StringComparison.Ordinal))
        {
            if (!IsNumericInput(raw)) return false;
            value = ParseDecimal(raw);
            return true;
        }

        if (visiting.Contains(address)) return false;
        var next = new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase) { address };
        var eval = EvalFormula(raw, next);
        if (!eval.Ok) return false;
        value = eval.Value;
        return true;
    }

    private bool TryEvalExpr(string expression, HashSet<string> visiting, out decimal value)
    {
        value = 0m;
        expression = (expression ?? "").Trim();
        if (string.IsNullOrWhiteSpace(expression)) return false;
        var eval = EvalFormula(expression.StartsWith("=", StringComparison.Ordinal) ? expression : "=" + expression,
            new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase));
        if (!eval.Ok) return false;
        value = eval.Value;
        return true;
    }

    private string ReplaceCellRefs(string expression, HashSet<string> visiting)
    {
        return Regex.Replace(expression, @"(?<![A-Z0-9_])([A-Z]{1,3}[0-9]{1,5})(?![A-Z0-9_])", match =>
        {
            string address = match.Groups[1].Value.ToUpperInvariant();
            if (!TryParseAddress(address, out int row, out int col)) return "0";
            address = Addr(row, col);
            if (visiting.Contains(address)) return "0";
            var next = new HashSet<string>(visiting, StringComparer.OrdinalIgnoreCase) { address };
            return FmtDecimal(EvalAsDecimal(address, next));
        }, RegexOptions.IgnoreCase);
    }

    private static string NormOps(string expression)
    {
        string text = expression.Replace("×", "*").Replace("÷", "/");
        text = Regex.Replace(text, @"(?<=\d),(?=\d)", ".");
        text = Regex.Replace(text, @"(\d+(?:\.\d+)?)\s*%", "($1/100)");
        return text;
    }

    // --- Utility ---

    private bool IsText(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        if (raw.StartsWith("=", StringComparison.Ordinal)) return false;
        return ParseDecimal(raw) == 0m && !Regex.IsMatch(raw, @"^\s*[-+]?0+([\.,]0+)?\s*$");
    }

    private bool IsNumericInput(string text)
    {
        text = (text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text) || text.StartsWith("=", StringComparison.Ordinal)) return false;
        string cleaned = Regex.Replace(text.Replace(" ", " "), @"[\s\$€£UFufCLPclp]", "");
        return Regex.IsMatch(cleaned, @"^\(?[-+]?\d+[\d\.,%]*\)?$");
    }

    private static decimal ParseDecimal(string value)
    {
        string text = (value ?? "").Trim();
        if (string.IsNullOrWhiteSpace(text)) return 0m;

        text = text.Replace(" ", " ");
        bool negative = text.Contains("(") && text.Contains(")");
        text = Regex.Replace(text, @"[^0-9,\.\-]", "");
        if (string.IsNullOrWhiteSpace(text) || text == "-" || text == "." || text == ",") return 0m;

        if (text.Contains('-')) { negative = true; text = text.Replace("-", ""); }
        if (string.IsNullOrWhiteSpace(text)) return 0m;

        int lastDot = text.LastIndexOf('.');
        int lastComma = text.LastIndexOf(',');

        decimal result;
        if (lastDot > lastComma)
        {
            text = text.Replace(",", "");
            decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out result);
        }
        else if (lastComma > lastDot)
        {
            text = text.Replace(".", "").Replace(",", ".");
            decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out result);
        }
        else
        {
            decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out result);
        }

        return negative ? -result : result;
    }

    private static string FmtValue(decimal value)
    {
        return value == Math.Truncate(value)
            ? value.ToString("0", CultureInfo.CurrentCulture)
            : value.ToString("0.####", CultureInfo.CurrentCulture);
    }

    internal static string FmtDecimal(decimal value)
        => value.ToString("0.################", CultureInfo.InvariantCulture);

    private string GetRaw(string address)
        => _raw.TryGetValue(address, out string? v) ? v : "";

    private static string Addr(int row, int col)
        => ColName(col) + (row + 1).ToString(CultureInfo.InvariantCulture);

    private static string ColName(int index)
    {
        index = Math.Max(0, index) + 1;
        string name = "";
        while (index > 0) { int rem = (index - 1) % 26; name = (char)('A' + rem) + name; index = (index - 1) / 26; }
        return name;
    }

    private bool TryParseAddress(string input, out int row, out int col)
    {
        row = -1; col = -1;
        string text = (input ?? "").Trim().ToUpperInvariant();
        var match = Regex.Match(text, @"^([A-Z]{1,3})([0-9]{1,5})$");
        if (!match.Success) return false;

        string letters = match.Groups[1].Value;
        int colNum = 0;
        foreach (char ch in letters) colNum = colNum * 26 + (ch - 'A' + 1);

        if (!int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int rowNum)) return false;

        row = rowNum - 1; col = colNum - 1;
        return row >= 0 && col >= 0 && row < RowCount && col < ColCount;
    }

    private bool TryParseRange(string input, out int r1, out int c1, out int r2, out int c2)
    {
        r1 = c1 = r2 = c2 = -1;
        var match = Regex.Match((input ?? "").Trim(), @"^([A-Z]{1,3}[0-9]{1,5})\s*:\s*([A-Z]{1,3}[0-9]{1,5})$", RegexOptions.IgnoreCase);
        if (!match.Success) return false;
        return TryParseAddress(match.Groups[1].Value, out r1, out c1) &&
               TryParseAddress(match.Groups[2].Value, out r2, out c2);
    }

    private int LastUsedRow()
    {
        int max = -1;
        foreach (var key in _raw.Keys) if (TryParseAddress(key, out int r, out _)) max = Math.Max(max, r);
        return max;
    }

    private int LastUsedCol()
    {
        int max = -1;
        foreach (var key in _raw.Keys) if (TryParseAddress(key, out _, out int c)) max = Math.Max(max, c);
        return max;
    }

    private static string CsvEscape(string value)
    {
        value ??= "";
        if (value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    private static void BeginSmooth(Control control)
    {
        if (control == null || control.IsDisposed) return;
        control.SuspendLayout();
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
    }

    private static void EndSmooth(Control control)
    {
        if (control == null || control.IsDisposed) return;
        if (control.IsHandleCreated)
            SendMessage(control.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
        control.ResumeLayout(true);
        if (control.IsDisposed) return;
        control.Invalidate(true);
        if (control.IsHandleCreated) control.Update();
    }

    private static void EnableDoubleBuffer(Control control)
    {
        try
        {
            var prop = typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            prop?.SetValue(control, true);
        }
        catch { }
    }
}

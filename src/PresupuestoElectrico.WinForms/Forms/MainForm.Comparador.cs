using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectFileData? compareProjectA = null;
    private ProjectFileData? compareProjectB = null;
    private string compareProjectAPath = "";
    private string compareProjectBPath = "";

    private sealed class CompareItemInfo
    {
        public string Key { get; set; } = "";
        public string Item { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Unidad { get; set; } = "";
        public decimal Cantidad { get; set; }
        public decimal TotalUf { get; set; }
    }

    private sealed class CompareMaterialInfo
    {
        public string Key { get; set; } = "";
        public string Codigo { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Unidad { get; set; } = "";
        public decimal MatUf { get; set; }
        public decimal MoUf { get; set; }
        public decimal UnitUf => MatUf + MoUf;
    }

    private sealed class CompareCubicacionInfo
    {
        public string Key { get; set; } = "";
        public string Codigo { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string Unidad { get; set; } = "";
        public decimal Cantidad { get; set; }
        public decimal TotalUf { get; set; }
    }

    private void ShowComparador()
    {
        var card = CleanCard("COMPARADOR DE PRESUPUESTOS", "Compara dos archivos .pepro lado a lado: partidas, materiales, cubicación y delta total en UF");
        workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root);
        root.BringToFront();

        root.Controls.Add(BuildCompareFileSelector(), 0, 0);
        root.Controls.Add(BuildCompareSummary(), 0, 1);
        root.Controls.Add(BuildCompareTabs(), 0, 2);
    }

    private Control BuildCompareFileSelector()
    {
        var box = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.White,
            Padding = AppTheme.Pad(0, 2, 0, 4)
        };
        box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));

        box.Controls.Add(BuildCompareSidePanel("PROYECTO A", compareProjectA, compareProjectAPath, () => LoadCompareProject("A")), 0, 0);
        box.Controls.Add(BuildCompareSidePanel("PROYECTO B", compareProjectB, compareProjectBPath, () => LoadCompareProject("B")), 1, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = AppTheme.Pad(8, 4, 0, 0)
        };
        var btnUseCurrent = ActionButton("Usar proyecto actual", Color.White, AppTheme.Navy, 160);
        var btnClear = ActionButton("Limpiar comparación", Color.White, AppTheme.Navy, 160);
        btnUseCurrent.Click += (_, _) => UseCurrentProjectAsCompareA();
        btnClear.Click += (_, _) =>
        {
            compareProjectA = null;
            compareProjectB = null;
            compareProjectAPath = "";
            compareProjectBPath = "";
            ClearWorkspaceControls();
            ShowComparador();
        };
        actions.Controls.Add(btnUseCurrent);
        actions.Controls.Add(btnClear);
        box.Controls.Add(actions, 2, 0);

        return box;
    }

    private Control BuildCompareSidePanel(string title, ProjectFileData? data, string path, Action loadAction)
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(250, 252, 255),
            Margin = AppTheme.Pad(AppTheme.SpaceXS),
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        panel.Paint += (_, e) => DrawBorder(panel, e.Graphics);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = panel.BackColor };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(layout);

        var lblTitle = new Label
        {
            Dock = DockStyle.Fill,
            Text = title,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(lblTitle, 0, 0);

        var btn = ActionButton("Cargar .pepro", AppTheme.Navy, Color.White, 130);
        btn.Height = 28;
        btn.Click += (_, _) => loadAction();
        layout.Controls.Add(btn, 1, 0);
        layout.SetRowSpan(btn, 2);

        var lblName = new Label
        {
            Dock = DockStyle.Fill,
            Text = data?.Proyecto?.Nombre ?? "Sin archivo cargado",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(lblName, 0, 1);

        var lblPath = new Label
        {
            Dock = DockStyle.Fill,
            Text = string.IsNullOrWhiteSpace(path) ? "Selecciona un archivo .pepro para comparar." : path,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        };
        layout.Controls.Add(lblPath, 0, 2);
        layout.SetColumnSpan(lblPath, 2);

        return panel;
    }

    private Control BuildCompareSummary()
    {
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Concepto", "CONCEPTO");
        grid.Columns.Add("A", "PROYECTO A");
        grid.Columns.Add("B", "PROYECTO B");
        grid.Columns.Add("Delta", "DIFERENCIA B - A");
        grid.Columns[0].Width = 230;
        grid.Columns[1].Width = 210;
        grid.Columns[2].Width = 210;
        grid.Columns[3].Width = 180;

        if (compareProjectA == null || compareProjectB == null)
        {
            grid.Rows.Add("Estado", compareProjectA == null ? "Falta Proyecto A" : "Cargado", compareProjectB == null ? "Falta Proyecto B" : "Cargado", "");
            grid.Rows.Add("Instrucción", "Carga dos archivos .pepro", "Luego verás las diferencias", "");
            return grid;
        }

        var a = GetCompareTotals(compareProjectA);
        var b = GetCompareTotals(compareProjectB);

        AddCompareSummaryRow(grid, "Proyecto", CompareProjectName(compareProjectA), CompareProjectName(compareProjectB), "");
        AddCompareSummaryRow(grid, "Cliente", compareProjectA.Proyecto?.Cliente ?? "", compareProjectB.Proyecto?.Cliente ?? "", "");
        AddCompareSummaryRow(grid, "Materiales", FormatUf(a.Material), FormatUf(b.Material), FormatUfDelta(b.Material - a.Material));
        AddCompareSummaryRow(grid, "Mano de obra", FormatUf(a.ManoObra), FormatUf(b.ManoObra), FormatUfDelta(b.ManoObra - a.ManoObra));
        AddCompareSummaryRow(grid, "Costo directo", FormatUf(a.Directo), FormatUf(b.Directo), FormatUfDelta(b.Directo - a.Directo));
        AddCompareSummaryRow(grid, "Gastos generales", FormatUf(a.Gg), FormatUf(b.Gg), FormatUfDelta(b.Gg - a.Gg));
        AddCompareSummaryRow(grid, "Utilidad", FormatUf(a.Utilidad), FormatUf(b.Utilidad), FormatUfDelta(b.Utilidad - a.Utilidad));
        AddCompareSummaryRow(grid, "TOTAL VENTA", FormatUf(a.Venta), FormatUf(b.Venta), FormatUfDelta(b.Venta - a.Venta));
        AddCompareSummaryRow(grid, "Partidas", a.Partidas.ToString("N0"), b.Partidas.ToString("N0"), FormatNumberDelta(b.Partidas - a.Partidas));
        AddCompareSummaryRow(grid, "Materiales lista", a.Materiales.ToString("N0"), b.Materiales.ToString("N0"), FormatNumberDelta(b.Materiales - a.Materiales));
        AddCompareSummaryRow(grid, "Líneas cubicación", a.LineasCubicacion.ToString("N0"), b.LineasCubicacion.ToString("N0"), FormatNumberDelta(b.LineasCubicacion - a.LineasCubicacion));

        if (grid.Rows.Count > 0)
        {
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (Convert.ToString(row.Cells[0].Value) == "TOTAL VENTA")
                {
                    row.DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
                    row.DefaultCellStyle.BackColor = Color.FromArgb(229, 241, 255);
                }
            }
        }

        return grid;
    }

    private Control BuildCompareTabs()
    {
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Body(FontStyle.Bold)
        };

        tabs.TabPages.Add(BuildComparePartidasTab());
        tabs.TabPages.Add(BuildCompareMaterialesTab());
        tabs.TabPages.Add(BuildCompareCubicacionTab());
        tabs.TabPages.Add(BuildCompareNotasTab());
        return tabs;
    }

    private TabPage BuildComparePartidasTab()
    {
        var page = new TabPage("Partidas cambiadas") { BackColor = Color.White };
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Estado", "ESTADO");
        grid.Columns.Add("Item", "ÍTEM");
        grid.Columns.Add("DescripcionA", "DESCRIPCIÓN A");
        grid.Columns.Add("TotalA", "TOTAL A");
        grid.Columns.Add("DescripcionB", "DESCRIPCIÓN B");
        grid.Columns.Add("TotalB", "TOTAL B");
        grid.Columns.Add("Delta", "DIF. UF");
        grid.Columns[0].Width = 120;
        grid.Columns[1].Width = 85;
        grid.Columns[2].Width = 310;
        grid.Columns[3].Width = 95;
        grid.Columns[4].Width = 310;
        grid.Columns[5].Width = 95;
        grid.Columns[6].Width = 95;
        page.Controls.Add(grid);

        if (compareProjectA == null || compareProjectB == null)
        {
            grid.Rows.Add("Pendiente", "", "Carga Proyecto A", "", "Carga Proyecto B", "", "");
            return page;
        }

        var a = BuildCompareItemMap(compareProjectA);
        var b = BuildCompareItemMap(compareProjectB);
        var keys = a.Keys.Union(b.Keys).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

        foreach (string key in keys)
        {
            a.TryGetValue(key, out var left);
            b.TryGetValue(key, out var right);

            string status = GetPartidaCompareStatus(left, right);
            if (status == "Igual") continue;

            decimal totalA = left?.TotalUf ?? 0m;
            decimal totalB = right?.TotalUf ?? 0m;
            int row = grid.Rows.Add(status, left?.Item ?? right?.Item ?? key, left?.Descripcion ?? "", FormatUf(totalA), right?.Descripcion ?? "", FormatUf(totalB), FormatUfDelta(totalB - totalA));
            PaintCompareStatusRow(grid.Rows[row], status);
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("Sin cambios", "", "No se detectaron partidas modificadas.", "", "", "", "");

        return page;
    }

    private TabPage BuildCompareMaterialesTab()
    {
        var page = new TabPage("Materiales y precios") { BackColor = Color.White };
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Estado", "ESTADO");
        grid.Columns.Add("Codigo", "CÓDIGO");
        grid.Columns.Add("DescripcionA", "DESCRIPCIÓN A");
        grid.Columns.Add("UnitA", "UF UNIT A");
        grid.Columns.Add("DescripcionB", "DESCRIPCIÓN B");
        grid.Columns.Add("UnitB", "UF UNIT B");
        grid.Columns.Add("Delta", "DIF. UF");
        grid.Columns[0].Width = 120;
        grid.Columns[1].Width = 120;
        grid.Columns[2].Width = 320;
        grid.Columns[3].Width = 95;
        grid.Columns[4].Width = 320;
        grid.Columns[5].Width = 95;
        grid.Columns[6].Width = 95;
        page.Controls.Add(grid);

        if (compareProjectA == null || compareProjectB == null)
        {
            grid.Rows.Add("Pendiente", "", "Carga Proyecto A", "", "Carga Proyecto B", "", "");
            return page;
        }

        var a = BuildCompareMaterialMap(compareProjectA);
        var b = BuildCompareMaterialMap(compareProjectB);
        var keys = a.Keys.Union(b.Keys).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

        foreach (string key in keys)
        {
            a.TryGetValue(key, out var left);
            b.TryGetValue(key, out var right);

            string status = GetMaterialCompareStatus(left, right);
            if (status == "Igual") continue;

            decimal unitA = left?.UnitUf ?? 0m;
            decimal unitB = right?.UnitUf ?? 0m;
            int row = grid.Rows.Add(status, left?.Codigo ?? right?.Codigo ?? key, left?.Descripcion ?? "", unitA.ToString("N6"), right?.Descripcion ?? "", unitB.ToString("N6"), FormatUfDelta(unitB - unitA));
            PaintCompareStatusRow(grid.Rows[row], status);
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("Sin cambios", "", "No se detectaron materiales con diferencias de precio o descripción.", "", "", "", "");

        return page;
    }

    private TabPage BuildCompareCubicacionTab()
    {
        var page = new TabPage("Cubicación por material") { BackColor = Color.White };
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Estado", "ESTADO");
        grid.Columns.Add("Codigo", "CÓDIGO");
        grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        grid.Columns.Add("Unidad", "UD");
        grid.Columns.Add("CantA", "CANT A");
        grid.Columns.Add("CantB", "CANT B");
        grid.Columns.Add("DeltaCant", "DIF. CANT");
        grid.Columns.Add("TotalA", "UF A");
        grid.Columns.Add("TotalB", "UF B");
        grid.Columns.Add("DeltaUf", "DIF. UF");
        grid.Columns[0].Width = 110;
        grid.Columns[1].Width = 115;
        grid.Columns[2].Width = 340;
        grid.Columns[3].Width = 55;
        grid.Columns[4].Width = 85;
        grid.Columns[5].Width = 85;
        grid.Columns[6].Width = 85;
        grid.Columns[7].Width = 85;
        grid.Columns[8].Width = 85;
        grid.Columns[9].Width = 85;
        page.Controls.Add(grid);

        if (compareProjectA == null || compareProjectB == null)
        {
            grid.Rows.Add("Pendiente", "", "Carga dos proyectos para comparar cubicación.", "", "", "", "", "", "", "");
            return page;
        }

        var a = BuildCompareCubicacionMap(compareProjectA);
        var b = BuildCompareCubicacionMap(compareProjectB);
        var keys = a.Keys.Union(b.Keys).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

        foreach (string key in keys)
        {
            a.TryGetValue(key, out var left);
            b.TryGetValue(key, out var right);

            string status = GetCubicacionCompareStatus(left, right);
            if (status == "Igual") continue;

            decimal cantA = left?.Cantidad ?? 0m;
            decimal cantB = right?.Cantidad ?? 0m;
            decimal totalA = left?.TotalUf ?? 0m;
            decimal totalB = right?.TotalUf ?? 0m;

            int row = grid.Rows.Add(status, left?.Codigo ?? right?.Codigo ?? key, left?.Descripcion ?? right?.Descripcion ?? "", left?.Unidad ?? right?.Unidad ?? "", FormatQty(cantA), FormatQty(cantB), FormatDecimalDelta(cantB - cantA), FormatUf(totalA), FormatUf(totalB), FormatUfDelta(totalB - totalA));
            PaintCompareStatusRow(grid.Rows[row], status);
        }

        if (grid.Rows.Count == 0)
            grid.Rows.Add("Sin cambios", "", "No se detectaron diferencias de cantidades o totales por material.", "", "", "", "", "", "", "");

        return page;
    }

    private TabPage BuildCompareNotasTab()
    {
        var page = new TabPage("Resumen técnico") { BackColor = Color.White };
        var text = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.White,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Monospace(9.5F),
            Text = BuildCompareTextReport()
        };
        page.Controls.Add(text);
        return page;
    }

    private void LoadCompareProject(string side)
    {
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = side == "A" ? "Cargar Proyecto A" : "Cargar Proyecto B",
                Filter = "Proyecto Presupuesto PRO (*.pepro;*.json)|*.pepro;*.json|Todos los archivos (*.*)|*.*",
                Multiselect = false
            };

            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            string json = File.ReadAllText(dialog.FileName, Encoding.UTF8);
            var data = JsonSerializer.Deserialize<ProjectFileData>(json, ProjectJsonOptions());
            if (data == null)
                throw new InvalidOperationException("El archivo no contiene un proyecto válido.");

            if (side == "A")
            {
                compareProjectA = data;
                compareProjectAPath = dialog.FileName;
            }
            else
            {
                compareProjectB = data;
                compareProjectBPath = dialog.FileName;
            }

            ClearWorkspaceControls();
            ShowComparador();
            status.Text = $"Proyecto {side} cargado para comparar: {Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Cargar proyecto para comparador", showUser: true);
        }
    }

    private void UseCurrentProjectAsCompareA()
    {
        try
        {
            SaveCurrentUiStateSafe();
            compareProjectA = CreateProjectSnapshot();
            compareProjectAPath = string.IsNullOrWhiteSpace(currentProjectPath) ? "Proyecto actual sin guardar" : currentProjectPath;
            ClearWorkspaceControls();
            ShowComparador();
            status.Text = "Proyecto actual cargado como Proyecto A.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Usar proyecto actual en comparador", showUser: true);
        }
    }

    private string CompareProjectName(ProjectFileData data)
    {
        return string.IsNullOrWhiteSpace(data.Proyecto?.Nombre) ? "Proyecto sin nombre" : data.Proyecto.Nombre.Trim();
    }

    private string NormalizeCompareKey(string text)
    {
        string value = (text ?? "").Trim().ToUpperInvariant();
        value = Regex.Replace(value, @"\s+", " ");
        return value;
    }

    private (decimal Material, decimal ManoObra, decimal Directo, decimal Gg, decimal Utilidad, decimal Venta, decimal UfM2, int Partidas, int Materiales, int LineasCubicacion) GetCompareTotals(ProjectFileData data)
    {
        var cost = services.BudgetCalculation.CalculateBudget(
            data.Cubicacion ?? new List<CubicacionRow>(),
            BudgetSettings.FromProject(data.Proyecto),
            data.Apus ?? new List<ApuRow>(),
            data.Itemizado ?? new List<ItemizadoRow>());

        decimal material = cost.MaterialesUf;
        decimal manoObra = cost.ManoObraUf;
        decimal directo = cost.CostoDirectoUf;
        decimal gg = cost.GastosGeneralesUf;
        decimal utilidad = cost.UtilidadUf;
        decimal venta = cost.TotalVentaUf;
        decimal ufM2 = cost.UfM2;

        int partidas = (data.Itemizado ?? new List<ItemizadoRow>()).Count(x => !x.EsTitulo);
        int materiales = data.Materiales?.Count ?? 0;
        int lineas = (data.Cubicacion ?? new List<CubicacionRow>()).Count(x => !string.IsNullOrWhiteSpace(x.Codigo));
        return (material, manoObra, directo, gg, utilidad, venta, ufM2, partidas, materiales, lineas);
    }

    private Dictionary<string, CompareItemInfo> BuildCompareItemMap(ProjectFileData data)
    {
        var itemRows = data.Itemizado ?? new List<ItemizadoRow>();
        var cubicacionRows = data.Cubicacion ?? new List<CubicacionRow>();

        var result = new Dictionary<string, CompareItemInfo>(StringComparer.OrdinalIgnoreCase);
        var itemKeyById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in itemRows.Where(x => !x.EsTitulo))
        {
            string visible = string.IsNullOrWhiteSpace(item.Item) ? item.Descripcion : item.Item;
            string key = NormalizeCompareKey(visible);
            if (string.IsNullOrWhiteSpace(key)) key = NormalizeCompareKey(item.Id ?? string.Empty);
            if (string.IsNullOrWhiteSpace(key)) continue;

            itemKeyById[item.Id ?? ""] = key;
            if (!result.ContainsKey(key))
            {
                result[key] = new CompareItemInfo
                {
                    Key = key,
                    Item = string.IsNullOrWhiteSpace(item.Item) ? key : item.Item,
                    Descripcion = item.Descripcion,
                    Unidad = item.Unidad,
                    Cantidad = item.Cantidad,
                    TotalUf = 0m
                };
            }
        }

        foreach (var row in cubicacionRows.Where(x => !string.IsNullOrWhiteSpace(x.Codigo)))
        {
            string key = "";
            if (!string.IsNullOrWhiteSpace(row.ItemId) && itemKeyById.TryGetValue(row.ItemId, out var mapped))
                key = mapped;
            else
                key = NormalizeCompareKey(row.ItemId);

            if (string.IsNullOrWhiteSpace(key)) key = "SIN ITEM";
            if (!result.ContainsKey(key))
            {
                result[key] = new CompareItemInfo
                {
                    Key = key,
                    Item = key,
                    Descripcion = "Partida no encontrada en itemizado",
                    Unidad = "",
                    Cantidad = 0m,
                    TotalUf = 0m
                };
            }

            result[key].TotalUf += row.Cantidad * (row.MatUf + row.MoUf);
        }

        return result;
    }

    private Dictionary<string, CompareMaterialInfo> BuildCompareMaterialMap(ProjectFileData data)
    {
        var result = new Dictionary<string, CompareMaterialInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var material in (data.Materiales ?? new List<MaterialRow>()).Where(x => !string.IsNullOrWhiteSpace(x.Codigo)))
        {
            string key = NormalizeCompareKey(material.Codigo);
            if (string.IsNullOrWhiteSpace(key) || result.ContainsKey(key)) continue;
            result[key] = new CompareMaterialInfo
            {
                Key = key,
                Codigo = material.Codigo,
                Descripcion = material.Descripcion,
                Unidad = material.Unidad,
                MatUf = material.MatUf,
                MoUf = material.MoUf
            };
        }
        return result;
    }

    private Dictionary<string, CompareCubicacionInfo> BuildCompareCubicacionMap(ProjectFileData data)
    {
        var result = new Dictionary<string, CompareCubicacionInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in (data.Cubicacion ?? new List<CubicacionRow>()).Where(x => !string.IsNullOrWhiteSpace(x.Codigo)))
        {
            string key = NormalizeCompareKey(row.Codigo);
            if (string.IsNullOrWhiteSpace(key)) continue;

            if (!result.ContainsKey(key))
            {
                result[key] = new CompareCubicacionInfo
                {
                    Key = key,
                    Codigo = row.Codigo,
                    Descripcion = row.Descripcion,
                    Unidad = row.Unidad,
                    Cantidad = 0m,
                    TotalUf = 0m
                };
            }

            result[key].Cantidad += row.Cantidad;
            result[key].TotalUf += row.Cantidad * (row.MatUf + row.MoUf);
        }
        return result;
    }

    private string GetPartidaCompareStatus(CompareItemInfo? left, CompareItemInfo? right)
    {
        if (left == null && right != null) return "Nueva";
        if (left != null && right == null) return "Eliminada";
        if (left == null || right == null) return "Sin datos";

        bool textChanged = !string.Equals(left.Descripcion, right.Descripcion, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(left.Unidad, right.Unidad, StringComparison.OrdinalIgnoreCase)
            || left.Cantidad != right.Cantidad;
        bool totalChanged = Math.Abs(left.TotalUf - right.TotalUf) > 0.000001m;
        return textChanged || totalChanged ? "Modificada" : "Igual";
    }

    private string GetMaterialCompareStatus(CompareMaterialInfo? left, CompareMaterialInfo? right)
    {
        if (left == null && right != null) return "Nuevo";
        if (left != null && right == null) return "Eliminado";
        if (left == null || right == null) return "Sin datos";

        decimal delta = right.UnitUf - left.UnitUf;
        if (Math.Abs(delta) > 0.000001m)
            return delta > 0 ? "Subió" : "Bajó";

        bool textChanged = !string.Equals(left.Descripcion, right.Descripcion, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(left.Unidad, right.Unidad, StringComparison.OrdinalIgnoreCase);
        return textChanged ? "Modificado" : "Igual";
    }

    private string GetCubicacionCompareStatus(CompareCubicacionInfo? left, CompareCubicacionInfo? right)
    {
        if (left == null && right != null) return "Nuevo";
        if (left != null && right == null) return "Eliminado";
        if (left == null || right == null) return "Sin datos";

        bool qtyChanged = Math.Abs(left.Cantidad - right.Cantidad) > 0.000001m;
        bool totalChanged = Math.Abs(left.TotalUf - right.TotalUf) > 0.000001m;
        return qtyChanged || totalChanged ? "Modificado" : "Igual";
    }

    private void PaintCompareStatusRow(DataGridViewRow row, string status)
    {
        if (status.Contains("Subió") || status.Contains("Nueva") || status.Contains("Nuevo"))
            row.DefaultCellStyle.BackColor = AppTheme.WarningSoft;
        else if (status.Contains("Bajó"))
            row.DefaultCellStyle.BackColor = AppTheme.SuccessSoft;
        else if (status.Contains("Elimin"))
            row.DefaultCellStyle.BackColor = AppTheme.ErrorSoft;
        else if (status.Contains("Modific"))
            row.DefaultCellStyle.BackColor = AppTheme.InfoSoft;
    }

    private void AddCompareSummaryRow(DataGridView grid, string concept, string a, string b, string delta)
    {
        grid.Rows.Add(concept, a, b, delta);
    }

    private string FormatUf(decimal value)
    {
        return value.ToString("N3") + " UF";
    }

    private string FormatUfDelta(decimal value)
    {
        return value.ToString("+#,##0.000;-#,##0.000;0.000") + " UF";
    }

    private string FormatDecimalDelta(decimal value)
    {
        return value.ToString("+#,##0.###;-#,##0.###;0");
    }

    private string FormatNumberDelta(int value)
    {
        return value.ToString("+#,##0;-#,##0;0");
    }

    private string BuildCompareTextReport()
    {
        if (compareProjectA == null || compareProjectB == null)
            return "Carga Proyecto A y Proyecto B para generar el resumen técnico.";

        var a = GetCompareTotals(compareProjectA);
        var b = GetCompareTotals(compareProjectB);
        decimal deltaVenta = b.Venta - a.Venta;
        decimal deltaPct = a.Venta != 0 ? deltaVenta / a.Venta * 100m : 0m;

        var partidasA = BuildCompareItemMap(compareProjectA);
        var partidasB = BuildCompareItemMap(compareProjectB);
        var materialesA = BuildCompareMaterialMap(compareProjectA);
        var materialesB = BuildCompareMaterialMap(compareProjectB);
        var cubA = BuildCompareCubicacionMap(compareProjectA);
        var cubB = BuildCompareCubicacionMap(compareProjectB);

        int partidasCamb = partidasA.Keys.Union(partidasB.Keys).Count(k =>
        {
            partidasA.TryGetValue(k, out var left);
            partidasB.TryGetValue(k, out var right);
            return GetPartidaCompareStatus(left, right) != "Igual";
        });

        int matSuben = materialesA.Keys.Union(materialesB.Keys).Count(k =>
        {
            materialesA.TryGetValue(k, out var left);
            materialesB.TryGetValue(k, out var right);
            return GetMaterialCompareStatus(left, right) == "Subió";
        });

        int matBajan = materialesA.Keys.Union(materialesB.Keys).Count(k =>
        {
            materialesA.TryGetValue(k, out var left);
            materialesB.TryGetValue(k, out var right);
            return GetMaterialCompareStatus(left, right) == "Bajó";
        });

        var topDeltas = cubA.Keys.Union(cubB.Keys)
            .Select(k =>
            {
                cubA.TryGetValue(k, out var left);
                cubB.TryGetValue(k, out var right);
                decimal leftTotal = left?.TotalUf ?? 0m;
                decimal rightTotal = right?.TotalUf ?? 0m;
                string code = left?.Codigo ?? right?.Codigo ?? k;
                string desc = left?.Descripcion ?? right?.Descripcion ?? "";
                return new { Codigo = code, Descripcion = desc, Delta = rightTotal - leftTotal };
            })
            .Where(x => Math.Abs(x.Delta) > 0.000001m)
            .OrderByDescending(x => Math.Abs(x.Delta))
            .Take(10)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("COMPARACIÓN DE PRESUPUESTOS");
        sb.AppendLine("========================================");
        sb.AppendLine($"Proyecto A: {CompareProjectName(compareProjectA)}");
        sb.AppendLine($"Proyecto B: {CompareProjectName(compareProjectB)}");
        sb.AppendLine();
        sb.AppendLine($"Total A: {FormatUf(a.Venta)}");
        sb.AppendLine($"Total B: {FormatUf(b.Venta)}");
        sb.AppendLine($"Delta total: {FormatUfDelta(deltaVenta)} ({deltaPct.ToString("+#,##0.00;-#,##0.00;0.00")}%)");
        sb.AppendLine();
        sb.AppendLine($"Partidas con cambios: {partidasCamb:N0}");
        sb.AppendLine($"Materiales que subieron: {matSuben:N0}");
        sb.AppendLine($"Materiales que bajaron: {matBajan:N0}");
        sb.AppendLine();
        sb.AppendLine("TOP 10 DIFERENCIAS POR MATERIAL CUBICADO");
        sb.AppendLine("----------------------------------------");
        if (topDeltas.Count == 0)
        {
            sb.AppendLine("Sin diferencias relevantes por material.");
        }
        else
        {
            foreach (var row in topDeltas)
                sb.AppendLine($"{row.Codigo,-18} {FormatUfDelta(row.Delta),14}  {row.Descripcion}");
        }
        sb.AppendLine();
        sb.AppendLine("Recomendación: revisar primero TOTAL VENTA, luego Partidas cambiadas y finalmente Materiales y precios.");
        return sb.ToString();
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowWorkflowKanban()
    {
        EnsureDefaultPartidaWorkflow();
        var card = CleanCard("KANBAN DEL WORKFLOW", "Arrastra partidas entre Borrador / En revisión / Aprobado para cambiar el estado operativo");
        workspace.Controls.Add(card);
        var board = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        for (int i = 0; i < 3; i++) board.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333F));
        card.Controls.Add(board);
        board.BringToFront();
        board.Controls.Add(BuildKanbanColumn(WorkflowDraft), 0, 0);
        board.Controls.Add(BuildKanbanColumn(WorkflowReview), 1, 0);
        board.Controls.Add(BuildKanbanColumn(WorkflowApproved), 2, 0);
    }

    private Control BuildKanbanColumn(string estado)
    {
        var root = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(248, 250, 253), Margin = AppTheme.Pad(AppTheme.SpaceSM), Padding = AppTheme.Pad(10) };
        root.Paint += (_, e) => DrawBorder(root, e.Graphics);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = root.BackColor };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(layout);
        int count = PartidaWorkflow.Count(x => WorkflowEquals(x.Estado, estado));
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"{estado.ToUpperInvariant()}  ·  {count}", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = WorkflowColor(estado), BackColor = root.BackColor, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var list = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Color.White, Font = AppTheme.Fonts.Table(), IntegralHeight = false, AllowDrop = true, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 54, Tag = estado };
        list.DrawItem += DrawKanbanItem;
        list.MouseDown += (s, e) => { if (list.SelectedItem is KanbanItem k) list.DoDragDrop(k.ItemId, DragDropEffects.Move); };
        list.DragEnter += (_, e) => { if (e.Data?.GetDataPresent(typeof(string)) == true) e.Effect = DragDropEffects.Move; };
        list.DragDrop += (_, e) =>
        {
            string id = Convert.ToString(e.Data?.GetData(typeof(string))) ?? "";
            if (string.IsNullOrWhiteSpace(id)) return;
            SetPartidaWorkflowState(id, estado, "Kanban");
            ShowWorkflowKanban();
        };
        foreach (var item in Itemizado.Where(x => !x.EsTitulo))
        {
            var wf = PartidaWorkflow.FirstOrDefault(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase));
            if (wf == null || !WorkflowEquals(wf.Estado, estado)) continue;
            list.Items.Add(new KanbanItem(item.Id, item.Item, item.Descripcion, item.Unidad, wf.Responsable));
        }
        layout.Controls.Add(list, 0, 1);
        return root;
    }

    private sealed record KanbanItem(string ItemId, string Item, string Descripcion, string Unidad, string Responsable)
    {
        public override string ToString() => $"{Item} · {Descripcion}";
    }

    private void DrawKanbanItem(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ListBox list || e.Index < 0 || e.Index >= list.Items.Count) return;
        var item = (KanbanItem)list.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        using var b = new SolidBrush(selected ? Color.FromArgb(229, 241, 255) : Color.White);
        e.Graphics.FillRectangle(b, e.Bounds);
        var title = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top + 6, e.Bounds.Width - 20, 18);
        var desc = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top + 25, e.Bounds.Width - 20, 18);
        TextRenderer.DrawText(e.Graphics, $"{item.Item} · {item.Unidad}", AppTheme.Fonts.Table(FontStyle.Bold), title, AppTheme.TextDark, TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, item.Descripcion, AppTheme.Fonts.Caption(), desc, AppTheme.Muted, TextFormatFlags.EndEllipsis);
    }

    private void EnsureDefaultPartidaWorkflow()
    {
        foreach (var item in Itemizado.Where(x => !x.EsTitulo))
        {
            if (PartidaWorkflow.Any(x => string.Equals(x.ItemId, item.Id, StringComparison.OrdinalIgnoreCase))) continue;
            PartidaWorkflow.Add(new PartidaWorkflowRow { ItemId = item.Id, Estado = WorkflowDraft, Responsable = UserDisplayName(), FechaCambio = DateTime.Now });
        }
        PartidaWorkflow.RemoveAll(x => !Itemizado.Any(i => string.Equals(i.Id, x.ItemId, StringComparison.OrdinalIgnoreCase)));
    }

    private bool WorkflowEquals(string a, string b) => string.Equals(NormalizePartidaWorkflow(a), NormalizePartidaWorkflow(b), StringComparison.OrdinalIgnoreCase);

    private string NormalizePartidaWorkflow(string? estado)
    {
        string s = (estado ?? "").Trim().ToLowerInvariant();
        if (s.Contains("apro")) return WorkflowApproved;
        if (s.Contains("revi")) return WorkflowReview;
        return WorkflowDraft;
    }

    private Color WorkflowColor(string estado)
    {
        estado = NormalizePartidaWorkflow(estado);
        if (estado == WorkflowApproved) return AppTheme.Green;
        if (estado == WorkflowReview) return AppTheme.Orange;
        return AppTheme.Blue;
    }

    private void SetPartidaWorkflowState(string itemId, string estado, string origin)
    {
        EnsureDefaultPartidaWorkflow();
        var wf = PartidaWorkflow.FirstOrDefault(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
        if (wf == null) return;
        string previous = wf.Estado;
        string next = NormalizePartidaWorkflow(estado);
        if (WorkflowEquals(previous, next)) return;
        wf.Estado = next;
        wf.Responsable = UserDisplayName();
        wf.FechaCambio = DateTime.Now;
        PartidaTimeline.Add(new PartidaChangeTimelineRow
        {
            ItemId = itemId,
            Fecha = DateTime.Now,
            Usuario = UserDisplayName(),
            Campo = "Workflow",
            ValorAnterior = previous,
            ValorNuevo = next,
            DeltaCostoUf = 0m,
            Origen = origin
        });
        MarkProjectDirty("project_info");
    }

    private void ShowPartidaTimeline()
    {
        EnsureTimelineFromVersions();
        var card = CleanCard("TIMELINE DE CAMBIOS POR PARTIDA", "Historial de cantidades, precios y delta de costo por partida individual");
        workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root);
        root.BringToFront();
        var filter = new ComboBox { Dock = DockStyle.Left, Width = 420, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        filter.Items.Add("Todas las partidas");
        foreach (var item in Itemizado.Where(x => !x.EsTitulo)) filter.Items.Add(new FeatureComboItem(item.Id, $"{item.Item} · {item.Descripcion}"));
        filter.SelectedIndex = 0;
        root.Controls.Add(filter, 0, 0);
        var grid = BuildTimelineGrid(null);
        root.Controls.Add(grid, 0, 1);
        filter.SelectedIndexChanged += (_, _) =>
        {
            root.Controls.Remove(grid);
            grid.Dispose();
            string? id = filter.SelectedItem is FeatureComboItem ci ? ci.Id : null;
            grid = BuildTimelineGrid(id);
            root.Controls.Add(grid, 0, 1);
        };
    }

    private sealed record FeatureComboItem(string Id, string Text)
    {
        public override string ToString() => Text;
    }

    private DataGridView BuildTimelineGrid(string? itemId)
    {
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Fecha", "FECHA");
        grid.Columns.Add("Item", "ITEM");
        grid.Columns.Add("Usuario", "USUARIO");
        grid.Columns.Add("Campo", "CAMPO");
        grid.Columns.Add("Anterior", "ANTES");
        grid.Columns.Add("Nuevo", "DESPUÉS");
        grid.Columns.Add("Delta", "DELTA UF");
        var itemMap = Itemizado.ToDictionary(x => x.Id, x => x, StringComparer.OrdinalIgnoreCase);
        foreach (var row in PartidaTimeline.Where(x => string.IsNullOrWhiteSpace(itemId) || string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Fecha).Take(500))
        {
            itemMap.TryGetValue(row.ItemId, out var item);
            int idx = grid.Rows.Add(row.Fecha.ToString("dd/MM/yyyy HH:mm"), item?.Item ?? "", row.Usuario, row.Campo, row.ValorAnterior, row.ValorNuevo, row.DeltaCostoUf.ToString("+0.000;-0.000;0.000"));
            if (row.DeltaCostoUf > 0) grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 248, 225);
            if (row.DeltaCostoUf < 0) grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(232, 245, 233);
        }
        return grid;
    }

    private void EnsureTimelineFromVersions()
    {
        if (PartidaTimeline.Any(x => x.Origen == "Versiones")) return;
        if (BudgetVersions.Count < 2) return;
        var ordered = BudgetVersions.OrderBy(x => x.FechaCreacion).ToList();
        for (int i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var curr = ordered[i];
            var prevByItem = (prev.Snapshot?.Cubicacion ?? new List<CubicacionRow>()).GroupBy(x => x.ItemId).ToDictionary(g => g.Key ?? "", g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
            var currByItem = (curr.Snapshot?.Cubicacion ?? new List<CubicacionRow>()).GroupBy(x => x.ItemId).ToDictionary(g => g.Key ?? "", g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
            foreach (string id in prevByItem.Keys.Union(currByItem.Keys, StringComparer.OrdinalIgnoreCase).Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                decimal old = prevByItem.TryGetValue(id, out var o) ? o : 0m;
                decimal neu = currByItem.TryGetValue(id, out var n) ? n : 0m;
                if (old == neu) continue;
                PartidaTimeline.Add(new PartidaChangeTimelineRow
                {
                    ItemId = id,
                    Fecha = curr.FechaCreacion,
                    Usuario = string.IsNullOrWhiteSpace(curr.CreadoPor) ? UserDisplayName() : curr.CreadoPor,
                    Campo = "Costo versión",
                    ValorAnterior = FormatUf(old),
                    ValorNuevo = FormatUf(neu),
                    DeltaCostoUf = neu - old,
                    Origen = "Versiones"
                });
            }
        }
    }

    private void ShowProactiveAlertsConfig()
    {
        EnsureDefaultProactiveAlertRules();
        var card = CleanCard("ALERTAS PROACTIVAS CONFIGURABLES", "Define umbrales propios para costo, variación y partidas pendientes de APU");
        workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        card.Controls.Add(root);
        root.BringToFront();
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Ejemplos: costo > X UF, varianza > X%, más de N partidas sin APU.", Font = AppTheme.Fonts.Body(), ForeColor = AppTheme.Muted, BackColor = Color.White }, 0, 0);
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.Columns.Add("Id", "ID");
        grid.Columns.Add("Activa", "ACTIVA");
        grid.Columns.Add("Nombre", "NOMBRE");
        grid.Columns.Add("Tipo", "TIPO");
        grid.Columns.Add("Umbral", "UMBRAL");
        grid.Columns.Add("Severidad", "SEVERIDAD");
        grid.Columns.Add("Mensaje", "MENSAJE");
        grid.Columns["Id"].Visible = false;
        foreach (var rule in ProactiveAlertRules)
            grid.Rows.Add(rule.Id, rule.Activa ? "Sí" : "No", rule.Nombre, rule.Tipo, rule.Umbral.ToString("N2"), rule.Severidad, rule.Mensaje);
        root.Controls.Add(grid, 0, 1);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White };
        var save = ActionButton("Guardar reglas", AppTheme.Navy, Color.White, 140);
        var eval = ActionButton("Evaluar ahora", Color.White, AppTheme.Navy, 130);
        save.Click += (_, _) =>
        {
            SaveProactiveRulesFromGrid(grid);
            UserPreferencesStore.Save(_prefs);
            MarkProjectDirty("project_info");
            MessageBox.Show("Reglas guardadas.", "Alertas", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        eval.Click += (_, _) => ShowProactiveAlertResults();
        footer.Controls.Add(save);
        footer.Controls.Add(eval);
        root.Controls.Add(footer, 0, 2);
    }

    private void EnsureDefaultProactiveAlertRules()
    {
        if (ProactiveAlertRules.Count > 0) return;
        ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Costo total supera umbral", Tipo = "CostoTotalUf", Umbral = _prefs.BudgetTotalAlertUf, Severidad = "Crítica", Mensaje = "El presupuesto supera el monto máximo definido." });
        ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Varianza sobre base", Tipo = "VariacionPct", Umbral = _prefs.BudgetVarianceAlertThresholdPct <= 0m ? 8m : _prefs.BudgetVarianceAlertThresholdPct, Severidad = "Advertencia", Mensaje = "La desviación contra el presupuesto base supera el umbral." });
        ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Partidas sin APU", Tipo = "PartidasSinApu", Umbral = _prefs.PartidasSinApuAlertThreshold <= 0 ? 3 : _prefs.PartidasSinApuAlertThreshold, Severidad = "Advertencia", Mensaje = "Hay demasiadas partidas sin análisis de precio unitario." });
        ProactiveAlertRules.Add(new ProactiveAlertRuleRow { Nombre = "Precios vencidos", Tipo = "PrecioVencido", Umbral = ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : ProjectInfo.PriceExpiryCriticalDays, Severidad = "Advertencia", Mensaje = "Hay materiales con precio vencido que deben actualizarse antes de ofertar." });
    }

    private void SaveProactiveRulesFromGrid(DataGridView grid)
    {
        ProactiveAlertRules.Clear();
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (row.IsNewRow) continue;
            string name = Convert.ToString(row.Cells["Nombre"].Value) ?? "";
            if (string.IsNullOrWhiteSpace(name)) continue;
            ProactiveAlertRules.Add(new ProactiveAlertRuleRow
            {
                Id = Convert.ToString(row.Cells["Id"].Value) ?? Guid.NewGuid().ToString("N"),
                Activa = !string.Equals(Convert.ToString(row.Cells["Activa"].Value), "No", StringComparison.OrdinalIgnoreCase),
                Nombre = name.Trim(),
                Tipo = Convert.ToString(row.Cells["Tipo"].Value) ?? "CostoTotalUf",
                Umbral = ParseDecimal(Convert.ToString(row.Cells["Umbral"].Value) ?? "0"),
                Severidad = Convert.ToString(row.Cells["Severidad"].Value) ?? "Advertencia",
                Mensaje = Convert.ToString(row.Cells["Mensaje"].Value) ?? ""
            });
        }
        var costRule = ProactiveAlertRules.FirstOrDefault(x => x.Tipo == "CostoTotalUf");
        var varRule = ProactiveAlertRules.FirstOrDefault(x => x.Tipo == "VariacionPct");
        var apuRule = ProactiveAlertRules.FirstOrDefault(x => x.Tipo == "PartidasSinApu");
        if (costRule != null) _prefs.BudgetTotalAlertUf = costRule.Umbral;
        if (varRule != null) _prefs.BudgetVarianceAlertThresholdPct = varRule.Umbral;
        if (apuRule != null) _prefs.PartidasSinApuAlertThreshold = (int)Math.Round(apuRule.Umbral);
    }

    private void ShowProactiveAlertResults()
    {
        var alerts = EvaluateProactiveAlerts();
        MessageBox.Show(alerts.Count == 0 ? "Sin alertas activas." : string.Join(Environment.NewLine, alerts.Select(x => "• " + x)), "Alertas proactivas", MessageBoxButtons.OK, alerts.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private List<string> EvaluateProactiveAlerts()
    {
        EnsureDefaultProactiveAlertRules();
        var alerts = new List<string>();
        var cost = GetFullCostBreakdown();
        var variance = AnalyzeVariance();
        int partidasSinApu = Itemizado.Count(i => !i.EsTitulo && !Apus.Any(a => string.Equals(a.ItemId, i.Id, StringComparison.OrdinalIgnoreCase)));
        foreach (var rule in ProactiveAlertRules.Where(x => x.Activa))
        {
            bool hit = rule.Tipo switch
            {
                "CostoTotalUf" => rule.Umbral > 0m && cost.TotalVentaUf >= rule.Umbral,
                "VariacionPct" => Math.Abs(variance.DeltaActualVsBasePct) >= rule.Umbral,
                "PartidasSinApu" => partidasSinApu > rule.Umbral,
                "MaterialesSinPrecio" => Materiales.Count(x => x.MatUf <= 0m && x.MoUf <= 0m) > rule.Umbral,
                "PrecioVencido" => Materiales.Count(x => x.PrecioAntiguedadDias >= (rule.Umbral <= 0m ? 180m : rule.Umbral)) > 0,
                _ => false
            };
            if (hit) alerts.Add($"{rule.Severidad}: {rule.Nombre} — {rule.Mensaje}");
        }
        return alerts;
    }

    private void ShowIntelligentExcelImportPreview()
    {
        try
        {
            using var dialog = new OpenFileDialog { Title = "Importación Excel inteligente", Filter = "Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            using var wb = new XLWorkbook(dialog.FileName);
            var ws = wb.Worksheets.First();
            var range = ws.RangeUsed();
            if (range == null) { MessageBox.Show("El archivo no tiene datos.", "Importación", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var rows = range.RowsUsed().Take(120).ToList();
            if (rows.Count == 0) return;
            var headers = rows.First().Cells().Select(c => c.GetString().Trim()).ToList();
            var map = BuildExcelColumnMap(headers);
            using var preview = new Form { Text = "Preview de importación inteligente", StartPosition = FormStartPosition.CenterParent, Size = new Size(1100, 720), BackColor = AppTheme.Panel };
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            preview.Controls.Add(root);
            root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"Hoja: {ws.Name} · columnas detectadas: {string.Join(", ", map.Select(kv => kv.Key + "=" + kv.Value))}", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel }, 0, 0);
            var grid = MakeGrid();
            grid.Dock = DockStyle.Fill;
            foreach (var h in headers.Take(12)) grid.Columns.Add(SafeColumnName(h), h);
            foreach (var r in rows.Skip(1).Take(80)) grid.Rows.Add(r.Cells(1, Math.Min(headers.Count, 12)).Select(c => c.GetString()).Cast<object>().ToArray());
            root.Controls.Add(grid, 0, 1);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
            var importItem = ActionButton("Importar como itemizado", AppTheme.Navy, Color.White, 180);
            var importMat = ActionButton("Importar como materiales", AppTheme.Green, Color.White, 180);
            var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 100);
            cancel.Click += (_, _) => preview.Close();
            importItem.Click += (_, _) => { ImportPreviewAsItemizado(rows, headers, map); preview.Close(); };
            importMat.Click += (_, _) => { ImportPreviewAsMaterials(rows, headers, map); preview.Close(); };
            footer.Controls.Add(importMat); footer.Controls.Add(importItem); footer.Controls.Add(cancel);
            root.Controls.Add(footer, 0, 2);
            preview.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Importación Excel inteligente", showUser: true);
        }
    }

    private Dictionary<string, int> BuildExcelColumnMap(List<string> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Count; i++)
        {
            string h = (headers[i] ?? "").ToLowerInvariant();
            if (!map.ContainsKey("item") && (h.Contains("item") || h.Contains("ítem") || h.Contains("wbs"))) map["item"] = i + 1;
            if (!map.ContainsKey("descripcion") && (h.Contains("desc") || h.Contains("glosa") || h.Contains("partida"))) map["descripcion"] = i + 1;
            if (!map.ContainsKey("unidad") && (h.Contains("unidad") || h == "ud" || h == "u")) map["unidad"] = i + 1;
            if (!map.ContainsKey("cantidad") && h.Contains("cant")) map["cantidad"] = i + 1;
            if (!map.ContainsKey("codigo") && (h.Contains("codigo") || h.Contains("código") || h == "cod")) map["codigo"] = i + 1;
            if (!map.ContainsKey("precio") && (h.Contains("precio") || h.Contains("uf") || h.Contains("valor"))) map["precio"] = i + 1;
        }
        return map;
    }

    private void ImportPreviewAsItemizado(List<IXLRangeRow> rows, List<string> headers, Dictionary<string, int> map)
    {
        int imported = 0;
        var existing = new HashSet<string>(Itemizado.Select(x => (x.Item + "|" + x.Descripcion).ToLowerInvariant()));
        foreach (var r in rows.Skip(1))
        {
            string desc = CellString(r, map, "descripcion");
            if (string.IsNullOrWhiteSpace(desc)) continue;
            string item = CellString(r, map, "item");
            string key = (item + "|" + desc).ToLowerInvariant();
            if (existing.Contains(key)) continue;
            Itemizado.Add(new ItemizadoRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Item = string.IsNullOrWhiteSpace(item) ? (Itemizado.Count + 1).ToString(CultureInfo.InvariantCulture) : item,
                WBSCode = item,
                Descripcion = desc,
                Unidad = string.IsNullOrWhiteSpace(CellString(r, map, "unidad")) ? "GL" : CellString(r, map, "unidad").ToUpperInvariant(),
                Cantidad = Math.Max(0m, ParseDecimal(CellString(r, map, "cantidad")))
            });
            imported++;
        }
        MarkProjectDirty("itemizado");
        status.Text = $"Importación inteligente: {imported:N0} partidas agregadas.";
        MessageBox.Show($"Se importaron {imported:N0} partidas nuevas. Duplicados fueron omitidos.", "Importación inteligente", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ImportPreviewAsMaterials(List<IXLRangeRow> rows, List<string> headers, Dictionary<string, int> map)
    {
        int added = 0, merged = 0;
        foreach (var r in rows.Skip(1))
        {
            string code = CellString(r, map, "codigo");
            string desc = CellString(r, map, "descripcion");
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(desc)) continue;
            var existing = Materiales.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(code));
            decimal price = ParseDecimal(CellString(r, map, "precio"));
            if (existing != null)
            {
                existing.Descripcion = string.IsNullOrWhiteSpace(desc) ? existing.Descripcion : desc;
                if (price > 0m) existing.MatUf = price;
                existing.FechaPrecio = DateTime.Today;
                merged++;
            }
            else
            {
                Materiales.Add(new MaterialRow
                {
                    Codigo = string.IsNullOrWhiteSpace(code) ? "MAT-" + (Materiales.Count + 1).ToString("0000") : code,
                    Descripcion = string.IsNullOrWhiteSpace(desc) ? "Material importado" : desc,
                    Unidad = string.IsNullOrWhiteSpace(CellString(r, map, "unidad")) ? "UN" : CellString(r, map, "unidad").ToUpperInvariant(),
                    MatUf = price,
                    FechaPrecio = DateTime.Today,
                    OrigenPrecio = "Importación inteligente"
                });
                added++;
            }
        }
        InvalidateMaterialSearchIndex();
        MarkProjectDirty("materiales");
        MessageBox.Show($"Materiales agregados: {added:N0}\nMateriales actualizados/merge: {merged:N0}", "Importación inteligente", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static string SafeColumnName(string value)
    {
        string s = new string((value ?? "Col").Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
        return string.IsNullOrWhiteSpace(s) ? "Col" : s;
    }

    private static string CellString(IXLRangeRow row, Dictionary<string, int> map, string key)
        => map.TryGetValue(key, out int col) ? row.Cell(col).GetString().Trim() : "";

    private void ShowExecutiveReportPage()
    {
        var card = CleanCard("REPORTE EJECUTIVO AUTOMÁTICO", "PDF de una página con KPIs, workflow, varianza y firma digital");
        workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        card.Controls.Add(root); root.BringToFront();
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Genera un PDF ejecutivo de una página para cliente: total venta, margen, estado de workflow, alertas y firma/hash.", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = Color.White }, 0, 0);
        root.Controls.Add(BuildExecutiveReportPreview(), 0, 1);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White };
        var export = ActionButton("Exportar PDF ejecutivo", AppTheme.Navy, Color.White, 190);
        export.Click += (_, _) => ExportExecutiveOnePagePdf();
        footer.Controls.Add(export);
        root.Controls.Add(footer, 0, 2);
    }

    private Control BuildExecutiveReportPreview()
    {
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Concepto", "CONCEPTO");
        grid.Columns.Add("Valor", "VALOR");
        var cost = GetFullCostBreakdown();
        var variance = AnalyzeVariance();
        var alerts = EvaluateProactiveAlerts();
        grid.Rows.Add("Proyecto", ProjectTitle());
        grid.Rows.Add("Cliente", currentClientName);
        grid.Rows.Add("Total venta", FormatMoneyFromUf(cost.TotalVentaUf));
        grid.Rows.Add("Margen real", cost.MargenRealPct.ToString("N1") + "%");
        grid.Rows.Add("Estado presupuesto", currentBudgetStatus);
        grid.Rows.Add("Varianza", variance.DeltaActualVsBasePct.ToString("+0.0;-0.0;0.0") + "%");
        grid.Rows.Add("Alertas activas", alerts.Count.ToString("N0"));
        grid.Rows.Add("Firma", BuildExecutiveSignatureHash(cost.TotalVentaUf, variance.DeltaActualVsBaseUf));
        return grid;
    }

    private void ExportExecutiveOnePagePdf()
    {
        try
        {
            using var dialog = new SaveFileDialog { Title = "Exportar reporte ejecutivo", Filter = "PDF (*.pdf)|*.pdf", FileName = SafeFileName(ProjectTitle()) + "_reporte_ejecutivo.pdf" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var cost = GetFullCostBreakdown();
            var variance = AnalyzeVariance();
            var alerts = EvaluateProactiveAlerts();
            var sb = new StringBuilder();
            AppendText(sb, 48, 790, "REPORTE EJECUTIVO", 18, true, AppTheme.Navy);
            AppendText(sb, 48, 762, ProjectTitle(), 13, true, AppTheme.TextDark);
            AppendText(sb, 48, 742, "Cliente: " + currentClientName + " · Fecha: " + DateTime.Today.ToString("dd/MM/yyyy"), 9, false, AppTheme.Muted);
            AppendText(sb, 48, 700, "Total venta", 9, true, AppTheme.Muted);
            AppendText(sb, 48, 674, FormatMoneyFromUf(cost.TotalVentaUf), 20, true, AppTheme.Blue);
            AppendText(sb, 260, 700, "Margen real", 9, true, AppTheme.Muted);
            AppendText(sb, 260, 674, cost.MargenRealPct.ToString("N1") + "%", 20, true, AppTheme.Green);
            AppendText(sb, 420, 700, "Estado", 9, true, AppTheme.Muted);
            AppendText(sb, 420, 674, currentBudgetStatus, 16, true, AppTheme.Navy);
            AppendText(sb, 48, 628, "Varianza vs base: " + variance.DeltaActualVsBasePct.ToString("+0.0;-0.0;0.0") + "%  (" + FormatUfDelta(variance.DeltaActualVsBaseUf) + ")", 11, true, VarianceColor(variance.DeltaActualVsBasePct, _prefs.BudgetVarianceAlertThresholdPct));
            AppendText(sb, 48, 594, "Workflow", 12, true, AppTheme.Navy);
            EnsureDefaultPartidaWorkflow();
            int draft = PartidaWorkflow.Count(x => WorkflowEquals(x.Estado, WorkflowDraft));
            int review = PartidaWorkflow.Count(x => WorkflowEquals(x.Estado, WorkflowReview));
            int approved = PartidaWorkflow.Count(x => WorkflowEquals(x.Estado, WorkflowApproved));
            AppendText(sb, 48, 572, $"Borrador: {draft} · En revisión: {review} · Aprobado: {approved}", 10, false, AppTheme.TextDark);
            AppendText(sb, 48, 532, "Alertas", 12, true, AppTheme.Navy);
            int y = 510;
            foreach (string alert in alerts.Take(6)) { AppendText(sb, 58, y, "• " + alert, 9, false, AppTheme.Red, 480); y -= 18; }
            if (alerts.Count == 0) AppendText(sb, 58, y, "Sin alertas activas.", 9, false, AppTheme.Green);
            string hash = BuildExecutiveSignatureHash(cost.TotalVentaUf, variance.DeltaActualVsBaseUf);
            AppendText(sb, 48, 86, "Firma digital/hash: " + hash, 8, false, AppTheme.Muted, 500);
            AppendText(sb, 48, 66, "Generado por Presupuesto Eléctrico PRO · " + UserDisplayName(), 8, false, AppTheme.Muted, 500);
            WritePdf(dialog.FileName, new List<string> { sb.ToString() }, logo: null);
            status.Text = "Reporte ejecutivo PDF exportado.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Reporte ejecutivo automático", showUser: true);
        }
    }

    private string BuildExecutiveSignatureHash(decimal total, decimal delta)
    {
        string raw = $"{ProjectTitle()}|{currentClientName}|{total:0.0000}|{delta:0.0000}|{currentBudgetStatus}|{UserDisplayName()}";
        using var sha = System.Security.Cryptography.SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(raw)))[..20];
    }

    private void ShowVisualVersionDiff()
    {
        var card = CleanCard("COMPARADOR DE VERSIONES VISUAL", "Diff lado a lado entre dos versiones: agregadas, eliminadas y modificadas por color");
        workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root); root.BringToFront();
        var selectors = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White };
        var a = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        var b = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        foreach (var v in BudgetVersions.OrderBy(x => x.FechaCreacion)) { a.Items.Add(new FeatureComboItem(v.Id, v.Codigo + " · " + v.Nombre)); b.Items.Add(new FeatureComboItem(v.Id, v.Codigo + " · " + v.Nombre)); }
        if (a.Items.Count > 0) a.SelectedIndex = 0;
        if (b.Items.Count > 1) b.SelectedIndex = 1; else if (b.Items.Count > 0) b.SelectedIndex = 0;
        var refresh = ActionButton("Comparar", AppTheme.Navy, Color.White, 110);
        selectors.Controls.Add(new Label { Text = "Versión A", Width = 70, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(), ForeColor = AppTheme.Muted });
        selectors.Controls.Add(a);
        selectors.Controls.Add(new Label { Text = "Versión B", Width = 70, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(), ForeColor = AppTheme.Muted });
        selectors.Controls.Add(b);
        selectors.Controls.Add(refresh);
        root.Controls.Add(selectors, 0, 0);
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Verde = agregado · Rojo = eliminado · Amarillo = modificado", Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted, BackColor = Color.White }, 0, 1);
        var grid = BuildVisualDiffGrid(SelectedVersion(a), SelectedVersion(b));
        root.Controls.Add(grid, 0, 2);
        refresh.Click += (_, _) =>
        {
            root.Controls.Remove(grid);
            grid.Dispose();
            grid = BuildVisualDiffGrid(SelectedVersion(a), SelectedVersion(b));
            root.Controls.Add(grid, 0, 2);
        };
    }

    private BudgetVersionRow? SelectedVersion(ComboBox box)
        => box.SelectedItem is FeatureComboItem ci ? BudgetVersions.FirstOrDefault(x => x.Id == ci.Id) : null;

    private DataGridView BuildVisualDiffGrid(BudgetVersionRow? va, BudgetVersionRow? vb)
    {
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Estado", "ESTADO");
        grid.Columns.Add("Item", "ITEM");
        grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        grid.Columns.Add("A", "VERSIÓN A UF");
        grid.Columns.Add("B", "VERSIÓN B UF");
        grid.Columns.Add("Delta", "DELTA UF");
        if (va == null || vb == null)
        {
            grid.Rows.Add("Sin datos", "", "Necesitas al menos dos versiones guardadas.", "", "", "");
            return grid;
        }
        var aRows = VersionTotalsByItem(va);
        var bRows = VersionTotalsByItem(vb);
        var itemMap = Itemizado.ToDictionary(x => x.Id, x => x, StringComparer.OrdinalIgnoreCase);
        foreach (string id in aRows.Keys.Union(bRows.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
        {
            decimal old = aRows.TryGetValue(id, out var o) ? o : 0m;
            decimal neu = bRows.TryGetValue(id, out var n) ? n : 0m;
            string estado = old == 0m && neu > 0m ? "Agregado" : old > 0m && neu == 0m ? "Eliminado" : old != neu ? "Modificado" : "Sin cambio";
            if (estado == "Sin cambio") continue;
            itemMap.TryGetValue(id, out var item);
            int idx = grid.Rows.Add(estado, item?.Item ?? "", item?.Descripcion ?? id, old.ToString("N3"), neu.ToString("N3"), (neu - old).ToString("+0.000;-0.000;0.000"));
            grid.Rows[idx].DefaultCellStyle.BackColor = estado switch
            {
                "Agregado" => Color.FromArgb(232, 245, 233),
                "Eliminado" => Color.FromArgb(255, 235, 238),
                _ => Color.FromArgb(255, 248, 225)
            };
        }
        return grid;
    }

    private Dictionary<string, decimal> VersionTotalsByItem(BudgetVersionRow version)
        => (version.Snapshot?.Cubicacion ?? new List<CubicacionRow>())
            .GroupBy(x => x.ItemId ?? "")
            .Where(g => !string.IsNullOrWhiteSpace(g.Key))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);

    private void AddElectricalPartidaFromCommandPalette()
    {
        PushUndoPoint("Nueva partida eléctrica desde Command Palette");
        AddItemizadoBelow("Nueva partida eléctrica", "GL");
        MarkProjectDirty("itemizado");
        Navigate("Itemizado");
    }

    private void ChangeBudgetStatusFromCommandPalette(string statusName)
    {
        SetBudgetWorkflowStatus(statusName, markDirty: true, addHistory: true, note: "Command Palette");
        status.Text = "Estado cambiado desde Command Palette: " + statusName;
    }
}

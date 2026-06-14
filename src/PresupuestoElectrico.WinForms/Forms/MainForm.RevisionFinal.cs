using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{

    private FinalReviewSummary BuildCurrentFinalReviewSummary(bool forceRefresh = false)
    {
        // PERF Hist.: ValidationService es costoso porque recorre itemizado, cubicación, APUs y OC.
        // Se calcula una sola vez por versión del estado del proyecto y se reutiliza en Dashboard,
        // Revisión final, alertas y exportaciones hasta que MarkProjectDirty/Invalidate lo invalide.
        return GetCachedFinalReviewSummary(forceRefresh);
    }

    private void ShowRevisionFinal()
    {
        SaveCurrentUiStateSafe();
        ClearWorkspaceControls();

        var summary = BuildCurrentFinalReviewSummary();
        var card = CleanCard("REVISION TECNICA Y COMERCIAL", "Alertas, validaciones y checklist antes de entregar");
        workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0),
            BackColor = BudgetSurface
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        card.Controls.Add(root);
        root.BringToFront();

        root.Controls.Add(BuildFinalReviewKpis(summary), 0, 0);
        root.Controls.Add(BuildFinalReviewActions(summary), 0, 1);

        gridRevisionFinal = MakeGrid();
        gridRevisionFinal.Dock = DockStyle.Fill;
        gridRevisionFinal.ReadOnly = true;
        gridRevisionFinal.AllowUserToAddRows = false;
        gridRevisionFinal.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        gridRevisionFinal.CellContentClick += (_, e) => HandleFinalReviewGridClick(e);
        gridRevisionFinal.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) CorrectFinalReviewIssueFromRow(e.RowIndex);
        };
        root.Controls.Add(gridRevisionFinal, 0, 2);
        LoadFinalReviewGrid(summary);

        root.Controls.Add(BuildFinalReviewFooter(summary), 0, 3);

        string suffix = string.IsNullOrWhiteSpace(pendingFinalReviewExport)
            ? ""
            : $" / exportacion solicitada: {pendingFinalReviewExport}";
        status.Text = $"Revision final: {summary.CriticalCount:N0} criticos / {summary.WarningCount:N0} advertencias{suffix}";
    }

    private Control BuildFinalReviewKpis(FinalReviewSummary summary)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0, 0, 0, 8)
        };
        for (int i = 0; i < 6; i++)
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 6F));

        panel.Controls.Add(FinalReviewKpi("Estado", summary.ReadyToExport ? "LISTO" : "BLOQUEADO", summary.ReadyToExport ? "Sin bloqueantes" : "Corrige bloqueantes", summary.ReadyToExport ? AppTheme.Green : AppTheme.Red), 0, 0);
        panel.Controls.Add(FinalReviewKpi("Bloqueantes", summary.BlockingCount.ToString("N0"), "Impiden oferta final", summary.BlockingCount == 0 ? AppTheme.Green : AppTheme.Red), 1, 0);
        panel.Controls.Add(FinalReviewKpi("Criticos", summary.CriticalCount.ToString("N0"), "Revisar antes de ofertar", summary.CriticalCount == 0 ? AppTheme.Green : AppTheme.Orange), 2, 0);
        panel.Controls.Add(FinalReviewKpi("Advertencias", summary.WarningCount.ToString("N0"), "Areas / trazabilidad", summary.WarningCount == 0 ? AppTheme.Green : AppTheme.Orange), 3, 0);
        panel.Controls.Add(FinalReviewKpi("Confianza", summary.ConfidencePct.ToString("N0") + "%", "Score de revision", summary.ConfidencePct >= 85m ? AppTheme.Green : AppTheme.Orange), 4, 0);
        panel.Controls.Add(FinalReviewKpi("Total hallazgos", summary.TotalIssues.ToString("N0"), "Checklist completo", AppTheme.Blue), 5, 0);

        return panel;
    }

    private Control FinalReviewKpi(string title, string value, string sub, Color accent)
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = AppTheme.Pad(5),
            Padding = AppTheme.Pad(AppTheme.SpaceSM),
            BackColor = Color.FromArgb(250, 252, 255)
        };
        p.Paint += (_, e) =>
        {
            DrawCard(p, e.Graphics);
            using var brush = new SolidBrush(accent);
            e.Graphics.FillRectangle(brush, 0, 0, 5, p.Height);
        };

        p.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Text = AppTheme.ToDisplaySentenceCase(title),
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft
        });
        p.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = value,
            ForeColor = accent,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        });
        p.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = sub,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true
        });

        string help = FinalReviewKpiHelpText(title);
        SetContextualToolTipRecursive(p, help);
        AddHelpGlyph(p, help, accent, Color.FromArgb(245, 249, 255));

        return p;
    }

    private Control BuildFinalReviewActions(FinalReviewSummary summary)
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0, 0, 0, 8)
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 540));

        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.White,
            Padding = AppTheme.Pad(0, 8, 0, 8)
        };

        void AddFilter(string label, string filter)
        {
            var btn = ActionButton(label, string.Equals(finalReviewFilter, filter, StringComparison.OrdinalIgnoreCase) ? AppTheme.Navy : Color.White, string.Equals(finalReviewFilter, filter, StringComparison.OrdinalIgnoreCase) ? Color.White : AppTheme.Navy, Math.Max(90, Math.Min(160, label.Length * 8 + 34)));
            btn.Click += (_, _) =>
            {
                finalReviewFilter = filter;
                ShowRevisionFinal();
            };
            filters.Controls.Add(btn);
        }

        AddFilter($"Todos {summary.TotalIssues:N0}", "Todos");
        AddFilter($"Bloqueantes {summary.BlockingCount:N0}", "Bloqueantes");
        AddFilter($"Criticos {summary.CriticalCount:N0}", "Criticos");
        AddFilter($"Precios {summary.MaterialsWithoutPrice:N0}", "Precios");
        AddFilter($"Areas {summary.AreasNotAssigned:N0}", "Areas");
        AddFilter($"APU {summary.MissingApus:N0}", "Apu");
        bar.Controls.Add(filters, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.White,
            Padding = AppTheme.Pad(0, 8, 0, 8)
        };
        var pdf = ActionButton("Exportar PDF", summary.ReadyToExport ? AppTheme.Navy : Color.White, summary.ReadyToExport ? Color.White : AppTheme.Navy, 130);
        var excel = ActionButton("Exportar Excel", summary.ReadyToExport ? AppTheme.Navy : Color.White, summary.ReadyToExport ? Color.White : AppTheme.Navy, 140);
        var refresh = ActionButton("Actualizar", Color.White, AppTheme.Navy, 110);
        var exportPage = ActionButton("Ir a Exportar", Color.White, AppTheme.Navy, 120);

        pdf.Click += (_, _) => BeginExportFromFinalReview("PDF");
        excel.Click += (_, _) => BeginExportFromFinalReview("Excel");
        refresh.Click += (_, _) => ShowRevisionFinal();
        exportPage.Click += (_, _) => Navigate("Exportar");

        actions.Controls.Add(pdf);
        actions.Controls.Add(excel);
        actions.Controls.Add(refresh);
        actions.Controls.Add(exportPage);
        bar.Controls.Add(actions, 1, 0);

        return bar;
    }

    private Control BuildFinalReviewFooter(FinalReviewSummary summary)
    {
        string text = summary.TotalIssues == 0
            ? "Checklist sin hallazgos. Puedes exportar con confianza."
            : "Doble clic o boton Corregir para ir directo al punto. Los criticos son los que mas distorsionan el total final.";

        if (!string.IsNullOrWhiteSpace(pendingFinalReviewExport))
            text += $"  Exportacion solicitada: {pendingFinalReviewExport}.";

        return new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(250, 252, 255),
            ForeColor = summary.CriticalCount == 0 ? AppTheme.Navy : AppTheme.Red,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(14, 0, 14, 0),
            Text = text
        };
    }

    private void LoadFinalReviewGrid(FinalReviewSummary summary)
    {
        gridRevisionFinal.Columns.Clear();
        gridRevisionFinal.Rows.Clear();

        gridRevisionFinal.Columns.Add("Icon", "TIPO");
        gridRevisionFinal.Columns.Add("Nivel", "NIVEL");
        gridRevisionFinal.Columns.Add("Categoria", "CHECKLIST");
        gridRevisionFinal.Columns.Add("Item", "ITEM");
        gridRevisionFinal.Columns.Add("Partida", "PARTIDA");
        gridRevisionFinal.Columns.Add("Codigo", "CÓDIGO");
        gridRevisionFinal.Columns.Add("Problema", "PROBLEMA");
        gridRevisionFinal.Columns.Add("Recomendacion", "RECOMENDACIÓN");
        var btn = new DataGridViewButtonColumn
        {
            Name = "Accion",
            HeaderText = "ACCION",
            Text = "Corregir",
            UseColumnTextForButtonValue = true
        };
        gridRevisionFinal.Columns.Add(btn);

        gridRevisionFinal.Columns["Icon"].Width = 54;
        gridRevisionFinal.Columns["Nivel"].Width = 92;
        gridRevisionFinal.Columns["Categoria"].Width = 140;
        gridRevisionFinal.Columns["Item"].Width = 70;
        gridRevisionFinal.Columns["Partida"].Width = 250;
        gridRevisionFinal.Columns["Codigo"].Width = 105;
        gridRevisionFinal.Columns["Problema"].Width = 320;
        gridRevisionFinal.Columns["Recomendacion"].Width = 360;
        gridRevisionFinal.Columns["Accion"].Width = 95;

        foreach (DataGridViewColumn col in gridRevisionFinal.Columns)
        {
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            col.HeaderCell.SortGlyphDirection = SortOrder.None;
        }

        gridRevisionFinal.Columns["Nivel"].ToolTipText = "Criticidad del hallazgo: critico, advertencia u OK.";
        gridRevisionFinal.Columns["Categoria"].ToolTipText = "Tipo de revision: precio, area, APU, partida vacia u otro control.";
        gridRevisionFinal.Columns["Problema"].ToolTipText = "Que detecto el checklist y por que puede afectar el presupuesto.";
        gridRevisionFinal.Columns["Recomendacion"].ToolTipText = "Accion sugerida para corregir el hallazgo antes de exportar.";
        gridRevisionFinal.Columns["Accion"].ToolTipText = "Un clic lleva directo a la pantalla donde se corrige el problema.";

        gridRevisionFinal.Columns["Partida"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        gridRevisionFinal.Columns["Problema"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        gridRevisionFinal.Columns["Recomendacion"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

        var visibleIssues = FilterFinalReviewIssues(summary.Issues).ToList();
        foreach (var issue in visibleIssues)
        {
            int r = gridRevisionFinal.Rows.Add(
                FinalReviewIcon(issue.Severity),
                issue.SeverityText,
                issue.CategoryText,
                issue.Item,
                issue.Partida,
                issue.Codigo,
                issue.Problem,
                issue.Recommendation,
                "Corregir");
            gridRevisionFinal.Rows[r].Tag = issue;
            ApplyFinalReviewRowStyle(gridRevisionFinal.Rows[r], issue);
        }

        if (visibleIssues.Count == 0)
        {
            int r = gridRevisionFinal.Rows.Add("OK", "OK", "Sin hallazgos", "", "", "", "No hay problemas para el filtro seleccionado.", "", "");
            gridRevisionFinal.Rows[r].DefaultCellStyle.ForeColor = AppTheme.Green;
            gridRevisionFinal.Rows[r].DefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        }
    }

    private IEnumerable<FinalReviewIssue> FilterFinalReviewIssues(IEnumerable<FinalReviewIssue> issues)
    {
        return finalReviewFilter switch
        {
            "Bloqueantes" => issues.Where(x => x.Severity == FinalReviewSeverity.Blocker),
            "Criticos" => issues.Where(x => x.Severity == FinalReviewSeverity.Critical),
            "Precios" => issues.Where(x => x.Category == FinalReviewCategory.MaterialWithoutPrice),
            "Areas" => issues.Where(x => x.Category == FinalReviewCategory.AreaNotAssigned),
            "Apu" => issues.Where(x => x.Category == FinalReviewCategory.MissingApu || x.Category == FinalReviewCategory.ApuIncomplete),
            _ => issues
        };
    }

    private static string FinalReviewIcon(FinalReviewSeverity severity) => severity switch
    {
        FinalReviewSeverity.Blocker => "BLQ",
        FinalReviewSeverity.Critical => "CRI",
        FinalReviewSeverity.Warning => "ADV",
        _ => "INFO"
    };

    private void ApplyFinalReviewRowStyle(DataGridViewRow row, FinalReviewIssue issue)
    {
        Color color = issue.Severity switch
        {
            FinalReviewSeverity.Blocker => AppTheme.Red,
            FinalReviewSeverity.Critical => AppTheme.Red,
            FinalReviewSeverity.Warning => AppTheme.Orange,
            _ => AppTheme.Blue
        };

        row.Cells["Icon"].Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        row.Cells["Icon"].Style.ForeColor = color;
        row.Cells["Icon"].Style.Font = AppTheme.Fonts.Caption(FontStyle.Bold);
        row.Cells["Nivel"].Style.ForeColor = color;
        row.Cells["Nivel"].Style.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);

        if (issue.Severity == FinalReviewSeverity.Blocker || issue.Severity == FinalReviewSeverity.Critical)
            row.DefaultCellStyle.BackColor = Color.FromArgb(255, 247, 247);
        else if (issue.Severity == FinalReviewSeverity.Warning)
            row.DefaultCellStyle.BackColor = Color.FromArgb(255, 251, 242);
    }

    private void HandleFinalReviewGridClick(DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (!gridRevisionFinal.Columns.Contains("Accion")) return;
        if (gridRevisionFinal.Columns[e.ColumnIndex].Name != "Accion") return;
        CorrectFinalReviewIssueFromRow(e.RowIndex);
    }

    private void CorrectFinalReviewIssueFromRow(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= gridRevisionFinal.Rows.Count) return;
        if (gridRevisionFinal.Rows[rowIndex].Tag is not FinalReviewIssue issue) return;
        CorrectFinalReviewIssue(issue);
    }

    private void CorrectFinalReviewIssue(FinalReviewIssue issue)
    {
        try
        {
            switch (issue.Category)
            {
                case FinalReviewCategory.EmptyPartida:
                case FinalReviewCategory.ZeroQuantity:
                    NavigateToCubicacionIssue(issue.ItemId, issue.Codigo);
                    break;
                case FinalReviewCategory.MaterialWithoutPrice:
                    NavigateToMaterialPriceIssue(issue);
                    break;
                case FinalReviewCategory.AreaNotAssigned:
                    AssignAreaFromFinalReview(issue);
                    break;
                case FinalReviewCategory.MissingApu:
                    CreateApuFromFinalReview(issue);
                    break;
                case FinalReviewCategory.ApuIncomplete:
                    Navigate("HojaCosto");
                    break;
                case FinalReviewCategory.MissingCurrencyUf:
                case FinalReviewCategory.IvaInconsistent:
                case FinalReviewCategory.NegativeMargin:
                case FinalReviewCategory.ZeroTotalSale:
                    EditProjectSettings();
                    break;
                case FinalReviewCategory.PriceTraceability:
                    Navigate("AuditoriaPrecios");
                    break;
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Corrección desde revisión final", showUser: true);
        }
    }

    private void NavigateToCubicacionIssue(string itemId, string codigo = "")
    {
        if (string.IsNullOrWhiteSpace(itemId)) return;

        Navigate("Cubicacion");
        SafeBeginInvoke(() => SelectCubicacionItemFromReview(itemId, codigo));
    }

    private void SelectCubicacionItemFromReview(string itemId, string codigo)
    {
        try
        {
            if (gridPartidas == null || gridPartidas.IsDisposed || gridPartidas.Rows.Count == 0) return;

            int rowIndex = FindVisiblePartidaRowIndex(itemId);
            if (rowIndex < 0)
            {
                partidasItemFilter = "";
                LoadPartidasCubicacionGrid();
                rowIndex = FindVisiblePartidaRowIndex(itemId);
            }

            if (rowIndex >= 0)
            {
                internalNavigation = true;
                gridPartidas.ClearSelection();
                gridPartidas.CurrentCell = gridPartidas.Rows[rowIndex].Cells["Descripcion"];
                gridPartidas.Rows[rowIndex].Selected = true;
                internalNavigation = false;
                SelectPartida();
            }

            if (!string.IsNullOrWhiteSpace(codigo) && gridFixed != null)
            {
                for (int i = 0; i < gridFixed.Rows.Count; i++)
                {
                    string rowCode = Convert.ToString(gridFixed.Rows[i].Cells["Codigo"].Value) ?? "";
                    if (string.Equals(rowCode.Trim(), codigo.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        gridFixed.CurrentCell = gridFixed.Rows[i].Cells["Codigo"];
                        gridFixed.Rows[i].Selected = true;
                        gridFixed.Focus();
                        return;
                    }
                }
            }

            if (gridFixed != null && gridFixed.Rows.Count > 0)
            {
                gridFixed.CurrentCell = gridFixed.Rows[0].Cells["Codigo"];
                gridFixed.Focus();
                gridFixed.BeginEdit(true);
            }
        }
        finally
        {
            internalNavigation = false;
        }
    }

    private void NavigateToMaterialPriceIssue(FinalReviewIssue issue)
    {
        string code = issue.Codigo.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            NavigateToCubicacionIssue(issue.ItemId);
            return;
        }

        var existing = Materiales.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            PushUndoPoint("Crear precio pendiente desde revisión final");
            var source = Cubicacion.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase));
            Materiales.Add(new MaterialRow
            {
                Codigo = code,
                Descripcion = string.IsNullOrWhiteSpace(source?.Descripcion) ? issue.Descripcion : source!.Descripcion,
                Unidad = string.IsNullOrWhiteSpace(source?.Unidad) ? "UN" : source!.Unidad,
                Categoria = "Pendiente precio",
                Subcategoria = "Sin clasificar",
                Subcategoria2 = "",
                TipoInstalacion = "Sin definir",
                EspecificacionTecnica = "Creado automáticamente desde revisión final",
                MatUf = 0m,
                MoUf = 0m
            });
            InvalidateMaterialSearchIndex();
            MarkProjectDirty("materiales");
        }

        materialGridFilter = code;
        Navigate("Buscador");
        SafeBeginInvoke(() => SelectMaterialPriceFromReview(code));
    }

    private void SelectMaterialPriceFromReview(string code)
    {
        if (txtMaterialGridSearch != null)
            txtMaterialGridSearch.Text = code;
        else
            LoadMaterialesGrid(code, resetPage: true);

        for (int i = 0; i < gridMateriales.Rows.Count; i++)
        {
            string rowCode = Convert.ToString(gridMateriales.Rows[i].Cells["Codigo"].Value) ?? "";
            if (!string.Equals(rowCode.Trim(), code.Trim(), StringComparison.OrdinalIgnoreCase)) continue;

            gridMateriales.ClearSelection();
            gridMateriales.Rows[i].Selected = true;
            gridMateriales.CurrentCell = gridMateriales.Rows[i].Cells["Mat"];
            gridMateriales.Focus();
            gridMateriales.BeginEdit(true);
            status.Text = $"Completa el precio MAT/M.O. para {code}.";
            return;
        }
    }

    private void AssignAreaFromFinalReview(FinalReviewIssue issue)
    {
        string area = PromptText(
            "Asignar área",
            $"Partida: {issue.Item} {issue.Partida}\n\nIngresa el área real para las líneas sin área:",
            "Servicios Comunes");

        if (string.IsNullOrWhiteSpace(area)) return;

        PushUndoPoint("Asignar área desde revisión final");
        var rows = Cubicacion
            .Where(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase))
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad > 0m)
            .Where(x => services.FinalReview.IsAreaNotAssigned(x.Area))
            .ToList();

        foreach (var row in rows)
            row.Area = area.Trim();

        MarkProjectDirty("cubicacion");
        status.Text = $"Área asignada a {rows.Count:N0} línea(s): {area.Trim()}";
        ShowRevisionFinal();
    }

    private void CreateApuFromFinalReview(FinalReviewIssue issue)
    {
        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, issue.ItemId, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            NavigateToCubicacionIssue(issue.ItemId);
            return;
        }

        var rows = Cubicacion
            .Where(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase))
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad > 0m)
            .ToList();

        if (rows.Count == 0)
        {
            MessageBox.Show(
                "Esta partida todavía no tiene cubicación valorizada. Primero agrega materiales/cantidades y luego crea el APU.",
                "Crear APU",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            NavigateToCubicacionIssue(issue.ItemId);
            return;
        }

        PushUndoPoint("Crear APU base desde revisión final");
        Apus.RemoveAll(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase) && (x.Recursos == null || x.Recursos.Count == 0));

        decimal itemQty = item.Cantidad <= 0m ? 1m : item.Cantidad;
        var apu = services.Apu.CrearDesdeItem(item);
        apu.Descripcion = item.Descripcion;
        apu.Unidad = item.Unidad;

        foreach (var row in rows)
        {
            decimal rendimiento = row.Cantidad / itemQty;
            if (rendimiento <= 0m) rendimiento = 1m;

            if (row.MatUf > 0m)
            {
                apu.Recursos.Add(new ApuRecursoRow
                {
                    Tipo = ApuTipoRecurso.MAT,
                    CodigoMaterial = row.Codigo,
                    Descripcion = row.Descripcion,
                    Unidad = row.Unidad,
                    Rendimiento = rendimiento,
                    PrecioUf = row.MatUf
                });
            }

            if (row.MoUf > 0m)
            {
                apu.Recursos.Add(new ApuRecursoRow
                {
                    Tipo = ApuTipoRecurso.MO,
                    CodigoMaterial = row.Codigo,
                    Descripcion = "M/O " + row.Descripcion,
                    Unidad = row.Unidad,
                    Rendimiento = rendimiento,
                    PrecioUf = row.MoUf
                });
            }
        }

        if (apu.Recursos.Count == 0)
        {
            MessageBox.Show(
                "La cubicación existe, pero todavía no tiene precios MAT/M.O. Primero corrige los materiales sin precio.",
                "Crear APU",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            NavigateToMaterialPriceIssue(new FinalReviewIssue(
                "PRICE|" + issue.ItemId,
                FinalReviewSeverity.Critical,
                FinalReviewCategory.MaterialWithoutPrice,
                issue.ItemId,
                issue.Item,
                issue.Partida,
                rows.First().Codigo,
                rows.First().Descripcion,
                rows.Count,
                "Material sin precio",
                "Completar precio antes de crear APU."));
            return;
        }

        Apus.RemoveAll(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase));
        Apus.Add(apu);
        MarkProjectDirty("apu");
        status.Text = $"APU base creado para {item.Item} con {apu.Recursos.Count:N0} recurso(s).";
        ShowRevisionFinal();
    }

    private string PromptText(string title, string message, string defaultValue)
    {
        using var form = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(520, 210),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = Color.White
        };

        var label = new Label
        {
            Dock = DockStyle.Top,
            Height = 82,
            Text = message,
            Padding = AppTheme.Pad(14, 12, 14, 0),
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body()
        };
        var txt = new MaterialTextBox
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = defaultValue,
            Margin = AppTheme.Pad(AppTheme.SpaceMD),
            BorderStyle = BorderStyle.None
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 50,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        var ok = ActionButton("Aceptar", AppTheme.Navy, Color.White, 100);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 100);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        form.Controls.Add(buttons);
        form.Controls.Add(txt);
        form.Controls.Add(label);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        return form.ShowDialog(this) == DialogResult.OK ? txt.Text.Trim() : "";
    }

    private void RequestExportThroughFinalReview(string kind)
    {
        pendingFinalReviewExport = kind;
        if (string.Equals(currentPage, "RevisionFinal", StringComparison.OrdinalIgnoreCase))
            ShowRevisionFinal();
        else
            Navigate("RevisionFinal");
    }

    private void BeginExportFromFinalReview(string kind)
    {
        var summary = BuildCurrentFinalReviewSummary();
        if (summary.BlockingCount > 0)
        {
            MessageBox.Show(
                $"La oferta final está BLOQUEADA. Existen {summary.BlockingCount:N0} hallazgo(s) bloqueante(s).\n\nCorrige los bloqueantes en Revisión final antes de exportar PDF/Excel cliente.",
                "Revisión final bloqueante",
                MessageBoxButtons.OK,
                MessageBoxIcon.Stop);
            return;
        }

        if (summary.CriticalCount > 0)
        {
            var resp = MessageBox.Show(
                $"Todavía existen {summary.CriticalCount:N0} problema(s) crítico(s).\n\nPuedes exportar solo si lo marcarás como BORRADOR interno.\n\n¿Quieres exportar de todas formas?",
                "Revisión final",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (resp != DialogResult.Yes) return;
        }

        exportAllowedFromFinalReview = true;
        try
        {
            pendingFinalReviewExport = "";
            if (string.Equals(kind, "PDF", StringComparison.OrdinalIgnoreCase))
                ExportPdfWithDialog();
            else
                ExportExcelWithDialog();
        }
        finally
        {
            exportAllowedFromFinalReview = false;
        }
    }

    private void ExportClosedXmlRevisionFinal(XLWorkbook wb)
    {
        var ws = wb.Worksheets.Add("08_REVISION_FINAL");
        PrepareClosedXmlSheet(ws);

        var summary = BuildCurrentFinalReviewSummary();
        ws.Range(1, 1, 1, 9).Merge();
        ws.Cell(1, 1).Value = "08 · REVISIÓN FINAL DEL PRESUPUESTO";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 16;
        ws.Cell(1, 1).Style.Font.FontColor = XLColor.White;
        ws.Cell(1, 1).Style.Fill.BackgroundColor = XLColor.FromColor(AppTheme.Navy);

        ws.Cell(3, 1).Value = "Estado";
        ws.Cell(3, 2).Value = summary.ReadyToExport ? "LISTO" : "BLOQUEADO";
        ws.Cell(4, 1).Value = "Bloqueantes";
        ws.Cell(4, 2).Value = summary.BlockingCount;
        ws.Cell(5, 1).Value = "Críticos";
        ws.Cell(5, 2).Value = summary.CriticalCount;
        ws.Cell(6, 1).Value = "Advertencias";
        ws.Cell(6, 2).Value = summary.WarningCount;
        ws.Cell(7, 1).Value = "Confianza";
        ws.Cell(7, 2).Value = summary.ConfidencePct / 100m;
        ws.Cell(7, 2).Style.NumberFormat.Format = "0%";

        string[] headers = { "Nivel", "Checklist", "Ítem", "Partida", "Código", "Descripción", "Cantidad", "Problema", "Recomendación" };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(8, i + 1).Value = headers[i];
            ws.Cell(8, i + 1).Style.Font.Bold = true;
            ws.Cell(8, i + 1).Style.Font.FontColor = XLColor.White;
            ws.Cell(8, i + 1).Style.Fill.BackgroundColor = XLColor.FromColor(AppTheme.Blue);
        }

        int row = 9;
        foreach (var issue in summary.Issues)
        {
            ws.Cell(row, 1).Value = issue.SeverityText;
            ws.Cell(row, 2).Value = issue.CategoryText;
            ws.Cell(row, 3).Value = issue.Item;
            ws.Cell(row, 4).Value = issue.Partida;
            ws.Cell(row, 5).Value = issue.Codigo;
            ws.Cell(row, 6).Value = issue.Descripcion;
            ws.Cell(row, 7).Value = issue.Count;
            ws.Cell(row, 8).Value = issue.Problem;
            ws.Cell(row, 9).Value = issue.Recommendation;
            row++;
        }

        if (summary.Issues.Count == 0)
        {
            ws.Cell(row, 1).Value = "OK";
            ws.Cell(row, 2).Value = "Sin hallazgos";
            ws.Cell(row, 8).Value = "No hay problemas críticos ni advertencias para exportar.";
            row++;
        }

        StyleClosedXmlTable(ws, 8, 1, Math.Max(8, row - 1), 9, "tbl_revision_final");
        ws.Columns(1, 9).AdjustToContents();
        ws.Column(4).Width = Math.Min(55, Math.Max(28, ws.Column(4).Width));
        ws.Column(8).Width = Math.Min(60, Math.Max(30, ws.Column(8).Width));
        ws.Column(9).Width = Math.Min(70, Math.Max(35, ws.Column(9).Width));
    }
}

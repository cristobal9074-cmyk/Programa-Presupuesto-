using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class RevisionWorkspacePage : WorkspacePageBase
{
    private readonly RevisionPageDeps _deps;

    private TableLayoutPanel _root = null!;
    private Panel _kpiHost = null!;
    private Panel _actionsHost = null!;
    private Panel _footerHost = null!;
    private DataGridView? gridRevisionFinal;
    private string finalReviewFilter = "Todos";

    private BudgetProjectSession Project => _deps.Session;
    private RevisionPageServices Services => _deps.Services;

    public override NavigationPage Page => NavigationPage.RevisionFinal;

    public RevisionWorkspacePage(RevisionPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        BuildUi();
        RefreshContent();
    }

    public override void OnNavigatedTo() => RefreshContent();

    private void RefreshContent()
    {
        var summary = _deps.GetSummary();
        ReplaceHostContent(_kpiHost, BuildKpis(summary));
        ReplaceHostContent(_actionsHost, BuildActions(summary));
        LoadGrid(summary);
        ReplaceHostContent(_footerHost, BuildFooter(summary));
        UpdateStatus(summary);
    }

    private static void ReplaceHostContent(Panel host, Control content)
    {
        host.Controls.Clear();
        content.Dock = DockStyle.Fill;
        host.Controls.Add(content);
    }

    private void UpdateStatus(FinalReviewSummary summary)
    {
        string pending = _deps.GetPendingExport();
        string suffix = string.IsNullOrWhiteSpace(pending)
            ? ""
            : $" / exportacion solicitada: {pending}";
        _deps.Host.SetStatus($"Revision final: {summary.CriticalCount:N0} criticos / {summary.WarningCount:N0} advertencias{suffix}");
    }

    private void BuildUi()
    {
        var card = CleanCard("REVISION TECNICA Y COMERCIAL", "Alertas, validaciones y checklist antes de entregar");
        Controls.Add(card);

        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = Pad(AppTheme.SpaceMD),
            Margin = Pad(0),
            BackColor = BudgetUi.Surface
        };
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        card.Controls.Add(_root);
        _root.BringToFront();

        _kpiHost = CreateSectionHost();
        _actionsHost = CreateSectionHost();
        _footerHost = CreateSectionHost();
        _root.Controls.Add(_kpiHost, 0, 0);
        _root.Controls.Add(_actionsHost, 0, 1);

        gridRevisionFinal = MakeGrid();
        gridRevisionFinal.Dock = DockStyle.Fill;
        gridRevisionFinal.ReadOnly = true;
        gridRevisionFinal.AllowUserToAddRows = false;
        gridRevisionFinal.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        ConfigureRevisionColumns();
        gridRevisionFinal.CellContentClick += (_, e) => HandleFinalReviewGridClick(e);
        gridRevisionFinal.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) CorrectFinalReviewIssueFromRow(e.RowIndex);
        };
        _root.Controls.Add(gridRevisionFinal, 0, 2);
        _root.Controls.Add(_footerHost, 0, 3);
    }

    private static Panel CreateSectionHost() => new Panel { Dock = DockStyle.Fill, Margin = Pad(0) };

    private Control BuildKpis(FinalReviewSummary summary)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = Pad(0, 0, 0, 8)
        };
        for (int i = 0; i < 6; i++)
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 6F));

        panel.Controls.Add(BuildKpi("Estado", summary.ReadyToExport ? "LISTO" : "BLOQUEADO", summary.ReadyToExport ? "Sin bloqueantes" : "Corrige bloqueantes", summary.ReadyToExport ? AppTheme.Green : AppTheme.Red), 0, 0);
        panel.Controls.Add(BuildKpi("Bloqueantes", summary.BlockingCount.ToString("N0"), "Impiden oferta final", summary.BlockingCount == 0 ? AppTheme.Green : AppTheme.Red), 1, 0);
        panel.Controls.Add(BuildKpi("Criticos", summary.CriticalCount.ToString("N0"), "Revisar antes de ofertar", summary.CriticalCount == 0 ? AppTheme.Green : AppTheme.Orange), 2, 0);
        panel.Controls.Add(BuildKpi("Advertencias", summary.WarningCount.ToString("N0"), "Areas / trazabilidad", summary.WarningCount == 0 ? AppTheme.Green : AppTheme.Orange), 3, 0);
        panel.Controls.Add(BuildConfidenceRingKpi(summary.ConfidencePct), 4, 0);
        panel.Controls.Add(BuildKpi("Total hallazgos", summary.TotalIssues.ToString("N0"), "Checklist completo", AppTheme.Blue), 5, 0);

        return panel;
    }

    private Control BuildKpi(string title, string value, string sub, Color accent)
    {
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = Pad(5),
            Padding = Pad(AppTheme.SpaceSM),
            BackColor = AppTheme.InfoSoft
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
            Text = ToDisplaySentenceCase(title),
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

        return p;
    }

    private Control BuildConfidenceRingKpi(decimal pct)
    {
        Color ringColor = pct >= 85m ? AppTheme.Green : pct >= 60m ? AppTheme.Amber : AppTheme.Red;
        var p = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Margin = Pad(5),
            BackColor = AppTheme.InfoSoft
        };
        p.Paint += (_, e) =>
        {
            var g = e.Graphics;
            DrawCard(p, g);
            using var accentBrush = new SolidBrush(ringColor);
            g.FillRectangle(accentBrush, 0, 0, 5, p.Height);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            int topOffset = 20;
            int cx = p.Width / 2;
            int availH = p.Height - topOffset - 8;
            int r = Math.Max(0, Math.Min(cx - 16, availH / 2) - 2);
            if (r < 10) return;

            int cy = topOffset + availH / 2;
            var rect = new RectangleF(cx - r, cy - r, r * 2, r * 2);

            using var bgPen = new Pen(Color.FromArgb(40, ringColor), 8f);
            g.DrawArc(bgPen, rect, 180, 180);

            float sweep = (float)(pct / 100m * 180m);
            using var fillPen = new Pen(ringColor, 8f);
            g.DrawArc(fillPen, rect, 180, sweep);

            string txt = pct.ToString("N0") + "%";
            using var font = AppTheme.Fonts.Title(FontStyle.Bold);
            using var textBrush = new SolidBrush(ringColor);
            var sz = g.MeasureString(txt, font);
            g.DrawString(txt, font, textBrush, cx - sz.Width / 2f, cy - sz.Height / 2f + 4);
        };

        p.Controls.Add(new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            Text = "Confianza",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft
        });

        return p;
    }

    private Control BuildActions(FinalReviewSummary summary)
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = Pad(0, 0, 0, 8)
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 540));

        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = Pad(0, 8, 0, 8)
        };

        void AddFilter(string label, string filter)
        {
            var btn = ActionButton(label, string.Equals(finalReviewFilter, filter, StringComparison.OrdinalIgnoreCase) ? AppTheme.Navy : AppTheme.Panel, string.Equals(finalReviewFilter, filter, StringComparison.OrdinalIgnoreCase) ? AppTheme.OnPrimary : AppTheme.Navy, Math.Max(90, Math.Min(160, label.Length * 8 + 34)));
            btn.Click += (_, _) =>
            {
                finalReviewFilter = filter;
                RefreshContent();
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
            BackColor = AppTheme.Panel,
            Padding = Pad(0, 8, 0, 8)
        };
        var pdf = ActionButton("Exportar PDF", summary.ReadyToExport ? AppTheme.Navy : AppTheme.Panel, summary.ReadyToExport ? AppTheme.OnPrimary : AppTheme.Navy, 130);
        var excel = ActionButton("Exportar Excel", summary.ReadyToExport ? AppTheme.Navy : AppTheme.Panel, summary.ReadyToExport ? AppTheme.OnPrimary : AppTheme.Navy, 140);
        var refresh = ActionButton("Actualizar", AppTheme.Panel, AppTheme.Navy, 110);
        var exportPage = ActionButton("Ir a Exportar", AppTheme.Panel, AppTheme.Navy, 120);

        pdf.Click += (_, _) => _deps.DoExport("PDF");
        excel.Click += (_, _) => _deps.DoExport("Excel");
        refresh.Click += (_, _) => { _deps.InvalidateCache(); RefreshContent(); };
        exportPage.Click += (_, _) => _deps.Navigation.Navigate(NavigationPage.Exportar);

        actions.Controls.Add(pdf);
        actions.Controls.Add(excel);
        actions.Controls.Add(refresh);
        actions.Controls.Add(exportPage);
        bar.Controls.Add(actions, 1, 0);

        return bar;
    }

    private Control BuildFooter(FinalReviewSummary summary)
    {
        string pending = _deps.GetPendingExport();
        string text = summary.TotalIssues == 0
            ? "Checklist sin hallazgos. Puedes exportar con confianza."
            : "Doble clic o boton Corregir para ir directo al punto. Los criticos son los que mas distorsionan el total final.";

        if (!string.IsNullOrWhiteSpace(pending))
            text += $"  Exportacion solicitada: {pending}.";

        return new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.InfoSoft,
            ForeColor = summary.CriticalCount == 0 ? AppTheme.Navy : AppTheme.Red,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = Pad(14, 0, 14, 0),
            Text = text
        };
    }

    private void ConfigureRevisionColumns()
    {
        gridRevisionFinal!.Columns.Add("Icon", "TIPO");
        gridRevisionFinal.Columns.Add("Nivel", "NIVEL");
        gridRevisionFinal.Columns.Add("Categoria", "CHECKLIST");
        gridRevisionFinal.Columns.Add("Item", "ITEM");
        gridRevisionFinal.Columns.Add("Partida", "PARTIDA");
        gridRevisionFinal.Columns.Add("Codigo", "CODIGO");
        gridRevisionFinal.Columns.Add("Problema", "PROBLEMA");
        gridRevisionFinal.Columns.Add("Recomendacion", "RECOMENDACION");
        gridRevisionFinal.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "Accion",
            HeaderText = "ACCION",
            Text = "Corregir",
            UseColumnTextForButtonValue = true
        });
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
    }

    private void LoadGrid(FinalReviewSummary summary)
    {
        gridRevisionFinal!.Rows.Clear();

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
            row.DefaultCellStyle.BackColor = AppTheme.ErrorSoft;
        else if (issue.Severity == FinalReviewSeverity.Warning)
            row.DefaultCellStyle.BackColor = AppTheme.WarningSoft;
    }

    private void HandleFinalReviewGridClick(DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        if (gridRevisionFinal == null || !gridRevisionFinal.Columns.Contains("Accion")) return;
        if (gridRevisionFinal.Columns[e.ColumnIndex].Name != "Accion") return;
        CorrectFinalReviewIssueFromRow(e.RowIndex);
    }

    private void CorrectFinalReviewIssueFromRow(int rowIndex)
    {
        if (rowIndex < 0 || gridRevisionFinal == null || rowIndex >= gridRevisionFinal.Rows.Count) return;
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
                    _deps.NavigateToCubicacionIssue(issue.ItemId, issue.Codigo);
                    break;
                case FinalReviewCategory.MaterialWithoutPrice:
                    _deps.NavigateToMaterialPriceIssue(issue);
                    break;
                case FinalReviewCategory.AreaNotAssigned:
                    AssignAreaFromFinalReview(issue);
                    break;
                case FinalReviewCategory.MissingApu:
                    CreateApuFromFinalReview(issue);
                    break;
                case FinalReviewCategory.ApuIncomplete:
                    _deps.Navigation.Navigate(NavigationPage.HojaCosto);
                    break;
                case FinalReviewCategory.MissingCurrencyUf:
                case FinalReviewCategory.IvaInconsistent:
                case FinalReviewCategory.NegativeMargin:
                case FinalReviewCategory.ZeroTotalSale:
                    _deps.EditProjectSettings();
                    break;
                case FinalReviewCategory.PriceTraceability:
                    _deps.Navigation.Navigate(NavigationPage.AuditoriaPrecios);
                    break;
            }
        }
        catch (Exception ex)
        {
            _deps.Host.ReportError(ex, "Correccion desde revision final");
        }
    }

    private void AssignAreaFromFinalReview(FinalReviewIssue issue)
    {
        string area = PromptText(
            "Asignar area",
            $"Partida: {issue.Item} {issue.Partida}\n\nIngresa el area real para las lineas sin area:",
            "Servicios Comunes");

        if (string.IsNullOrWhiteSpace(area)) return;

        _deps.Host.PushUndoPoint("Asignar area desde revision final");
        var rows = Project.Cubicacion
            .Where(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase))
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad > 0m)
            .Where(x => Services.FinalReview.IsAreaNotAssigned(x.Area))
            .ToList();

        foreach (var row in rows)
            row.Area = area.Trim();

        _deps.MarkDirty("cubicacion");
        _deps.Host.SetStatus($"Area asignada a {rows.Count:N0} linea(s): {area.Trim()}");
        RefreshContent();
    }

    private void CreateApuFromFinalReview(FinalReviewIssue issue)
    {
        var item = Project.Itemizado.FirstOrDefault(x => string.Equals(x.Id, issue.ItemId, StringComparison.OrdinalIgnoreCase));
        if (item == null)
        {
            _deps.NavigateToCubicacionIssue(issue.ItemId, "");
            return;
        }

        var rows = Project.Cubicacion
            .Where(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase))
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo) && x.Cantidad > 0m)
            .ToList();

        if (rows.Count == 0)
        {
            _deps.Host.ShowToast("Crear APU", "Esta partida todavia no tiene cubicacion valorizada. Primero agrega materiales/cantidades y luego crea el APU.", ToastKind.Warning);
            _deps.NavigateToCubicacionIssue(issue.ItemId, "");
            return;
        }

        _deps.Host.PushUndoPoint("Crear APU base desde revision final");
        Project.Apus.RemoveAll(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase) && (x.Recursos == null || x.Recursos.Count == 0));

        decimal itemQty = item.Cantidad <= 0m ? 1m : item.Cantidad;
        var apu = Services.Apu.CrearDesdeItem(item);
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
            _deps.Host.ShowToast("Crear APU", "La cubicacion existe, pero todavia no tiene precios MAT/M.O. Primero corrige los materiales sin precio.", ToastKind.Warning);
            _deps.NavigateToMaterialPriceIssue(new FinalReviewIssue(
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

        Project.Apus.RemoveAll(x => string.Equals(x.ItemId, issue.ItemId, StringComparison.OrdinalIgnoreCase));
        Project.Apus.Add(apu);
        _deps.MarkDirty("apu");
        _deps.Host.SetStatus($"APU base creado para {item.Item} con {apu.Recursos.Count:N0} recurso(s).");
        RefreshContent();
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
            BackColor = AppTheme.Panel
        };

        var label = new Label
        {
            Dock = DockStyle.Top,
            Height = 82,
            Text = message,
            Padding = Pad(14, 12, 14, 0),
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body()
        };
        var txt = new MaterialTextBox
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = defaultValue,
            Margin = Pad(AppTheme.SpaceMD),
            BorderStyle = BorderStyle.None
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 50,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        var ok = ActionButton("Aceptar", AppTheme.Navy, AppTheme.OnPrimary, 100);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 100);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        form.Controls.Add(buttons);
        form.Controls.Add(txt);
        form.Controls.Add(label);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        return form.ShowDialog(_deps.Host.OwnerForm) == DialogResult.OK ? txt.Text.Trim() : "";
    }

    // ─── Helpers duplicados de MainForm ───────────────────────────────

    private static Padding Pad(int all) => new(all);
    private static Padding Pad(int left, int top, int right, int bottom) => new(left, top, right, bottom);

    private static string ToDisplaySentenceCase(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var chars = text.ToCharArray();
        bool newWord = true;
        for (int i = 0; i < chars.Length; i++)
        {
            if (char.IsWhiteSpace(chars[i]))
            {
                newWord = true;
            }
            else if (newWord)
            {
                chars[i] = char.ToUpper(chars[i], CultureInfo.CurrentCulture);
                newWord = false;
            }
            else
            {
                chars[i] = char.ToLower(chars[i], CultureInfo.CurrentCulture);
            }
        }
        return new string(chars);
    }

    private void DrawCard(Control c, Graphics g)
    {
        AppTheme.DrawElevatedCard(g, new Rectangle(0, 0, c.Width - 1, c.Height - 1), AppTheme.Radius.Lg, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
    }

    private Panel CleanCard(string title, string subtitle = "")
    {
        var panel = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            Padding = Pad(0),
            Margin = Pad(12),
            BackColor = AppTheme.Panel
        };

        panel.Paint += (_, e) =>
        {
            AppTheme.DrawElevatedCard(e.Graphics, new Rectangle(0, 0, panel.Width - 1, panel.Height - 1),
                AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        };

        var titleLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 36,
            Text = title,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.Navy,
            Padding = Pad(16, 8, 16, 0),
            BackColor = AppTheme.Panel
        };
        panel.Controls.Add(titleLabel);

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var sub = new Label
            {
                Dock = DockStyle.Top,
                Height = 20,
                Text = subtitle,
                Font = AppTheme.Fonts.Caption(),
                ForeColor = AppTheme.Muted,
                Padding = Pad(16, 0, 16, 4),
                BackColor = AppTheme.Panel
            };
            panel.Controls.Add(sub);
        }

        return panel;
    }

    private DataGridView MakeGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            ReadOnly = false,
            BorderStyle = BorderStyle.None,
            BackgroundColor = AppTheme.Panel,
            GridColor = AppTheme.BorderSoft,
            AutoGenerateColumns = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 30,
            RowTemplate = new DataGridViewRow { MinimumHeight = 26 },
            Margin = Pad(0),
            Padding = Pad(0),
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };

        grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex == -1)
            {
                var graphics = e.Graphics;
                if (graphics == null)
                    return;

                using var brush = new SolidBrush(AppTheme.Navy);
                graphics.FillRectangle(brush, e.CellBounds);
                e.PaintContent(e.CellBounds);
                e.Handled = true;
            }
        };

        grid.RowPostPaint += (_, e) =>
        {
            if (e.RowIndex % 2 == 1)
            {
                using var b = new SolidBrush(AppTheme.PanelSoft);
                e.Graphics.FillRectangle(b, e.RowBounds.Left + 1, e.RowBounds.Top + 1, e.RowBounds.Width - 2, e.RowBounds.Height - 2);
            }
        };

        grid.CellFormatting += (_, e) =>
        {
            var style = e.CellStyle;
            if (style == null || e.RowIndex < 0 || e.ColumnIndex < 0)
                return;

            if (grid.Columns[e.ColumnIndex] is DataGridViewButtonColumn && e.Value is string)
                style.Font = AppTheme.Fonts.BodySmall(FontStyle.Underline);

            if (grid.Columns[e.ColumnIndex].Name == "Icon")
            {
                style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                style.Font = AppTheme.Fonts.Caption(FontStyle.Bold);
            }
        };

        EnableDoubleBuffer(grid);
        return grid;
    }

    private Button ActionButton(string text, Color back, Color fore, int width)
    {
        var btn = new Button
        {
            Text = text,
            BackColor = back,
            ForeColor = fore,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            FlatAppearance = { BorderSize = 1, BorderColor = AppTheme.Border },
            Width = width,
            Height = 32,
            Margin = Pad(3, 0, 3, 0),
            Padding = Pad(4, 0, 4, 0),
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = true,
            MinimumSize = new Size(60, 32)
        };
        btn.FlatAppearance.MouseOverBackColor = Lighten(back, 0.12f);
        return btn;
    }

    private static void EnableDoubleBuffer(Control control)
    {
        if (control == null) return;
        var dg = control.GetType().GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
        dg?.SetValue(control, true);
    }

    private static Color Lighten(Color color, float factor)
    {
        int r = (int)Math.Min(255, color.R + (255 - color.R) * factor);
        int g = (int)Math.Min(255, color.G + (255 - color.G) * factor);
        int b = (int)Math.Min(255, color.B + (255 - color.B) * factor);
        return Color.FromArgb(color.A, r, g, b);
    }
}

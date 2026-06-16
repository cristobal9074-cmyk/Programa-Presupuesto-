using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void ShowExportar()
    {
        var cost = GetCostBreakdown();
        // Factor de venta uniforme (incluye gastos generales + utilidad), igual que el Excel
        // de oferta (costo × ~1,25). Se aplica al costo directo de cada partida.
        decimal markup = cost.Directo > 0m ? cost.Venta / cost.Directo : 1m;

        var card = CleanCard("EXPORTAR", "Hoja de resumen para la constructora + acciones de exportación");
        workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
        card.Controls.Add(root);
        root.BringToFront();

        // ───────────────── Zona roja: hoja de resumen por ítem del itemizado ─────────────────
        int critDays = ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : ProjectInfo.PriceExpiryCriticalDays;
        var staleMats = Materiales.Where(m => m.PrecioAntiguedadDias >= critDays).ToList();

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, AppTheme.SpaceMD, 0)
        };
        int bannerH = staleMats.Count > 0 ? 42 : 0;
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, bannerH));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(left, 0, 0);

        if (staleMats.Count > 0)
        {
            var banner = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(254, 243, 199),
                Padding = new Padding(10, 0, 6, 0),
                Margin = AppTheme.Pad(0, 0, 0, 4)
            };
            var bannerLbl = new Label
            {
                Dock = DockStyle.Fill,
                Text = $"⚠  {staleMats.Count} material{(staleMats.Count > 1 ? "es" : "")} con precio > {critDays} días: {string.Join(", ", staleMats.Take(4).Select(m => m.Codigo))}{(staleMats.Count > 4 ? "…" : "")}",
                Font = AppTheme.Fonts.Caption(FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 60, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent
            };
            var btnVerDetalle = new Button
            {
                Text = "Ver detalle",
                Dock = DockStyle.Right,
                Width = 88,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(251, 191, 36),
                ForeColor = Color.FromArgb(60, 30, 0),
                Font = AppTheme.Fonts.Caption(FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 7, 4, 7)
            };
            btnVerDetalle.FlatAppearance.BorderSize = 0;
            btnVerDetalle.Click += (_, _) => Navigate(NavigationPage.AuditoriaPrecios);
            banner.Controls.Add(bannerLbl);
            banner.Controls.Add(btnVerDetalle);
            left.Controls.Add(banner, 0, 0);
        }

        var header = new Label
        {
            Dock = DockStyle.Fill,
            Text = $"Resumen de oferta · {ProjectTitle()} · {currentClientName} · Moneda {ProjectCurrencyLabel()}      Total venta: {FormatUfDisplay(cost.Venta)} UF",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        left.Controls.Add(header, 0, 1);

        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.Columns.Add("Item", "ÍTEM");
        grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        grid.Columns.Add("Unidad", "UNIDAD");
        grid.Columns.Add("Cantidad", "CANTIDAD T.");
        grid.Columns.Add("UfUnit", "UF UNIT");
        grid.Columns.Add("TotalUf", "TOTAL UF");
        grid.Columns.Add("Observaciones", "OBSERVACIONES");
        grid.Columns["Item"].Width = 74;
        grid.Columns["Descripcion"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns["Descripcion"].FillWeight = 100;
        grid.Columns["Descripcion"].MinimumWidth = 220;
        grid.Columns["Unidad"].Width = 96;
        grid.Columns["Cantidad"].Width = 138;
        grid.Columns["UfUnit"].Width = 106;
        grid.Columns["TotalUf"].Width = 116;
        grid.Columns["Observaciones"].Width = 184;
        grid.Columns["Unidad"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        foreach (var numeric in new[] { "Cantidad", "UfUnit", "TotalUf" })
            grid.Columns[numeric].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        PopulateExportResumenGrid(grid, markup);
        ProfessionalUiStyles.ApplyTableGrid(grid);
        left.Controls.Add(grid, 0, 2);

        // ───────────────── Zona verde: acciones de exportación ─────────────────
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceSM)
        };
        actions.Controls.Add(new Label
        {
            Text = "Acciones de exportación",
            AutoSize = true,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(FontStyle.Bold),
            Margin = AppTheme.Pad(2, 2, 2, 8)
        });

        var review = ActionButton("Revisión final", AppTheme.Orange, Color.White, 240);
        var excel = ActionButton("Exportar Excel interno", AppTheme.Navy, Color.White, 240);
        var pdf = ActionButton("Exportar PDF oferta", AppTheme.Navy, Color.White, 240);
        var bc3 = ActionButtonWithIcon("Exportar BC3 (FIEBDC-3)", "", Color.White, AppTheme.Navy, 240);
        var importBc3 = ActionButtonWithIcon("Importar BC3 (FIEBDC-3)", "", Color.White, AppTheme.Navy, 240);
        var sensibilidad = ActionButton("Análisis sensibilidad", Color.White, AppTheme.Navy, 240);
        var oferta = ActionButton("Editar oferta PDF", Color.White, AppTheme.Navy, 240);
        var carta = ActionButton("Carta presentación", Color.White, AppTheme.Navy, 240);
        var word = ActionButton("Exportar Word carta", AppTheme.Green, Color.White, 240);
        var memExcel = ActionButton("Memoria cubicación Excel", AppTheme.Blue, Color.White, 240);
        var memPdf = ActionButton("Memoria cubicación PDF", AppTheme.Blue, Color.White, 240);
        var membrete = ActionButton("Membrete empresa", Color.White, AppTheme.Navy, 240);
        var save = ActionButton("Guardar proyecto", Color.White, AppTheme.Navy, 240);
        var load = ActionButton("Cargar proyecto", Color.White, AppTheme.Navy, 240);
        var exportJson = ActionButton("Exportar como .pepro (JSON)", Color.White, AppTheme.Muted, 240);
        review.Click += (_, _) => Navigate("RevisionFinal");
        excel.Click += (_, _) => RequestExportThroughFinalReview("Excel");
        pdf.Click += (_, _) => RequestExportThroughFinalReview("PDF");
        bc3.Click += (_, _) => ExportProjectToBc3WithDialog();
        importBc3.Click += (_, _) => ImportProjectFromBc3WithDialog();
        sensibilidad.Click += (_, _) => Navigate("Sensibilidad");
        oferta.Click += (_, _) => ShowOfferPdfSettingsDialog(exportAfterSave: false);
        carta.Click += (_, _) => ShowPresentationLetterDialog();
        word.Click += (_, _) => ExportPresentationLetterDocxWithDialog();
        memExcel.Click += (_, _) => ExportCubicacionReportExcelWithDialog();
        memPdf.Click += (_, _) => ExportCubicacionReportPdfWithDialog();
        membrete.Click += (_, _) => ShowLetterheadDialog();
        save.Click += (_, _) => SaveProjectWithDialog(false);
        load.Click += (_, _) => LoadProjectWithDialog();
        exportJson.Click += async (_, _) => await ExportToJsonAsync();
        foreach (var b in new[] { review, excel, pdf, bc3, importBc3, sensibilidad, oferta, carta, word, memExcel, memPdf, membrete, save, load, exportJson })
            actions.Controls.Add(b);
        root.Controls.Add(actions, 1, 0);
    }

    // Llena la hoja de resumen: una fila por ítem del itemizado (títulos como subtotales en
    // negrita, partidas con su venta) más una fila TOTAL VENTA. Precios en UF (venta).
    private void PopulateExportResumenGrid(DataGridView grid, decimal markup)
    {
        grid.Rows.Clear();

        // Costo directo por ítem en una sola pasada sobre la cubicación.
        var costByItem = Cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId ?? "", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => services.BudgetCalculation.GetDirectCostTotals(g.ToList()).Total, StringComparer.OrdinalIgnoreCase);

        decimal VentaOf(string itemId) => costByItem.TryGetValue(itemId ?? "", out var c) ? c * markup : 0m;

        decimal totalVenta = 0m;
        foreach (var item in Itemizado)
        {
            if (item.EsTitulo)
            {
                string prefix = (item.Item ?? "") + ".";
                decimal subtotal = Itemizado
                    .Where(x => !x.EsTitulo && !string.IsNullOrEmpty(prefix) && (x.Item ?? "").StartsWith(prefix, StringComparison.Ordinal))
                    .Sum(x => VentaOf(x.Id));
                int rt = grid.Rows.Add(item.Item, item.Descripcion, "", "", "", FormatUfDisplay(subtotal), (item.Observaciones ?? "").Trim());
                var titleRow = grid.Rows[rt];
                titleRow.DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
                titleRow.DefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
                titleRow.DefaultCellStyle.ForeColor = AppTheme.Navy;
            }
            else
            {
                decimal venta = VentaOf(item.Id);
                decimal unit = item.Cantidad != 0m ? venta / item.Cantidad : venta;
                totalVenta += venta;
                // La observación manual de la partida (editada en Cubicación) manda. Si no hay y
                // la partida no está valorizada, se muestra el aviso automático "Sin valorizar".
                string manualObs = (item.Observaciones ?? "").Trim();
                bool autoFlag = manualObs.Length == 0 && venta == 0m;
                string obs = manualObs.Length > 0 ? manualObs : (autoFlag ? "Sin valorizar" : "");
                int r = grid.Rows.Add(item.Item, item.Descripcion, item.Unidad, FormatQty(item.Cantidad), FormatUfDisplay(unit), FormatUfDisplay(venta), obs);
                if (autoFlag)
                    grid.Rows[r].Cells["Observaciones"].Style.ForeColor = AppTheme.Orange;
            }
        }

        int tr = grid.Rows.Add("", "TOTAL VENTA", "", "", "", FormatUfDisplay(totalVenta), "");
        var totalRow = grid.Rows[tr];
        totalRow.DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        totalRow.DefaultCellStyle.BackColor = AppTheme.InfoSoft;
        totalRow.DefaultCellStyle.ForeColor = AppTheme.Navy;
    }

    private static string FormatUfDisplay(decimal value) => value.ToString("0.###", CultureInfo.CurrentCulture);

    private BudgetSettings CurrentBudgetSettings()
    {
        return new BudgetSettings
        {
            MetrosCuadrados = metrosCuadrados,
            HerramientasPct = herramientasPct,
            MermasPct = mermasPct,
            ApuMode = apuCostingMode,
            Markup = new MarkupPolicy
            {
                GastosGeneralesPct = gastosGeneralesPct,
                UtilidadPct = utilidadPct,
                RiesgoPct = riesgoPct,
                DescuentoPct = descuentoPct,
                IvaPct = ivaPct <= 0m ? 19m : ivaPct,
                IncluirIvaEnTotal = incluirIvaEnTotal
            },
            Currency = new CurrencyPolicy
            {
                MonedaPresupuesto = ProjectCurrencyLabel(),
                ValorUfClp = valorUfClp,
                TipoCambioUsdClp = tipoCambioUsdClp
            }
        };
    }

    private CostBreakdown GetFullCostBreakdown()
    {
        return GetCachedBudgetCostBreakdown();
    }

    private (decimal Directo, decimal GastosGenerales, decimal Subtotal, decimal Utilidad, decimal Venta, decimal UfM2) GetCostBreakdown()
    {
        var cost = GetFullCostBreakdown();
        return (cost.CostoDirectoUf, cost.GastosGeneralesUf, cost.SubtotalUf, cost.UtilidadUf, cost.TotalVentaUf, cost.UfM2);
    }

    private List<(string Area, decimal Total)> GetAreaTotals()
    {
        int version = projectSession.GetScopeVersion("cubicacion");
        if (areaTotalsCache != null && areaTotalsCacheCubicacionVersion == version)
            return areaTotalsCache;

        areaTotalsCache = services.BudgetCalculation.GetAreaTotals(Cubicacion);
        areaTotalsCacheCubicacionVersion = version;
        return areaTotalsCache;
    }

    private List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> GetMaterialTotals()
    {
        int version = projectSession.GetScopeVersion("cubicacion");
        if (materialTotalsCache != null && materialTotalsCacheCubicacionVersion == version)
            return materialTotalsCache;

        materialTotalsCache = services.BudgetCalculation.GetMaterialTotals(Cubicacion);
        materialTotalsCacheCubicacionVersion = version;
        return materialTotalsCache;
    }

    private string ShortLabel(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "General";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "…";
    }

    private bool ColumnLooksClp(List<string> headers, int column)
    {
        if (headers == null || column < 0 || column >= headers.Count) return false;
        string h = HeaderKey(headers[column]);
        if (string.IsNullOrWhiteSpace(h)) return false;
        return h.Contains("CLP") || h.Contains("PESO") || h.Contains("PESOS") || h.Contains("CHILE");
    }

    private bool EnsureUfValueConfigured()
    {
        if (valorUfClp > 0) return true;

        decimal value = PromptDecimal("Valor UF", "Ingresa el valor de 1 UF en CLP para convertir precios en pesos a UF:", "");
        if (value <= 0)
        {
            ShowToast("CLP → UF", "Ingresa un valor UF válido para convertir.", ToastKind.Warning);
            return false;
        }

        valorUfClp = value;
        return true;
    }

    private decimal PromptDecimal(string title, string message, string defaultValue)
    {
        using var form = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(460, 180),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = Color.White
        };

        var label = new Label { Dock = DockStyle.Top, Height = 54, Text = message, Padding = AppTheme.Pad(14, 12, 14, 0), ForeColor = AppTheme.TextDark };
        var txt = new MaterialTextBox { Dock = DockStyle.Top, Height = 28, Text = defaultValue, Margin = AppTheme.Pad(AppTheme.SpaceMD), BorderStyle = BorderStyle.None };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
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

        return form.ShowDialog(this) == DialogResult.OK ? ParseDecimal(txt.Text) : 0;
    }

    private void ConvertMaterialesClpToUf()
    {
        SaveMaterialesFromGrid();
        if (Materiales.Count == 0) return;
        if (!EnsureUfValueConfigured()) return;

        var resp = MessageBox.Show(
            $"Esto dividirá MAT UF y M/O UF de toda la lista por el valor UF configurado ({valorUfClp:N0} CLP).\n\nÚsalo solo si esos valores están en pesos chilenos.\n\n¿Continuar?",
            "CLP → UF",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (resp != DialogResult.Yes) return;

        foreach (var m in Materiales)
        {
            m.MatUf = ConvertClpToUf(m.MatUf);
            m.MoUf = ConvertClpToUf(m.MoUf);
        }

        InvalidateMaterialSearchIndex();
        LoadMaterialesGrid("");
        status.Text = $"Lista de precios convertida desde CLP a UF usando UF = {valorUfClp:N0} CLP.";
    }

    private async void ExportExcelWithDialog()
    {
        if (!exportAllowedFromFinalReview)
        {
            RequestExportThroughFinalReview("Excel");
            return;
        }

        try
        {
            SaveCurrentUiStateSafe();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar Excel",
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = SafeFileName(ProjectTitle()) + "_Reporte.xlsx",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var exportContext = BuildExportContext();
            using (BeginBusyOperation("Exportando Excel interno sin bloquear la interfaz..."))
            {
                await RunBackgroundAsync("Exportar Excel", () => services.ExcelExporter.Export(exportContext, dialog.FileName), showProgressDialog: true);
            }
            status.Text = $"Excel exportado: {Path.GetFileName(dialog.FileName)}";
            ShowToast("Excel exportado", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Exportar Excel", showUser: true);
        }
    }

    private async void ExportPdfWithDialog()
    {
        if (!exportAllowedFromFinalReview)
        {
            RequestExportThroughFinalReview("PDF");
            return;
        }

        try
        {
            SaveCurrentUiStateSafe();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar PDF de oferta",
                Filter = "PDF (*.pdf)|*.pdf",
                FileName = SafeFileName(ProjectTitle()) + "_Oferta.pdf",
                OverwritePrompt = true
            };
            if (!ShowOfferPdfSettingsDialog(exportAfterSave: false)) return;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var exportContext = BuildExportContext();
            using (BeginBusyOperation("Exportando PDF de oferta sin bloquear la interfaz..."))
            {
                await RunBackgroundAsync("Exportar PDF", () => services.PdfExporter.Export(exportContext, dialog.FileName), showProgressDialog: true);
            }
            status.Text = $"PDF exportado: {Path.GetFileName(dialog.FileName)}";
            ShowToast("PDF exportado", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Exportar PDF", showUser: true);
        }
    }

    private ExportProjectContext BuildExportContext()
    {
        EnsureDefaultOfferPdfData();
        var snapshot = CreateProjectSnapshot();
        var offer = CloneOfferPdfSettings(offerPdfSettings);
        ApplyUserLetterheadTo(offer);
        snapshot.Proyecto.OfertaPdf = offer;
        return new ExportProjectContext
        {
            Data = snapshot,
            CurrentProjectPath = currentProjectPath,
            ExportedBy = UserDisplayName(),
            ExportedAt = DateTime.Now,
            SensitivityMaterialPct = sensitivityMaterialPct,
            OfferNetAmountUf = OfferNetAmountUf(),
            ReviewSummary = BuildCurrentFinalReviewSummary()
        };
    }

    private void ExportProjectToXlsx(string path)
    {
        services.ExcelExporter.Export(BuildExportContext(), path);
    }

    private void ExportProjectToPdf(string path)
    {
        services.PdfExporter.Export(BuildExportContext(), path);
    }


    private async void ExportCubicacionReportExcelWithDialog()
    {
        try
        {
            SaveCurrentUiStateSafe();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar memoria de cubicación Excel",
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = SafeFileName(ProjectTitle()) + "_Memoria_Cubicacion.xlsx",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var exportContext = BuildExportContext();
            using (BeginBusyOperation("Exportando memoria de cubicación Excel..."))
            {
                await RunBackgroundAsync("Exportar memoria cubicación Excel", () => services.CubicacionReportExcelExporter.Export(exportContext, dialog.FileName), showProgressDialog: true);
            }
            status.Text = $"Memoria de cubicación Excel exportada: {Path.GetFileName(dialog.FileName)}";
            ShowToast("Memoria Excel exportada", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Memoria cubicación Excel", showUser: true);
        }
    }


    private async void ExportCubicacionReportPdfWithDialog()
    {
        try
        {
            SaveCurrentUiStateSafe();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar memoria de cubicación PDF",
                Filter = "PDF (*.pdf)|*.pdf",
                FileName = SafeFileName(ProjectTitle()) + "_Memoria_Cubicacion.pdf",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var exportContext = BuildExportContext();
            using (BeginBusyOperation("Exportando memoria de cubicación PDF..."))
            {
                await RunBackgroundAsync("Exportar memoria cubicación PDF", () => services.CubicacionReportPdfExporter.Export(exportContext, dialog.FileName), showProgressDialog: true);
            }
            status.Text = $"Memoria de cubicación PDF exportada: {Path.GetFileName(dialog.FileName)}";
            ShowToast("Memoria PDF exportada", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Memoria cubicación PDF", showUser: true);
        }
    }

    private List<(string Item, string Descripcion, string Unidad, decimal Cantidad, decimal TotalUf)> BuildOfferItemizadoClienteRows()
    {
        var cost = GetFullCostBreakdown();
        decimal ventaNeta = OfferNetAmountUf() > 0m ? OfferNetAmountUf() : (cost.TotalVentaNetoUf > 0m ? cost.TotalVentaNetoUf : cost.TotalVentaUf);

        var cubicacionByItem = Cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);

        var apuByItem = Apus
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalPartidaUf), StringComparer.OrdinalIgnoreCase);

        decimal baseTotal = 0m;
        foreach (var item in Itemizado.Where(x => !x.EsTitulo))
        {
            cubicacionByItem.TryGetValue(item.Id, out decimal cub);
            apuByItem.TryGetValue(item.Id, out decimal apu);
            baseTotal += cub > 0m ? cub : apu;
        }

        if (baseTotal <= 0m)
            baseTotal = Math.Max(1m, Cubicacion.Sum(x => x.UfTotal) + Apus.Sum(x => x.TotalPartidaUf));

        decimal factorVenta = ventaNeta > 0m ? ventaNeta / baseTotal : 1m;
        var rows = new List<(string Item, string Descripcion, string Unidad, decimal Cantidad, decimal TotalUf)>();

        foreach (var item in Itemizado)
        {
            if (item.EsTitulo)
            {
                rows.Add((item.Item, item.Descripcion, item.Unidad, item.Cantidad, 0m));
                continue;
            }

            cubicacionByItem.TryGetValue(item.Id, out decimal cubUf);
            apuByItem.TryGetValue(item.Id, out decimal apuUf);
            decimal baseUf = cubUf > 0m ? cubUf : apuUf;
            rows.Add((item.Item, item.Descripcion, item.Unidad, item.Cantidad, baseUf * factorVenta));
        }

        if (rows.Count == 0)
            rows.Add(("1", ProjectTitle(), "GL", 1m, ventaNeta));

        return rows;
    }

    private void AddSheetTitle(IXLWorksheet ws, string title, int columnCount)
        => ClosedXmlExportStyler.AddSheetTitle(ws, title, columnCount);

    private void SetHeaderRow(IXLWorksheet ws, int row, IEnumerable<string> headers, int startColumn = 1)
        => ClosedXmlExportStyler.SetHeaderRow(ws, row, headers, startColumn);

    private void StyleClosedXmlTable(IXLWorksheet ws, int headerRow, int firstColumn, int lastRow, int lastColumn, string tableName)
        => ClosedXmlExportStyler.StyleClosedXmlTable(ws, headerRow, firstColumn, lastRow, lastColumn, tableName);

    private void PrepareClosedXmlSheet(IXLWorksheet ws)
        => ClosedXmlExportStyler.PrepareClosedXmlSheet(ws);

    private void FinalizeClosedXmlWorksheet(IXLWorksheet ws)
        => ClosedXmlExportStyler.FinalizeClosedXmlWorksheet(ws);

    private void WriteInfoPair(IXLWorksheet ws, int row, string label, object? value, string? numberFormat = null)
        => ClosedXmlExportStyler.WriteInfoPair(ws, row, label, value, numberFormat);

    private string UfExcelFormat() => ClosedXmlExportStyler.UfExcelFormat();

    private string ClpExcelFormat() => ClosedXmlExportStyler.ClpExcelFormat();

    private string UsdExcelFormat() => ClosedXmlExportStyler.UsdExcelFormat();

    private string ProjectCurrencyExcelFormat()
        => ClosedXmlExportStyler.ProjectCurrencyExcelFormat(ProjectCurrencyLabel());

    private static double D(decimal value) => ClosedXmlExportStyler.ToDouble(value);

    private string EscapePdf(string value)
    {
        value = RemoveUnsupportedPdfChars(value ?? "");
        return value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }

    private string RemoveUnsupportedPdfChars(string value)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in value ?? "")
        {
            if (ch <= 255) sb.Append(ch);
            else if (ch == '²') sb.Append('2');
            else if (ch == '→') sb.Append("->");
            else if (ch == '—') sb.Append('-');
            else if (ch == '…') sb.Append("...");
            else sb.Append(' ');
        }
        return sb.ToString();
    }

    // ── Reporte ejecutivo automático ────────────────────────────────────────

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
}

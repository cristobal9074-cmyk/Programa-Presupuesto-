using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ExportOrchestrator
{
    private readonly ExportOrchestratorDeps _deps;

    public ExportOrchestrator(ExportOrchestratorDeps deps) => _deps = deps;

    public ExportOrchestratorDeps Deps => _deps;

    // ── Excel export ────────────────────────────────────────────────────────

    public async void ExportExcelWithDialog()
    {
        if (!_deps.IsExportAllowed())
        {
            _deps.RequestExportThroughFinalReview("Excel");
            return;
        }

        try
        {
            _deps.SaveUiState();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar Excel",
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = _deps.SafeFileName(_deps.GetProjectTitle()) + "_Reporte.xlsx",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;
            var exportContext = _deps.BuildExportContext();
            using (_deps.BeginBusyOperation("Exportando Excel interno sin bloquear la interfaz..."))
            {
                await _deps.RunBackgroundAsync("Exportar Excel", () => { _deps.Services.ExcelExporter.Export(exportContext, dialog.FileName); return true; }, true);
            }
            _deps.SetStatus($"Excel exportado: {Path.GetFileName(dialog.FileName)}");
            _deps.ShowToast("Excel exportado", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Exportar Excel");
            AppToast.ShowError($"Error al exportar Excel: {ex.Message}");
        }
    }

    // ── PDF export ──────────────────────────────────────────────────────────

    public async void ExportPdfWithDialog()
    {
        if (!_deps.IsExportAllowed())
        {
            _deps.RequestExportThroughFinalReview("PDF");
            return;
        }

        try
        {
            _deps.SaveUiState();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar PDF de oferta",
                Filter = "PDF (*.pdf)|*.pdf",
                FileName = _deps.SafeFileName(_deps.GetProjectTitle()) + "_Oferta.pdf",
                OverwritePrompt = true
            };
            if (!ShowOfferPdfSettingsDialog(exportAfterSave: false)) return;
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;
            var exportContext = _deps.BuildExportContext();
            using (_deps.BeginBusyOperation("Exportando PDF de oferta sin bloquear la interfaz..."))
            {
                await _deps.RunBackgroundAsync("Exportar PDF", () => { _deps.Services.PdfExporter.Export(exportContext, dialog.FileName); return true; }, true);
            }
            _deps.SetStatus($"PDF exportado: {Path.GetFileName(dialog.FileName)}");
            _deps.ShowToast("PDF exportado", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Exportar PDF");
            AppToast.ShowError($"Error al exportar PDF: {ex.Message}");
        }
    }

    // ── Cubicacion report exports ───────────────────────────────────────────

    public async void ExportCubicacionReportExcelWithDialog()
    {
        try
        {
            _deps.SaveUiState();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar memoria de cubicación Excel",
                Filter = "Excel (*.xlsx)|*.xlsx",
                FileName = _deps.SafeFileName(_deps.GetProjectTitle()) + "_Memoria_Cubicacion.xlsx",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;
            var exportContext = _deps.BuildExportContext();
            using (_deps.BeginBusyOperation("Exportando memoria de cubicación Excel..."))
            {
                await _deps.RunBackgroundAsync("Exportar memoria cubicación Excel", () => { _deps.Services.CubicacionReportExcelExporter.Export(exportContext, dialog.FileName); return true; }, true);
            }
            _deps.SetStatus($"Memoria de cubicación Excel exportada: {Path.GetFileName(dialog.FileName)}");
            _deps.ShowToast("Memoria Excel exportada", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Memoria cubicación Excel");
            AppToast.ShowError($"Error al exportar memoria: {ex.Message}");
        }
    }

    public async void ExportCubicacionReportPdfWithDialog()
    {
        try
        {
            _deps.SaveUiState();
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar memoria de cubicación PDF",
                Filter = "PDF (*.pdf)|*.pdf",
                FileName = _deps.SafeFileName(_deps.GetProjectTitle()) + "_Memoria_Cubicacion.pdf",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;
            var exportContext = _deps.BuildExportContext();
            using (_deps.BeginBusyOperation("Exportando memoria de cubicación PDF..."))
            {
                await _deps.RunBackgroundAsync("Exportar memoria cubicación PDF", () => { _deps.Services.CubicacionReportPdfExporter.Export(exportContext, dialog.FileName); return true; }, true);
            }
            _deps.SetStatus($"Memoria de cubicación PDF exportada: {Path.GetFileName(dialog.FileName)}");
            _deps.ShowToast("Memoria PDF exportada", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Memoria cubicación PDF");
            AppToast.ShowError($"Error al exportar memoria: {ex.Message}");
        }
    }

    // ── Project-level export wrappers ───────────────────────────────────────

    public void ExportProjectToXlsx(string path)
    {
        _deps.Services.ExcelExporter.Export(_deps.BuildExportContext(), path);
    }

    public void ExportProjectToPdf(string path)
    {
        _deps.Services.PdfExporter.Export(_deps.BuildExportContext(), path);
    }

    // ── Offer rows for client ───────────────────────────────────────────────

    public List<(string Item, string Descripcion, string Unidad, decimal Cantidad, decimal TotalUf)> BuildOfferItemizadoClienteRows()
    {
        var cost = _deps.GetCostBreakdown();
        decimal ventaNeta = _deps.GetOfferNetAmount() > 0m ? _deps.GetOfferNetAmount() : (cost.TotalVentaNetoUf > 0m ? cost.TotalVentaNetoUf : cost.TotalVentaUf);

        var data = _deps.GetProjectData();
        var cubicacionByItem = data.Cubicacion
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId) && !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);

        var apuByItem = data.Apus
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalPartidaUf), StringComparer.OrdinalIgnoreCase);

        decimal baseTotal = 0m;
        foreach (var item in data.Itemizado.Where(x => !x.EsTitulo))
        {
            cubicacionByItem.TryGetValue(item.Id, out decimal cub);
            apuByItem.TryGetValue(item.Id, out decimal apu);
            baseTotal += cub > 0m ? cub : apu;
        }

        if (baseTotal <= 0m)
            baseTotal = Math.Max(1m, data.Cubicacion.Sum(x => x.UfTotal) + data.Apus.Sum(x => x.TotalPartidaUf));

        decimal factorVenta = ventaNeta > 0m ? ventaNeta / baseTotal : 1m;
        var rows = new List<(string Item, string Descripcion, string Unidad, decimal Cantidad, decimal TotalUf)>();

        foreach (var item in data.Itemizado)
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
            rows.Add(("1", _deps.GetProjectTitle(), "GL", 1m, ventaNeta));

        return rows;
    }

    // ── Reporte ejecutivo ───────────────────────────────────────────────────

    public void ShowExecutiveReportPage()
    {
        _deps.ClearWorkspace();
        var card = _deps.CreateCleanCard("REPORTE EJECUTIVO AUTOMÁTICO", "PDF de una página con KPIs, workflow, varianza y firma digital");
        _deps.Workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        card.Controls.Add(root); root.BringToFront();
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Genera un PDF ejecutivo de una página para cliente: total venta, margen, estado de workflow, alertas y firma/hash.", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel }, 0, 0);
        root.Controls.Add(BuildExecutiveReportPreview(), 0, 1);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var export = _deps.CreateActionButton("Exportar PDF ejecutivo", AppTheme.Navy, AppTheme.OnPrimary, 190);
        export.Click += (_, _) => ExportExecutiveOnePagePdf();
        footer.Controls.Add(export);
        root.Controls.Add(footer, 0, 2);
    }

    private Control BuildExecutiveReportPreview()
    {
        var grid = _deps.CreateGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Concepto", "CONCEPTO");
        grid.Columns.Add("Valor", "VALOR");
        var cost = _deps.GetCostBreakdown();
        var variance = _deps.AnalyzeVariance();
        var alerts = _deps.EvaluateAlerts();
        grid.Rows.Add("Proyecto", _deps.GetProjectTitle());
        grid.Rows.Add("Cliente", _deps.GetClientName());
        grid.Rows.Add("Total venta", _deps.FormatMoneyFromUf(cost.TotalVentaUf));
        grid.Rows.Add("Margen real", cost.MargenRealPct.ToString("N1") + "%");
        grid.Rows.Add("Estado presupuesto", _deps.GetBudgetStatus());
        grid.Rows.Add("Varianza", variance.DeltaActualVsBasePct.ToString("+0.0;-0.0;0.0") + "%");
        grid.Rows.Add("Alertas activas", alerts.Count.ToString("N0"));
        grid.Rows.Add("Firma", BuildExecutiveSignatureHash(cost.TotalVentaUf, variance.DeltaActualVsBaseUf));
        return grid;
    }

    public void ExportExecutiveOnePagePdf()
    {
        try
        {
            using var dialog = new SaveFileDialog { Title = "Exportar reporte ejecutivo", Filter = "PDF (*.pdf)|*.pdf", FileName = _deps.SafeFileName(_deps.GetProjectTitle()) + "_reporte_ejecutivo.pdf" };
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;
            var cost = _deps.GetCostBreakdown();
            var variance = _deps.AnalyzeVariance();
            var alerts = _deps.EvaluateAlerts();
            var sb = new StringBuilder();
            AppendTextPdf(sb, 48, 790, "REPORTE EJECUTIVO", 18, true, AppTheme.Navy);
            AppendTextPdf(sb, 48, 762, _deps.GetProjectTitle(), 13, true, AppTheme.TextDark);
            AppendTextPdf(sb, 48, 742, "Cliente: " + _deps.GetClientName() + " · Fecha: " + DateTime.Today.ToString("dd/MM/yyyy"), 9, false, AppTheme.Muted);
            AppendTextPdf(sb, 48, 700, "Total venta", 9, true, AppTheme.Muted);
            AppendTextPdf(sb, 48, 674, _deps.FormatMoneyFromUf(cost.TotalVentaUf), 20, true, AppTheme.Blue);
            AppendTextPdf(sb, 260, 700, "Margen real", 9, true, AppTheme.Muted);
            AppendTextPdf(sb, 260, 674, cost.MargenRealPct.ToString("N1") + "%", 20, true, AppTheme.Green);
            AppendTextPdf(sb, 420, 700, "Estado", 9, true, AppTheme.Muted);
            AppendTextPdf(sb, 420, 674, _deps.GetBudgetStatus(), 16, true, AppTheme.Navy);
            AppendTextPdf(sb, 48, 628, "Varianza vs base: " + variance.DeltaActualVsBasePct.ToString("+0.0;-0.0;0.0") + "%  (" + _deps.FormatUfDelta(variance.DeltaActualVsBaseUf) + ")", 11, true, _deps.VarianceColor(variance.DeltaActualVsBasePct, 10));
            AppendTextPdf(sb, 48, 594, "Workflow", 12, true, AppTheme.Navy);
            int draft = _deps.PartidaWorkflow.Count(x => _deps.WorkflowEquals(x.Estado, _deps.WorkflowDraftConst));
            int review = _deps.PartidaWorkflow.Count(x => _deps.WorkflowEquals(x.Estado, _deps.WorkflowReviewConst));
            int approved = _deps.PartidaWorkflow.Count(x => _deps.WorkflowEquals(x.Estado, _deps.WorkflowApprovedConst));
            AppendTextPdf(sb, 48, 572, $"Borrador: {draft} · En revisión: {review} · Aprobado: {approved}", 10, false, AppTheme.TextDark);
            AppendTextPdf(sb, 48, 532, "Alertas", 12, true, AppTheme.Navy);
            int y = 510;
            foreach (string alert in alerts.Take(6)) { AppendTextPdf(sb, 58, y, "• " + alert, 9, false, AppTheme.Red, 480); y -= 18; }
            if (alerts.Count == 0) AppendTextPdf(sb, 58, y, "Sin alertas activas.", 9, false, AppTheme.Green);
            string hash = BuildExecutiveSignatureHash(cost.TotalVentaUf, variance.DeltaActualVsBaseUf);
            AppendTextPdf(sb, 48, 86, "Firma digital/hash: " + hash, 8, false, AppTheme.Muted, 500);
            AppendTextPdf(sb, 48, 66, "Generado por Presupuesto Eléctrico PRO · " + _deps.GetUserDisplayName(), 8, false, AppTheme.Muted, 500);
            WritePdf(dialog.FileName, new List<string> { sb.ToString() }, logo: null);
            _deps.SetStatus("Reporte ejecutivo PDF exportado.");
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Reporte ejecutivo automático");
            AppToast.ShowError($"Error al exportar reporte ejecutivo: {ex.Message}");
        }
    }

    private static string BuildExecutiveSignatureHash(decimal total, decimal delta)
    {
        string raw = $"{total:0.0000}|{delta:0.0000}";
        using var sha = System.Security.Cryptography.SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(raw)))[..20];
    }

    // ── UF helpers ──────────────────────────────────────────────────────────

    public bool EnsureUfValueConfigured()
    {
        if (_deps.GetUfValue() > 0) return true;

        decimal value = PromptDecimal("Valor UF", "Ingresa el valor de 1 UF en CLP para convertir precios en pesos a UF:", "");
        if (value <= 0)
        {
            _deps.ShowToast("CLP → UF", "Ingresa un valor UF válido para convertir.", ToastKind.Warning);
            return false;
        }

        _deps.SetUfValue(value);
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
            BackColor = AppTheme.Panel
        };

        var label = new Label { Dock = DockStyle.Top, Height = 54, Text = message, Padding = AppTheme.Pad(14, 12, 14, 0), ForeColor = AppTheme.TextDark };
        var txt = new MaterialTextBox { Dock = DockStyle.Top, Height = 28, Text = defaultValue, Margin = AppTheme.Pad(AppTheme.SpaceMD), BorderStyle = BorderStyle.None };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        var ok = _deps.CreateActionButton("Aceptar", AppTheme.Navy, AppTheme.OnPrimary, 100);
        var cancel = _deps.CreateActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 100);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        form.Controls.Add(buttons);
        form.Controls.Add(txt);
        form.Controls.Add(label);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        return form.ShowDialog(_deps.OwnerForm) == DialogResult.OK ? _deps.ParseDecimal(txt.Text) : 0;
    }

    // ── Area/material totals ────────────────────────────────────────────────

    public List<(string Area, decimal Total)> GetAreaTotals() => _deps.GetAreaTotals();
    public List<(string Codigo, string Descripcion, string Unidad, decimal Cantidad, decimal Total)> GetMaterialTotals() => _deps.GetMaterialTotals();

    // ── OfferPdf settings dialog ────────────────────────────────────────────

    public bool ShowOfferPdfSettingsDialog(bool exportAfterSave)
    {
        try
        {
            _deps.EnsureDefaultOfferPdfData();
            var working = _deps.CloneOfferPdfSettings(_deps.GetOfferPdfSettings());
            _deps.ApplyUserLetterheadTo(working);

            using var form = new Form
            {
                Text = "PDF de oferta - datos editables",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(1080, 760),
                MinimumSize = new Size(980, 680),
                BackColor = AppTheme.Panel,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false,
                MaximizeBox = true
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 3,
                ColumnCount = 1,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(AppTheme.SpaceMD)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            form.Controls.Add(root);

            var headerPanel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel };
            var title = new Label
            {
                Dock = DockStyle.Top,
                Height = 34,
                Text = "PDF de oferta con portada profesional",
                Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                TextAlign = ContentAlignment.MiddleLeft
            };
            var subtitle = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                Text = "Todo lo que se edite aquí queda guardado en el proyecto: portada, monto, duración, condiciones, productos/marcas y listado de planos.",
                Font = AppTheme.Fonts.Body(),
                ForeColor = AppTheme.Muted,
                TextAlign = ContentAlignment.MiddleLeft
            };
            headerPanel.Controls.Add(subtitle);
            headerPanel.Controls.Add(title);
            root.Controls.Add(headerPanel, 0, 0);

            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = AppTheme.Fonts.Body(),
                Padding = new Point(12, 5)
            };
            root.Controls.Add(tabs, 0, 1);

            TextBox Txt(string value, int maxLength = 500) => new MaterialTextBox
            {
                Dock = DockStyle.Fill,
                Text = value ?? "",
                BorderStyle = BorderStyle.None,
                MaxLength = maxLength,
                Font = AppTheme.Fonts.Body()
            };

            TextBox Multi(string value) => new TextBox
            {
                Dock = DockStyle.Fill,
                Text = value ?? "",
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = AppTheme.Fonts.Body(),
                AcceptsReturn = true,
                AcceptsTab = true
            };

            Label Lbl(string text) => new Label
            {
                Dock = DockStyle.Fill,
                Text = text,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.Body(FontStyle.Bold)
            };

            TableLayoutPanel MakeTable(int rows)
            {
                var t = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 2,
                    RowCount = rows,
                    Padding = AppTheme.Pad(AppTheme.SpaceMD),
                    BackColor = AppTheme.Panel
                };
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
                return t;
            }

            var tabPortada = new TabPage("Portada");
            var portada = MakeTable(15);
            tabPortada.Controls.Add(portada);
            tabs.TabPages.Add(tabPortada);

            var txtCompany = Txt(working.CompanyName, 120);
            var txtRut = Txt(working.CompanyRut, 30);
            var txtAddress = Txt(working.CompanyAddress, 160);
            var txtPhone = Txt(working.CompanyPhone, 80);
            var txtEmail = Txt(working.CompanyEmail, 100);
            var txtWeb = Txt(working.CompanyWebsite, 100);
            var txtLogo = Txt(working.LogoPath, 260);
            var logoPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = AppTheme.Panel };
            logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            var btnLogo = _deps.CreateActionButton("Buscar...", AppTheme.Panel, AppTheme.Navy, 96);
            btnLogo.Click += (_, _) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Title = "Seleccionar logo",
                    Filter = "Imagen (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos (*.*)|*.*",
                    Multiselect = false
                };
                if (dlg.ShowDialog(form) == DialogResult.OK)
                    txtLogo.Text = dlg.FileName;
            };
            logoPanel.Controls.Add(txtLogo, 0, 0);
            logoPanel.Controls.Add(btnLogo, 1, 0);

            var txtOfferTitle = Txt(working.OfferTitle, 120);
            var txtOfferNumber = Txt(working.OfferNumber, 80);
            var txtRevisionTag = Txt(working.RevisionTag, 20);
            var dtOfferDate = new DateTimePicker { Dock = DockStyle.Fill, Value = working.OfferDate == default ? DateTime.Today : working.OfferDate, Format = DateTimePickerFormat.Long };
            var txtRecipient = Txt(working.RecipientName, 100);
            var txtRecipientCompany = Txt(working.RecipientCompany, 120);
            var txtReference = Txt(working.Reference, 140);

            void AddRow(TableLayoutPanel table, int row, string label, Control control)
            {
                table.Controls.Add(Lbl(label), 0, row);
                table.Controls.Add(control, 1, row);
            }

            AddRow(portada, 0, "Empresa", txtCompany);
            AddRow(portada, 1, "RUT", txtRut);
            AddRow(portada, 2, "Dirección", txtAddress);
            AddRow(portada, 3, "Teléfono", txtPhone);
            AddRow(portada, 4, "Correo", txtEmail);
            AddRow(portada, 5, "Web", txtWeb);
            AddRow(portada, 6, "Logo", logoPanel);
            AddRow(portada, 7, "Título oferta", txtOfferTitle);
            AddRow(portada, 8, "N° oferta", txtOfferNumber);
            AddRow(portada, 9, "Revisión", txtRevisionTag);
            AddRow(portada, 10, "Fecha", dtOfferDate);
            AddRow(portada, 11, "Destinatario", txtRecipient);
            AddRow(portada, 12, "Empresa cliente", txtRecipientCompany);
            AddRow(portada, 13, "Referencia", txtReference);

            var tabComercial = new TabPage("Comercial");
            var comercial = MakeTable(9);
            tabComercial.Controls.Add(comercial);
            tabs.TabPages.Add(tabComercial);

            var txtDuration = Txt(working.ProjectDuration, 80);
            var numValidity = new NumericUpDown { Dock = DockStyle.Left, Width = 120, Minimum = 1, Maximum = 365, Value = Math.Max(1, Math.Min(365, working.ValidityDays)) };
            var chkIva = new CheckBox { Dock = DockStyle.Fill, Text = "Indicar que se debe agregar 19% IVA cuando corresponda", Checked = working.IncludeIvaNote, ForeColor = AppTheme.TextDark };
            var chkManual = new CheckBox { Dock = DockStyle.Fill, Text = "Usar monto manual en vez del total calculado", Checked = working.UseManualNetAmountUf, ForeColor = AppTheme.TextDark };
            var txtManualAmount = Txt(working.ManualNetAmountUf > 0 ? working.ManualNetAmountUf.ToString("N3") : "", 30);
            var txtSignatureName = Txt(working.SignatureName, 100);
            var txtSignatureRole = Txt(working.SignatureRole, 80);
            var txtSignaturePhone = Txt(working.SignaturePhone, 60);
            var txtSignatureEmail = Txt(working.SignatureEmail, 100);

            AddRow(comercial, 0, "Duración proyecto", txtDuration);
            AddRow(comercial, 1, "Validez oferta", numValidity);
            AddRow(comercial, 2, "IVA", chkIva);
            AddRow(comercial, 3, "Monto", chkManual);
            AddRow(comercial, 4, "Monto manual UF", txtManualAmount);
            AddRow(comercial, 5, "Firma nombre", txtSignatureName);
            AddRow(comercial, 6, "Firma cargo", txtSignatureRole);
            AddRow(comercial, 7, "Firma teléfono", txtSignaturePhone);
            AddRow(comercial, 8, "Firma correo", txtSignatureEmail);

            var tabCarta = new TabPage("Carta presentación");
            var cartaLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                BackColor = AppTheme.Panel
            };
            cartaLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            cartaLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            cartaLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var chkLetterInclude = new CheckBox
            {
                Dock = DockStyle.Fill,
                Text = "Incluir esta carta como primera hoja de contenido del PDF de oferta",
                Checked = working.IncludePresentationLetter,
                Font = AppTheme.Fonts.Body(FontStyle.Bold),
                ForeColor = AppTheme.TextDark
            };
            var txtLetterTitle = Txt(working.PresentationLetterTitle, 120);
            var txtLetterText = Multi(working.PresentationLetterText);
            cartaLayout.Controls.Add(chkLetterInclude, 0, 0);
            cartaLayout.Controls.Add(txtLetterTitle, 0, 1);
            cartaLayout.Controls.Add(TextBoxCard("Texto libre de presentación, alcance de oferta, exclusiones y condiciones de pago", txtLetterText), 0, 2);
            tabCarta.Controls.Add(cartaLayout);
            tabs.TabPages.Add(tabCarta);

            var tabTextos = new TabPage("Alcances / condiciones");
            var textLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 3,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                BackColor = AppTheme.Panel
            };
            textLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            textLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            textLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            tabTextos.Controls.Add(textLayout);
            tabs.TabPages.Add(tabTextos);

            Panel TextBoxCard(string label, TextBox box)
            {
                var panel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(6, 28, 6, 6) };
                panel.Paint += (_, e) =>
                {
                    using var p = new Pen(AppTheme.Border);
                    e.Graphics.DrawRectangle(p, 0, 0, panel.Width - 1, panel.Height - 1);
                };
                var lbl = new Label { Text = label, AutoSize = true, Location = new Point(10, 7), ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold), BackColor = AppTheme.Panel };
                panel.Controls.Add(box);
                panel.Controls.Add(lbl);
                return panel;
            }

            var txtScope = Multi(working.ScopeText);
            var txtExclusions = Multi(working.ExclusionsText);
            var txtConditions = Multi(working.CommercialConditionsText);
            var txtObservations = Multi(working.ObservationsText);
            textLayout.Controls.Add(TextBoxCard("Alcances incluidos", txtScope), 0, 0);
            textLayout.Controls.Add(TextBoxCard("Exclusiones", txtExclusions), 1, 0);
            textLayout.Controls.Add(TextBoxCard("Condiciones comerciales", txtConditions), 0, 1);
            textLayout.Controls.Add(TextBoxCard("Observaciones / notas técnicas", txtObservations), 1, 1);

            var antBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = AppTheme.Pad(0, 0, 0, 6),
                BackColor = AppTheme.Panel
            };
            var btnExclusionsFromAnt = _deps.CreateActionButton("Completar exclusiones desde antecedentes", AppTheme.Panel, AppTheme.Navy, 280);
            btnExclusionsFromAnt.Click += (_, _) =>
            {
                string draft = new AntecedentesTecnicosService().BuildExclusionsDraft(_deps.ProjectSession.ProjectInfo.AntecedentesTecnicos);
                if (string.IsNullOrWhiteSpace(draft))
                {
                    AppToast.ShowInfo("No hay exclusiones marcadas en antecedentes técnicos.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtExclusions.Text.Trim()))
                    txtExclusions.Text = draft;
                else
                    txtExclusions.Text = txtExclusions.Text.TrimEnd() + Environment.NewLine + draft;
            };
            antBar.Controls.Add(btnExclusionsFromAnt);
            textLayout.Controls.Add(antBar, 0, 2);
            textLayout.SetColumnSpan(antBar, 2);

            var tabProductos = new TabPage("Productos y marcas");
            var gridProducts = _deps.CreateGrid();
            gridProducts.Dock = DockStyle.Fill;
            gridProducts.AllowUserToAddRows = true;
            gridProducts.AllowUserToDeleteRows = true;
            gridProducts.SelectionMode = DataGridViewSelectionMode.CellSelect;
            gridProducts.Columns.Add("Categoria", "CATEGORÍA");
            gridProducts.Columns.Add("Marca", "MARCA / FABRICANTE");
            gridProducts.Columns.Add("Especificacion", "ESPECIFICACIÓN / EQUIVALENTE TÉCNICO");
            gridProducts.Columns[0].Width = 210;
            gridProducts.Columns[1].Width = 220;
            gridProducts.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var row in working.Productos)
                gridProducts.Rows.Add(row.Categoria, row.Marca, row.Especificacion);
            tabProductos.Controls.Add(gridProducts);
            tabs.TabPages.Add(tabProductos);

            var tabPlanos = new TabPage("Listado de planos");
            var planosLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            planosLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            planosLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var gridPlans = _deps.CreateGrid();
            gridPlans.Dock = DockStyle.Fill;
            gridPlans.AllowUserToAddRows = true;
            gridPlans.AllowUserToDeleteRows = true;
            gridPlans.SelectionMode = DataGridViewSelectionMode.CellSelect;
            gridPlans.Columns.Add("Revision", "REV.");
            gridPlans.Columns.Add("Codigo", "CÓDIGO / LÁMINA");
            gridPlans.Columns.Add("Descripcion", "DESCRIPCIÓN");
            gridPlans.Columns.Add("Disciplina", "DISCIPLINA");
            gridPlans.Columns[0].Width = 80;
            gridPlans.Columns[1].Width = 210;
            gridPlans.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            gridPlans.Columns[3].Width = 160;
            foreach (var row in working.Planos)
                gridPlans.Rows.Add(row.Revision, row.Codigo, row.Descripcion, row.Disciplina);

            var planosBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = AppTheme.Pad(8, 6, 8, 0),
                BackColor = AppTheme.Panel
            };
            var btnImportPlanos = _deps.CreateActionButton("Importar planos vigentes desde antecedentes", AppTheme.Panel, AppTheme.Navy, 290);
            btnImportPlanos.Click += (_, _) =>
            {
                var svc = new AntecedentesTecnicosService();
                foreach (var plano in svc.GetPlanosVigentesParaOferta(_deps.ProjectSession.ProjectInfo.AntecedentesTecnicos))
                {
                    bool exists = false;
                    foreach (DataGridViewRow existing in gridPlans.Rows)
                    {
                        if (existing.IsNewRow) continue;
                        string c = Convert.ToString(existing.Cells["Codigo"].Value) ?? "";
                        string r = Convert.ToString(existing.Cells["Revision"].Value) ?? "";
                        if (string.Equals(c.Trim(), plano.Codigo, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(r.Trim(), plano.Revision, StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (!exists)
                        gridPlans.Rows.Add(plano.Revision, plano.Codigo, plano.Descripcion, plano.Disciplina);
                }
            };
            planosBar.Controls.Add(btnImportPlanos);
            planosLayout.Controls.Add(planosBar, 0, 0);
            planosLayout.Controls.Add(gridPlans, 0, 1);
            tabPlanos.Controls.Add(planosLayout);
            tabs.TabPages.Add(tabPlanos);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(0, 8, 0, 0)
            };
            var ok = _deps.CreateActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
            var cancel = _deps.CreateActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
            var preview = _deps.CreateActionButton("Vista previa PDF", AppTheme.Panel, AppTheme.Navy, 150);
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (_, _) =>
            {
                ApplyOfferDialogValues();
                form.DialogResult = DialogResult.OK;
                form.Close();
            };
            preview.Click += (_, _) =>
            {
                try
                {
                    ApplyOfferDialogValues(toWorkingOnly: true);
                    var previous = _deps.GetOfferPdfSettings();
                    string previewPath = Path.Combine(Path.GetTempPath(), _deps.SafeFileName(_deps.GetProjectTitle()) + "_VistaPreviaOferta.pdf");
                    try
                    {
                        _deps.SetOfferPdfSettings(_deps.CloneOfferPdfSettings(working));
                        ExportOfferPdf(previewPath);
                    }
                    finally
                    {
                        _deps.SetOfferPdfSettings(previous);
                    }
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(previewPath) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    _deps.ReportError(ex, "Vista previa PDF oferta");
                    AppToast.ShowError($"Error en vista previa: {ex.Message}");
                }
            };
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);
            footer.Controls.Add(preview);
            root.Controls.Add(footer, 0, 2);
            form.AcceptButton = ok;
            form.CancelButton = cancel;

            void ApplyOfferDialogValues(bool toWorkingOnly = false)
            {
                working.CompanyName = AppTextValidator.NormalizeText(txtCompany.Text, "", 120);
                working.CompanyRut = AppTextValidator.NormalizeText(txtRut.Text, "", 30);
                working.CompanyAddress = AppTextValidator.NormalizeText(txtAddress.Text, "", 160);
                working.CompanyPhone = AppTextValidator.NormalizeText(txtPhone.Text, "", 80);
                working.CompanyEmail = AppTextValidator.NormalizeText(txtEmail.Text, "", 100);
                working.CompanyWebsite = AppTextValidator.NormalizeText(txtWeb.Text, "", 100);
                working.LogoPath = txtLogo.Text.Trim();
                working.OfferTitle = AppTextValidator.NormalizeText(txtOfferTitle.Text, "PRESUPUESTO INSTALACIONES ELÉCTRICAS", 120);
                working.OfferNumber = AppTextValidator.NormalizeText(txtOfferNumber.Text, DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), 80);
                working.RevisionTag = AppTextValidator.NormalizeText(txtRevisionTag.Text, "Rev 0", 20);
                working.OfferDate = dtOfferDate.Value.Date;
                working.RecipientName = AppTextValidator.NormalizeText(txtRecipient.Text, "Sr.", 100);
                working.RecipientCompany = AppTextValidator.NormalizeText(txtRecipientCompany.Text, "", 120);
                working.Reference = AppTextValidator.NormalizeText(txtReference.Text, "Presupuesto Instalaciones Eléctricas", 140);
                working.ProjectDuration = AppTextValidator.NormalizeText(txtDuration.Text, "", 80);
                working.ValidityDays = (int)numValidity.Value;
                working.IncludeIvaNote = chkIva.Checked;
                working.UseManualNetAmountUf = chkManual.Checked;
                working.ManualNetAmountUf = _deps.ParseDecimal(txtManualAmount.Text);
                working.SignatureName = AppTextValidator.NormalizeText(txtSignatureName.Text, "", 100);
                working.SignatureRole = AppTextValidator.NormalizeText(txtSignatureRole.Text, "", 80);
                working.SignaturePhone = AppTextValidator.NormalizeText(txtSignaturePhone.Text, "", 60);
                working.SignatureEmail = AppTextValidator.NormalizeText(txtSignatureEmail.Text, "", 100);
                working.ScopeText = txtScope.Text.Trim();
                working.ExclusionsText = txtExclusions.Text.Trim();
                working.CommercialConditionsText = txtConditions.Text.Trim();
                working.ObservationsText = txtObservations.Text.Trim();
                working.IncludePresentationLetter = chkLetterInclude.Checked;
                working.PresentationLetterTitle = AppTextValidator.NormalizeText(txtLetterTitle.Text, "CARTA DE PRESENTACIÓN", 120);
                working.PresentationLetterText = txtLetterText.Text.Trim();

                // El membrete es global: queda en UserPreferences para que el próximo
                // proyecto use la misma razón social, RUT, contacto y logo.
                var prefs = UserPreferencesStore.Load();
                prefs.LetterheadCompanyName = working.CompanyName;
                prefs.LetterheadRut = working.CompanyRut;
                prefs.LetterheadAddress = working.CompanyAddress;
                prefs.LetterheadPhone = working.CompanyPhone;
                prefs.LetterheadEmail = working.CompanyEmail;
                prefs.LetterheadWebsite = working.CompanyWebsite;
                prefs.LetterheadLogoPath = working.LogoPath;
                if (!toWorkingOnly)
                    UserPreferencesStore.Save(prefs);

                working.Productos = new List<OfferProductSpecificationRow>();
                foreach (DataGridViewRow row in gridProducts.Rows)
                {
                    if (row.IsNewRow) continue;
                    string categoria = Convert.ToString(row.Cells[0].Value)?.Trim() ?? "";
                    string marca = Convert.ToString(row.Cells[1].Value)?.Trim() ?? "";
                    string especificacion = Convert.ToString(row.Cells[2].Value)?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(categoria + marca + especificacion)) continue;
                    working.Productos.Add(new OfferProductSpecificationRow { Categoria = categoria, Marca = marca, Especificacion = especificacion });
                }

                working.Planos = new List<OfferPlanReferenceRow>();
                foreach (DataGridViewRow row in gridPlans.Rows)
                {
                    if (row.IsNewRow) continue;
                    string revision = Convert.ToString(row.Cells[0].Value)?.Trim() ?? "";
                    string codigo = Convert.ToString(row.Cells[1].Value)?.Trim() ?? "";
                    string descripcion = Convert.ToString(row.Cells[2].Value)?.Trim() ?? "";
                    string disciplina = Convert.ToString(row.Cells[3].Value)?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(revision + codigo + descripcion + disciplina)) continue;
                    working.Planos.Add(new OfferPlanReferenceRow { Revision = revision, Codigo = codigo, Descripcion = descripcion, Disciplina = string.IsNullOrWhiteSpace(disciplina) ? "Electricidad" : disciplina });
                }

                if (!toWorkingOnly)
                {
                    _deps.SetOfferPdfSettings(_deps.CloneOfferPdfSettings(working));
                    _deps.EnsureDefaultOfferPdfData();
                    _deps.MarkProjectDirty();
                }
            }

            bool accepted = form.ShowDialog(_deps.OwnerForm) == DialogResult.OK;
            if (accepted)
                _deps.SetStatus("Datos de oferta PDF actualizados.");
            return accepted;
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Editar oferta PDF");
            AppToast.ShowError($"Error al editar oferta PDF: {ex.Message}");
            return false;
        }
    }

    public decimal OfferNetAmount()
    {
        _deps.EnsureDefaultOfferPdfData();
        var cost = _deps.GetCostBreakdown();
        var settings = _deps.GetOfferPdfSettings();
        if (settings.UseManualNetAmountUf && settings.ManualNetAmountUf > 0)
            return settings.ManualNetAmountUf;
        return cost.TotalVentaUf;
    }

    public void ExportOfferPdf(string path)
    {
        ExportProjectToPdf(path);
    }

    // ── Presentation Letter ─────────────────────────────────────────────────

    public void ShowPresentationLetterDialog()
    {
        try
        {
            _deps.EnsureDefaultOfferPdfData();
            var working = _deps.CloneOfferPdfSettings(_deps.GetOfferPdfSettings());

            using var form = new Form
            {
                Text = "Carta de presentación",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(800, 600),
                MinimumSize = new Size(700, 500),
                BackColor = AppTheme.Panel,
                FormBorderStyle = FormBorderStyle.Sizable
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 4,
                ColumnCount = 1,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                BackColor = AppTheme.Panel
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            form.Controls.Add(root);

            root.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = "CARTA DE PRESENTACIÓN",
                Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            var chkInclude = new CheckBox
            {
                Dock = DockStyle.Fill,
                Text = "Incluir carta en el PDF de oferta",
                Checked = working.IncludePresentationLetter,
                Font = AppTheme.Fonts.Body(FontStyle.Bold),
                ForeColor = AppTheme.TextDark
            };
            root.Controls.Add(chkInclude, 0, 1);

            var txtContent = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = string.IsNullOrWhiteSpace(working.PresentationLetterText) ? _deps.GetDefaultPresentationLetterText() : working.PresentationLetterText,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = AppTheme.Fonts.Body(),
                AcceptsReturn = true,
                AcceptsTab = true
            };
            root.Controls.Add(txtContent, 0, 2);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = AppTheme.Panel
            };
            var ok = _deps.CreateActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
            var cancel = _deps.CreateActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
            ok.Click += (_, _) =>
            {
                working.IncludePresentationLetter = chkInclude.Checked;
                working.PresentationLetterText = txtContent.Text.Trim();
                working.PresentationLetterTitle = "CARTA DE PRESENTACIÓN";
                _deps.SetOfferPdfSettings(_deps.CloneOfferPdfSettings(working));
                _deps.EnsureDefaultOfferPdfData();
                _deps.MarkProjectDirty();
                form.DialogResult = DialogResult.OK;
                form.Close();
            };
            cancel.Click += (_, _) => form.Close();
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);
            root.Controls.Add(footer, 0, 3);
            form.AcceptButton = ok;
            form.CancelButton = cancel;

            form.ShowDialog(_deps.OwnerForm);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Carta de presentación");
            AppToast.ShowError($"Error al editar carta de presentación: {ex.Message}");
        }
    }


    // ── BC3 format ──────────────────────────────────────────────────────────

    public void ExportProjectToBc3WithDialog()
    {
        try
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar proyecto a BC3",
                Filter = "BC3 (*.bc3)|*.bc3",
                FileName = SanitizeFileName(_deps.GetProjectTitle()) + ".bc3",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;

            Fiebdc3ProjectExchange.Export(_deps.GetProjectData(), dialog.FileName);
            _deps.SetStatus($"BC3 exportado: {Path.GetFileName(dialog.FileName)}");
            _deps.ShowToast("BC3 exportado", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Exportar BC3");
            AppToast.ShowError($"Error al exportar BC3: {ex.Message}");
        }
    }

    public void ImportProjectFromBc3WithDialog()
    {
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Importar proyecto desde BC3",
                Filter = "BC3 (*.bc3)|*.bc3",
                Multiselect = false
            };
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;

            var result = Fiebdc3ProjectExchange.Import(dialog.FileName);
            if (result.Itemizado.Count == 0)
            {
                MessageBox.Show(_deps.OwnerForm,
                    "El archivo no contiene partidas importables." +
                    (result.Warnings.Count > 0 ? "\n\n" + string.Join("\n", result.Warnings.Take(8)) : ""),
                    "Importación BC3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var choice = MessageBox.Show(_deps.OwnerForm,
                $"Se encontraron {result.Itemizado.Count} partidas/capítulos, {result.Materiales.Count} recursos " +
                $"y {result.Cubicacion.Count} líneas de descomposición en \"{result.ProjectName}\".\n\n" +
                "SÍ: reemplazar el presupuesto actual.\n" +
                "NO: agregar al final del presupuesto actual.",
                "Importación BC3", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (choice == DialogResult.Cancel) return;

            var data = _deps.GetProjectData();
            if (choice == DialogResult.Yes)
            {
                data.Itemizado.Clear();
                data.Cubicacion.Clear();
            }

            data.Itemizado.AddRange(result.Itemizado);
            data.Cubicacion.AddRange(result.Cubicacion);

            var existing = new HashSet<string>(
                data.Materiales.Where(m => !string.IsNullOrWhiteSpace(m.Codigo)).Select(m => m.Codigo.Trim()),
                StringComparer.OrdinalIgnoreCase);
            int newMaterials = 0;
            foreach (var mat in result.Materiales)
            {
                if (!existing.Add(mat.Codigo)) continue;
                data.Materiales.Add(mat);
                newMaterials++;
            }

            _deps.MarkProjectDirty();
            _deps.Navigate(NavigationPage.Cubicacion);
            string warningSuffix = result.Warnings.Count > 0 ? $" · {result.Warnings.Count} advertencias" : "";
            _deps.ShowToast("Importación BC3",
                $"{result.Itemizado.Count} partidas · {newMaterials} materiales nuevos · {result.Cubicacion.Count} líneas{warningSuffix}",
                ToastKind.Success);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Importar BC3");
            AppToast.ShowError($"Error al importar BC3: {ex.Message}");
        }
    }

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Proyecto";
        foreach (char ch in Path.GetInvalidFileNameChars())
            name = name.Replace(ch, '_');
        return name.Trim().Length == 0 ? "Proyecto" : name.Trim();
    }

    // ── Excel import ────────────────────────────────────────────────────────

    private readonly ImportarItemizadoUseCase _importarItemizadoUseCase = new();

    public void ImportItemizadoFromExcel()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Importar itemizado desde Excel",
            Filter = "Excel (*.xlsx)|*.xlsx",
            Multiselect = false
        };

        if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;

        try
        {
            var rows = ReadFirstXlsxSheet(dialog.FileName);
            if (rows.Count == 0)
            {
                _deps.ShowToast("Importar itemizado", "El Excel no tiene datos.", ToastKind.Warning);
                return;
            }

            var parseResult = _importarItemizadoUseCase.Execute(rows);
            if (!string.IsNullOrEmpty(parseResult.Error))
            {
                MessageBox.Show(parseResult.Error, "Importar itemizado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var data = _deps.GetProjectData();
            if (data.Itemizado.Count > 0)
            {
                var resp = MessageBox.Show(
                    "Esto reemplazará el itemizado actual y borrará la cubicación asociada.\n\n¿Continuar?",
                    "Importar itemizado",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (resp != DialogResult.Yes) return;
            }

            _deps.PushUndoPoint("Importar itemizado desde Excel");
            data.Itemizado.Clear();
            data.Cubicacion.Clear();
            _deps.ProjectSession.QtyHeadersByItem.Clear();
            data.Itemizado.AddRange(parseResult.Rows);
            _deps.MarkProjectDirty();

            _deps.SetStatus($"Itemizado importado: {parseResult.Rows.Count:N0} filas.");
            _deps.ShowToast("Itemizado importado", $"Filas cargadas: {parseResult.Rows.Count:N0}", ToastKind.Success);

            _deps.Navigate(NavigationPage.Cubicacion);
        }
        catch (OperationCanceledException)
        {
            _deps.SetStatus("Importación de itemizado cancelada.");
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Importar itemizado");
            AppToast.ShowError($"Error al importar itemizado: {ex.Message}");
        }
    }

    public void ShowIntelligentExcelImportPreview()
    {
        try
        {
            using var dialog = new OpenFileDialog { Title = "Importación Excel inteligente", Filter = "Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm" };
            if (dialog.ShowDialog(_deps.OwnerForm) != DialogResult.OK) return;

            var sheetRows = _deps.Services.ItemizadoSpreadsheet.ReadFirstWorksheet(dialog.FileName);
            if (sheetRows.Count == 0) { AppToast.ShowWarning("El archivo no tiene datos."); return; }

            var rows = sheetRows.Take(120).Select(r => r.ToList()).ToList();
            if (rows.Count == 0) return;

            var headers = rows.First().Select(c => (c ?? "").Trim()).ToList();
            var map = BuildExcelColumnMap(headers);
            using var preview = new Form { Text = "Preview de importación inteligente", StartPosition = FormStartPosition.CenterParent, Size = new Size(1100, 720), BackColor = AppTheme.Panel };
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            preview.Controls.Add(root);
            root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"Columnas detectadas: {string.Join(", ", map.Select(kv => kv.Key + "=" + kv.Value))}", Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, BackColor = AppTheme.Panel }, 0, 0);
            var grid = _deps.CreateGrid();
            grid.Dock = DockStyle.Fill;
            foreach (var h in headers.Take(12)) grid.Columns.Add(SafeColumnName(h), h);
            foreach (var r in rows.Skip(1).Take(80))
            {
                var values = new object[Math.Min(headers.Count, 12)];
                for (int i = 0; i < values.Length; i++)
                    values[i] = i < r.Count ? r[i] : "";
                grid.Rows.Add(values);
            }
            root.Controls.Add(grid, 0, 1);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
            var importItem = _deps.CreateActionButton("Importar como itemizado", AppTheme.Navy, AppTheme.OnPrimary, 180);
            var importMat = _deps.CreateActionButton("Importar como materiales", AppTheme.Green, AppTheme.OnPrimary, 180);
            var cancel = _deps.CreateActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 100);
            cancel.Click += (_, _) => preview.Close();
            importItem.Click += (_, _) => { ImportPreviewAsItemizado(rows, map); preview.Close(); };
            importMat.Click += (_, _) => { ImportPreviewAsMaterials(rows, map); preview.Close(); };
            footer.Controls.Add(importMat); footer.Controls.Add(importItem); footer.Controls.Add(cancel);
            root.Controls.Add(footer, 0, 2);
            preview.ShowDialog(_deps.OwnerForm);
        }
        catch (Exception ex)
        {
            _deps.ReportError(ex, "Importación Excel inteligente");
            AppToast.ShowError($"Error en importación inteligente: {ex.Message}");
        }
    }

    private Dictionary<string, int> BuildExcelColumnMap(List<string> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Count; i++)
        {
            string h = (headers[i] ?? "").ToLowerInvariant();
            if (!map.ContainsKey("item") && (h.Contains("item") || h.Contains("ítem") || h.Contains("wbs"))) map["item"] = i;
            if (!map.ContainsKey("descripcion") && (h.Contains("desc") || h.Contains("glosa") || h.Contains("partida"))) map["descripcion"] = i;
            if (!map.ContainsKey("unidad") && (h.Contains("unidad") || h == "ud" || h == "u")) map["unidad"] = i;
            if (!map.ContainsKey("cantidad") && h.Contains("cant")) map["cantidad"] = i;
            if (!map.ContainsKey("codigo") && (h.Contains("codigo") || h.Contains("código") || h == "cod")) map["codigo"] = i;
            if (!map.ContainsKey("precio") && (h.Contains("precio") || h.Contains("uf") || h.Contains("valor"))) map["precio"] = i;
        }
        return map;
    }

    private void ImportPreviewAsItemizado(IReadOnlyList<List<string>> rows, Dictionary<string, int> map)
    {
        int imported = 0;
        var data = _deps.GetProjectData();
        var existing = new HashSet<string>(data.Itemizado.Select(x => (x.Item + "|" + x.Descripcion).ToLowerInvariant()));
        foreach (var r in rows.Skip(1))
        {
            string desc = CellString(r, map, "descripcion");
            if (string.IsNullOrWhiteSpace(desc)) continue;
            string item = CellString(r, map, "item");
            string key = (item + "|" + desc).ToLowerInvariant();
            if (existing.Contains(key)) continue;
            data.Itemizado.Add(new ItemizadoRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Item = string.IsNullOrWhiteSpace(item) ? (data.Itemizado.Count + 1).ToString(CultureInfo.InvariantCulture) : item,
                WBSCode = item,
                Descripcion = desc,
                Unidad = string.IsNullOrWhiteSpace(CellString(r, map, "unidad")) ? "GL" : CellString(r, map, "unidad").ToUpperInvariant(),
                Cantidad = Math.Max(0m, _deps.ParseDecimal(CellString(r, map, "cantidad")))
            });
            imported++;
        }
        _deps.MarkProjectDirty();
        _deps.SetStatus($"Importación inteligente: {imported:N0} partidas agregadas.");
        AppToast.ShowSuccess($"Se importaron {imported:N0} partidas nuevas. Duplicados omitidos.");
    }

    private void ImportPreviewAsMaterials(IReadOnlyList<List<string>> rows, Dictionary<string, int> map)
    {
        int added = 0, merged = 0;
        var data = _deps.GetProjectData();
        foreach (var r in rows.Skip(1))
        {
            string code = CellString(r, map, "codigo");
            string desc = CellString(r, map, "descripcion");
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(desc)) continue;
            var existing = data.Materiales.FirstOrDefault(x => string.Equals(x.Codigo, code, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(code));
            decimal price = _deps.ParseDecimal(CellString(r, map, "precio"));
            if (existing != null)
            {
                existing.Descripcion = string.IsNullOrWhiteSpace(desc) ? existing.Descripcion : desc;
                if (price > 0m) existing.MatUf = price;
                existing.FechaPrecio = DateTime.Today;
                merged++;
            }
            else
            {
                data.Materiales.Add(new MaterialRow
                {
                    Codigo = string.IsNullOrWhiteSpace(code) ? "MAT-" + (data.Materiales.Count + 1).ToString("0000") : code,
                    Descripcion = string.IsNullOrWhiteSpace(desc) ? "Material importado" : desc,
                    Unidad = string.IsNullOrWhiteSpace(CellString(r, map, "unidad")) ? "UN" : CellString(r, map, "unidad").ToUpperInvariant(),
                    MatUf = price,
                    FechaPrecio = DateTime.Today,
                    OrigenPrecio = "Importación inteligente"
                });
                added++;
            }
        }
        _deps.InvalidateMaterialSearchIndex();
        _deps.MarkProjectDirty();
        AppToast.ShowSuccess($"Materiales: {added:N0} nuevos, {merged:N0} actualizados.");
    }

    private static string SafeColumnName(string value)
    {
        string s = new string((value ?? "Col").Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
        return string.IsNullOrWhiteSpace(s) ? "Col" : s;
    }

    private static string CellString(IReadOnlyList<string> row, Dictionary<string, int> map, string key)
        => map.TryGetValue(key, out int col) && col >= 0 && col < row.Count ? (row[col] ?? "").Trim() : "";

    // ── XLSX raw parsing (zip-based, no ClosedXML dependency) ───────────────

    private static bool TryParseMaterialDate(string value, out DateTime date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        string text = value.Trim();
        if (DateTime.TryParse(text, CultureInfo.GetCultureInfo("es-CL"), DateTimeStyles.AssumeLocal, out date)) return true;
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out date)) return true;
        if (double.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out double oa) && oa > 1)
        {
            try { date = DateTime.FromOADate(oa); return true; } catch { }
        }
        return false;
    }

    private List<List<string>> ReadFirstXlsxSheet(string filePath)
    {
        using var archive = System.IO.Compression.ZipFile.OpenRead(filePath);
        var sharedStrings = ReadSharedStrings(archive);
        var sheets = GetWorksheetInfos(archive);

        if (sheets.Count == 0)
            throw new InvalidOperationException("No se encontró ninguna hoja en el Excel.");

        var selectedSheet = sheets.Count == 1
            ? sheets[0]
            : SelectWorksheet(filePath, sheets);

        var sheetEntry = archive.GetEntry(selectedSheet.Path)
            ?? throw new InvalidOperationException($"No se encontró la hoja: {selectedSheet.Path}");

        using var stream = sheetEntry.Open();
        var doc = System.Xml.Linq.XDocument.Load(stream);

        var output = new List<List<string>>();

        foreach (var row in doc.Descendants().Where(e => e.Name.LocalName == "row"))
        {
            var cells = new Dictionary<int, string>();
            int maxCol = -1;

            foreach (var cell in row.Elements().Where(e => e.Name.LocalName == "c"))
            {
                string reference = Convert.ToString(cell.Attribute("r")?.Value) ?? "";
                int colIndex = CellReferenceColumnIndex(reference);
                if (colIndex < 0) continue;

                string value = GetXlsxCellText(cell, sharedStrings);
                cells[colIndex] = value;
                maxCol = Math.Max(maxCol, colIndex);
            }

            if (maxCol < 0)
            {
                output.Add(new List<string>());
                continue;
            }

            var line = new List<string>();
            for (int c = 0; c <= maxCol; c++)
                line.Add(cells.TryGetValue(c, out var value) ? value : "");

            output.Add(line);
        }

        _deps.SetStatus($"Excel leído · hoja: {selectedSheet.Name}");
        return output;
    }

    private sealed class XlsxSheetInfo
    {
        public int Index { get; set; }
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public override string ToString() => $"{Index}. {Name}";
    }

    private List<XlsxSheetInfo> GetWorksheetInfos(System.IO.Compression.ZipArchive archive)
    {
        var workbookEntry = archive.GetEntry("xl/workbook.xml")
            ?? throw new InvalidOperationException("No se encontró xl/workbook.xml.");

        var relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")
            ?? throw new InvalidOperationException("No se encontró xl/_rels/workbook.xml.rels.");

        System.Xml.Linq.XDocument workbook;
        System.Xml.Linq.XDocument rels;

        using (var s = workbookEntry.Open()) workbook = System.Xml.Linq.XDocument.Load(s);
        using (var s = relsEntry.Open()) rels = System.Xml.Linq.XDocument.Load(s);

        var relTargets = rels.Descendants()
            .Where(e => e.Name.LocalName == "Relationship")
            .ToDictionary(
                e => Convert.ToString(e.Attribute("Id")?.Value) ?? "",
                e => Convert.ToString(e.Attribute("Target")?.Value) ?? "",
                StringComparer.OrdinalIgnoreCase);

        var result = new List<XlsxSheetInfo>();
        int index = 1;

        foreach (var sheet in workbook.Descendants().Where(e => e.Name.LocalName == "sheet"))
        {
            string name = Convert.ToString(sheet.Attribute("name")?.Value) ?? $"Hoja {index}";
            string relId = sheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value ?? "";

            if (string.IsNullOrWhiteSpace(relId) || !relTargets.TryGetValue(relId, out string? target) || string.IsNullOrWhiteSpace(target))
                continue;

            result.Add(new XlsxSheetInfo
            {
                Index = index,
                Name = name,
                Path = NormalizeWorkbookTargetPath(target)
            });

            index++;
        }

        return result;
    }

    private static string NormalizeWorkbookTargetPath(string target)
    {
        target = (target ?? "").Replace("\\", "/").Trim();
        if (target.StartsWith("/", StringComparison.Ordinal))
            return target.TrimStart('/');

        if (target.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
            return target;

        return "xl/" + target.TrimStart('/');
    }

    private XlsxSheetInfo SelectWorksheet(string filePath, List<XlsxSheetInfo> sheets)
    {
        using var form = new Form
        {
            Text = "Seleccionar hoja Excel",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(500, 430),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 64,
            Text = $"Selecciona la hoja que quieres importar\n{Path.GetFileName(filePath)}",
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(16, 0, 16, 0),
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel
        };

        var list = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Subtitle(),
            BorderStyle = BorderStyle.FixedSingle
        };
        foreach (var sheet in sheets) list.Items.Add(sheet);
        if (list.Items.Count > 0) list.SelectedIndex = 0;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        var ok = _deps.CreateActionButton("Importar hoja", AppTheme.Navy, AppTheme.OnPrimary, 135);
        var cancel = _deps.CreateActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 105);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        form.Controls.Add(list);
        form.Controls.Add(buttons);
        form.Controls.Add(title);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        list.DoubleClick += (_, _) => form.DialogResult = DialogResult.OK;

        if (form.ShowDialog(_deps.OwnerForm) != DialogResult.OK || list.SelectedItem is not XlsxSheetInfo selected)
            throw new OperationCanceledException("Importación cancelada por el usuario.");

        return selected;
    }

    private List<string> ReadSharedStrings(System.IO.Compression.ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        var values = new List<string>();

        if (entry == null) return values;

        using var stream = entry.Open();
        var doc = System.Xml.Linq.XDocument.Load(stream);

        foreach (var si in doc.Descendants().Where(e => e.Name.LocalName == "si"))
        {
            string text = string.Concat(si.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value));
            values.Add(text);
        }

        return values;
    }

    private static string GetXlsxCellText(System.Xml.Linq.XElement cell, List<string> sharedStrings)
    {
        string type = Convert.ToString(cell.Attribute("t")?.Value) ?? "";

        if (type == "inlineStr")
        {
            return string.Concat(cell.Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value));
        }

        string value = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? "";

        if (type == "s")
        {
            if (int.TryParse(value, out int index) && index >= 0 && index < sharedStrings.Count)
                return sharedStrings[index];
            return "";
        }

        return value;
    }

    private static int CellReferenceColumnIndex(string reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) return -1;

        int result = 0;
        int letters = 0;

        foreach (char ch in reference)
        {
            if (!char.IsLetter(ch)) break;

            result *= 26;
            result += char.ToUpperInvariant(ch) - 'A' + 1;
            letters++;
        }

        return letters == 0 ? -1 : result - 1;
    }

    // ── PDF helpers ─────────────────────────────────────────────────────────

    private static string EscapePdf(string value)
    {
        value = RemoveUnsupportedPdfChars(value ?? "");
        return value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }

    private static string RemoveUnsupportedPdfChars(string value)
    {
        var sb = new StringBuilder();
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

    private static string ShortLabel(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "General";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "…";
    }

    private static bool ColumnLooksClp(List<string> headers, int column)
    {
        if (headers == null || column < 0 || column >= headers.Count) return false;
        string h = ItemizadoImportParser.HeaderKey(headers[column]);
        if (string.IsNullOrWhiteSpace(h)) return false;
        return h.Contains("CLP") || h.Contains("PESO") || h.Contains("PESOS") || h.Contains("CHILE");
    }

    // ── PDF generation primitives ───────────────────────────────────────────

    private sealed class PdfEmbeddedImage
    {
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public int Width { get; set; }
        public int Height { get; set; }
    }

    private void AppendCompanyHeader(StringBuilder sb, OfferPdfSettings s, PdfEmbeddedImage? logo, bool hasLogo, int x, int y, bool large = false)
    {
        if (hasLogo && logo != null)
        {
            decimal maxW = large ? 150m : 110m;
            decimal maxH = large ? 62m : 45m;
            decimal ratio = logo.Width <= 0 || logo.Height <= 0 ? 1m : (decimal)logo.Width / logo.Height;
            decimal w = maxW;
            decimal h = w / ratio;
            if (h > maxH) { h = maxH; w = h * ratio; }
            AppendImage(sb, x, y - (int)h + 10, w, h);
        }
        else
        {
            AppendTextPdf(sb, x, y, s.CompanyName, large ? 15 : 11, true, AppTheme.Navy, 280);
            AppendLine(sb, x, y - 8, x + (large ? 180 : 140), y - 8, AppTheme.Orange, 1.8m);
        }

        int infoX = hasLogo ? x + (large ? 170 : 130) : x;
        int infoY = hasLogo ? y - 6 : y - 24;
        string contact = string.Join(" | ", new[] { string.IsNullOrWhiteSpace(s.CompanyRut) ? "" : $"RUT: {s.CompanyRut}", s.CompanyAddress, s.CompanyPhone, s.CompanyEmail, s.CompanyWebsite }.Where(v => !string.IsNullOrWhiteSpace(v)));
        AppendTextPdf(sb, infoX, infoY, contact, large ? 8 : 7, false, AppTheme.Muted, large ? 350 : 310);
    }

    private void AppendFooter(StringBuilder sb, int pageNumber, OfferPdfSettings s)
    {
        AppendLine(sb, 50, 48, 545, 48, AppTheme.Border, 0.7m);
        AppendTextPdf(sb, 50, 31, s.CompanyName, 8, true, AppTheme.Muted, 230);
        AppendTextPdf(sb, 250, 31, string.Join(" | ", new[] { string.IsNullOrWhiteSpace(s.CompanyRut) ? "" : $"RUT: {s.CompanyRut}", s.CompanyPhone, s.CompanyEmail, s.CompanyWebsite }.Where(x => !string.IsNullOrWhiteSpace(x))), 7.5m, false, AppTheme.Muted, 220);
        AppendTextPdf(sb, 495, 31, $"Página {pageNumber} de __TOTAL_PAGES__", 7.5m, false, AppTheme.Muted, 50, alignRight: true);
    }

    private void AppendBudgetStatusPillPdf(StringBuilder sb, int x, int y, string statusText)
    {
        Color fill = statusText switch
        {
            "Aprobado" => AppTheme.SuccessSoft,
            "Rechazado" => AppTheme.ErrorSoft,
            "Enviado" => AppTheme.InfoSoft,
            "En revisión" => AppTheme.WarningSoft,
            _ => AppTheme.DisabledSurface
        };
        Color text = statusText switch
        {
            "Aprobado" => AppTheme.Green,
            "Rechazado" => AppTheme.Red,
            "Enviado" => AppTheme.Blue,
            "En revisión" => AppTheme.Orange,
            _ => AppTheme.Muted
        };
        AppendRect(sb, x, y - 10, 120, 28, fill, fill: true);
        AppendRect(sb, x, y - 10, 120, 28, text, fill: false, strokeWidth: 0.5m);
        AppendTextPdf(sb, x + 12, y, statusText, 9, true, text, 95);
    }

    private PdfEmbeddedImage? TryPrepareOfferLogo(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path)) return null;
            using var original = System.Drawing.Image.FromFile(path);
            int maxW = Math.Min(480, Math.Max(1, original.Width));
            int maxH = Math.Max(1, (int)Math.Round(original.Height * (maxW / (double)original.Width)));
            using var bitmap = new System.Drawing.Bitmap(maxW, maxH);
            using (var g = System.Drawing.Graphics.FromImage(bitmap))
            {
                g.Clear(Color.White);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(original, 0, 0, maxW, maxH);
            }
            using var ms = new MemoryStream();
            bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
            return new PdfEmbeddedImage { Data = ms.ToArray(), Width = bitmap.Width, Height = bitmap.Height };
        }
        catch (Exception ex)
        {
            AppLog.Warning("OfertaPDF", $"No se pudo preparar el logo '{path}'; la oferta se genera sin logo", ex);
            return null;
        }
    }

    private void WritePdf(string path, List<string> pageContents, PdfEmbeddedImage? logo)
    {
        var objects = new List<byte[]>();
        int AddObj(byte[] bytes) { objects.Add(bytes); return objects.Count; }
        int AddTextObj(string text) => AddObj(Encoding.GetEncoding("ISO-8859-1").GetBytes(text));

        int catalogId = AddObj(Array.Empty<byte>());
        int pagesId = AddObj(Array.Empty<byte>());
        int fontRegularId = AddTextObj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        int fontBoldId = AddTextObj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        int imageId = 0;
        if (logo != null && logo.Data.Length > 0)
            imageId = AddObj(BuildImageObject(logo));

        var pageIds = new List<int>();
        foreach (string content in pageContents)
        {
            byte[] contentBytes = Encoding.GetEncoding("ISO-8859-1").GetBytes(content);
            int contentId = AddObj(WrapPdfStream(contentBytes));
            string xObject = imageId > 0 ? $" /XObject << /Im1 {imageId} 0 R >>" : "";
            int pageId = AddTextObj($"<< /Type /Page /Parent {pagesId} 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 {fontRegularId} 0 R /F2 {fontBoldId} 0 R >>{xObject} >> /Contents {contentId} 0 R >>");
            pageIds.Add(pageId);
        }

        objects[catalogId - 1] = Encoding.ASCII.GetBytes($"<< /Type /Catalog /Pages {pagesId} 0 R >>");
        objects[pagesId - 1] = Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(" ", pageIds.Select(id => id + " 0 R"))}] /Count {pageIds.Count} >>");

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        byte[] header = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A, 0x25, 0xE2, 0xE3, 0xCF, 0xD3, 0x0A };
        fs.Write(header, 0, header.Length);
        var offsets = new List<long> { 0 };
        for (int i = 0; i < objects.Count; i++)
        {
            offsets.Add(fs.Position);
            byte[] objHeader = Encoding.ASCII.GetBytes($"{i + 1} 0 obj\n");
            fs.Write(objHeader, 0, objHeader.Length);
            fs.Write(objects[i], 0, objects[i].Length);
            byte[] objFooter = Encoding.ASCII.GetBytes("\nendobj\n");
            fs.Write(objFooter, 0, objFooter.Length);
        }

        long xref = fs.Position;
        using var writer = new StreamWriter(fs, Encoding.ASCII, 1024, leaveOpen: true);
        writer.Write($"xref\n0 {objects.Count + 1}\n");
        writer.Write("0000000000 65535 f \n");
        foreach (long off in offsets.Skip(1)) writer.Write($"{off:0000000000} 00000 n \n");
        writer.Write($"trailer\n<< /Size {objects.Count + 1} /Root {catalogId} 0 R >>\nstartxref\n{xref}\n%%EOF");
        writer.Flush();
    }

    private static byte[] BuildImageObject(PdfEmbeddedImage image)
    {
        string header = $"<< /Type /XObject /Subtype /Image /Width {image.Width} /Height {image.Height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {image.Data.Length} >>\nstream\n";
        byte[] h = Encoding.ASCII.GetBytes(header);
        byte[] f = Encoding.ASCII.GetBytes("\nendstream");
        var all = new byte[h.Length + image.Data.Length + f.Length];
        Buffer.BlockCopy(h, 0, all, 0, h.Length);
        Buffer.BlockCopy(image.Data, 0, all, h.Length, image.Data.Length);
        Buffer.BlockCopy(f, 0, all, h.Length + image.Data.Length, f.Length);
        return all;
    }

    private static byte[] WrapPdfStream(byte[] content)
    {
        string header = $"<< /Length {content.Length} >>\nstream\n";
        byte[] h = Encoding.ASCII.GetBytes(header);
        byte[] f = Encoding.ASCII.GetBytes("\nendstream");
        var all = new byte[h.Length + content.Length + f.Length];
        Buffer.BlockCopy(h, 0, all, 0, h.Length);
        Buffer.BlockCopy(content, 0, all, h.Length, content.Length);
        Buffer.BlockCopy(f, 0, all, h.Length + content.Length, f.Length);
        return all;
    }

    private void AppendTextPdf(StringBuilder sb, decimal x, decimal y, string text, decimal size, bool bold = false, Color? color = null, decimal maxWidth = 0, bool alignRight = false, bool alignCenter = false)
    {
        text = RemoveUnsupportedPdfChars(text ?? "");
        if (maxWidth > 0)
        {
            int maxChars = Math.Max(4, (int)(maxWidth / Math.Max(3.8m, size * 0.42m)));
            text = ShortLabel(text, maxChars);
        }
        decimal tx = x;
        if (alignRight) tx = x + Math.Max(0, maxWidth - ApproxTextWidth(text, size));
        if (alignCenter) tx = x + Math.Max(0, (maxWidth - ApproxTextWidth(text, size)) / 2m);
        Color c = color ?? Color.Black;
        sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} rg\n", c.R / 255m, c.G / 255m, c.B / 255m);
        sb.AppendFormat(CultureInfo.InvariantCulture, "BT /{0} {1:0.##} Tf 1 0 0 1 {2:0.##} {3:0.##} Tm ({4}) Tj ET\n", bold ? "F2" : "F1", size, tx, y, EscapePdf(text));
    }

    private static decimal ApproxTextWidth(string text, decimal size)
    {
        return (text ?? "").Length * size * 0.48m;
    }

    private void AppendRect(StringBuilder sb, decimal x, decimal y, decimal w, decimal h, Color color, bool fill, decimal strokeWidth = 1m)
    {
        sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} w\n", strokeWidth);
        if (fill)
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} rg\n", color.R / 255m, color.G / 255m, color.B / 255m);
        else
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} RG\n", color.R / 255m, color.G / 255m, color.B / 255m);
        sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.##} {1:0.##} {2:0.##} {3:0.##} re {4}\n", x, y, w, h, fill ? "f" : "S");
    }

    private void AppendLine(StringBuilder sb, decimal x1, decimal y1, decimal x2, decimal y2, Color color, decimal width)
    {
        sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0.###} w {1:0.###} {2:0.###} {3:0.###} RG {4:0.##} {5:0.##} m {6:0.##} {7:0.##} l S\n", width, color.R / 255m, color.G / 255m, color.B / 255m, x1, y1, x2, y2);
    }

    private void AppendImage(StringBuilder sb, decimal x, decimal y, decimal w, decimal h)
    {
        sb.AppendFormat(CultureInfo.InvariantCulture, "q {0:0.##} 0 0 {1:0.##} {2:0.##} {3:0.##} cm /Im1 Do Q\n", w, h, x, y);
    }

    private static List<string> SplitParagraphs(string text)
    {
        return (text ?? "")
            .Replace("\r\n", "\n")
            .Split('\n')
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
    }

    private static List<string> WrapText(string text, int maxChars)
    {
        maxChars = Math.Max(12, maxChars);
        var result = new List<string>();
        string[] words = Regex.Split(text ?? "", @"\s+").Where(w => !string.IsNullOrWhiteSpace(w)).ToArray();
        var line = new StringBuilder();
        foreach (string word in words)
        {
            if (line.Length == 0)
            {
                line.Append(word);
            }
            else if (line.Length + 1 + word.Length <= maxChars)
            {
                line.Append(' ').Append(word);
            }
            else
            {
                result.Add(line.ToString());
                line.Clear().Append(word);
            }
        }
        if (line.Length > 0) result.Add(line.ToString());
        if (result.Count == 0) result.Add("");
        return result;
    }
}

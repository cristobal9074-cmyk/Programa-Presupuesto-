using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private string DefaultPresentationLetterText()
    {
        return "Estimados señores:\r\n\r\n" +
               "Junto con saludar, presentamos nuestra oferta técnica y comercial para la ejecución de las instalaciones eléctricas del proyecto indicado. " +
               "La presente propuesta considera los antecedentes recibidos, planos, especificaciones técnicas y condiciones comerciales detalladas en este documento.\r\n\r\n" +
               "El alcance, exclusiones, condiciones de pago, duración del proyecto, marcas consideradas y listado de planos forman parte integral de esta oferta. " +
               "Cualquier modificación de proyecto, aumento o disminución de obra deberá ser formalizada mediante orden de cambio aprobada por las partes.";
    }

    private void EnsureDefaultPresentationLetterData()
    {
        EnsureDefaultOfferPdfData();
        offerPdfSettings.PresentationLetterTitle = AppTextValidator.NormalizeText(offerPdfSettings.PresentationLetterTitle, "CARTA DE PRESENTACIÓN", 120);
        if (string.IsNullOrWhiteSpace(offerPdfSettings.PresentationLetterText))
            offerPdfSettings.PresentationLetterText = DefaultPresentationLetterText();
    }

    private bool ShowPresentationLetterDialog()
    {
        try
        {
            EnsureDefaultPresentationLetterData();
            var working = CloneOfferPdfSettings(offerPdfSettings);

            using var form = new Form
            {
                Text = "Carta de presentación",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(920, 680),
                MinimumSize = new Size(820, 580),
                BackColor = Color.White,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false,
                MaximizeBox = true
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                BackColor = Color.White
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            form.Controls.Add(root);

            var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Top,
                Height = 30,
                Text = "Texto libre de presentación de oferta",
                Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                TextAlign = ContentAlignment.MiddleLeft
            });
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                Text = "Esta carta queda guardada dentro del proyecto y se imprime como primera hoja de contenido del PDF de oferta, antes del resumen económico, planos, alcances y condiciones.",
                Font = AppTheme.Fonts.Body(),
                ForeColor = AppTheme.Muted,
                TextAlign = ContentAlignment.MiddleLeft
            });
            root.Controls.Add(header, 0, 0);

            var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.White };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            var lblTitulo = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Título",
                Font = AppTheme.Fonts.Body(FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                TextAlign = ContentAlignment.MiddleLeft
            };
            var txtTitle = new MaterialTextBox
            {
                Dock = DockStyle.Fill,
                Text = working.PresentationLetterTitle,
                BorderStyle = BorderStyle.None,
                Font = AppTheme.Fonts.Body(),
                MaxLength = 120
            };
            var chkInclude = new CheckBox
            {
                Dock = DockStyle.Fill,
                Text = "Incluir en PDF",
                Checked = working.IncludePresentationLetter,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.Body(FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            top.Controls.Add(lblTitulo, 0, 0);
            top.Controls.Add(txtTitle, 1, 0);
            top.Controls.Add(chkInclude, 2, 0);
            root.Controls.Add(top, 0, 1);

            var txtBody = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = working.PresentationLetterText,
                Multiline = true,
                AcceptsReturn = true,
                AcceptsTab = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                Font = AppTheme.Fonts.Subtitle(),
                ForeColor = AppTheme.TextDark
            };
            root.Controls.Add(txtBody, 0, 2);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.White,
                Padding = AppTheme.Pad(0, 8, 0, 0)
            };
            var ok = ActionButton("Guardar", AppTheme.Navy, Color.White, 110);
            var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
            var restore = ActionButton("Texto base", Color.White, AppTheme.Navy, 120);
            var preview = ActionButton("Vista previa PDF", Color.White, AppTheme.Navy, 150);
            var docx = ActionButton("Exportar DOCX", AppTheme.Green, Color.White, 145);
            cancel.DialogResult = DialogResult.Cancel;
            restore.Click += (_, _) => txtBody.Text = DefaultPresentationLetterText();
            docx.Click += (_, _) =>
            {
                try
                {
                    ApplyLetterValues(toWorkingOnly: false);
                    ExportPresentationLetterDocxWithDialog();
                }
                catch (Exception ex)
                {
                    ReportHandledException(ex, "Exportar carta DOCX", showUser: true);
                }
            };

            preview.Click += (_, _) =>
            {
                try
                {
                    ApplyLetterValues(toWorkingOnly: true);
                    var previous = offerPdfSettings;
                    string previewPath = Path.Combine(Path.GetTempPath(), SafeFileName(ProjectTitle()) + "_VistaPreviaCartaOferta.pdf");
                    try
                    {
                        offerPdfSettings = CloneOfferPdfSettings(working);
                        ExportOfferPdf(previewPath);
                    }
                    finally
                    {
                        offerPdfSettings = previous;
                    }
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(previewPath) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    ReportHandledException(ex, "Vista previa carta de presentación", showUser: true);
                }
            };
            ok.Click += (_, _) =>
            {
                ApplyLetterValues(toWorkingOnly: false);
                form.DialogResult = DialogResult.OK;
                form.Close();
            };
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);
            footer.Controls.Add(preview);
            footer.Controls.Add(docx);
            footer.Controls.Add(restore);
            root.Controls.Add(footer, 0, 3);
            form.AcceptButton = ok;
            form.CancelButton = cancel;

            void ApplyLetterValues(bool toWorkingOnly)
            {
                working.PresentationLetterTitle = AppTextValidator.NormalizeText(txtTitle.Text, "CARTA DE PRESENTACIÓN", 120);
                working.PresentationLetterText = txtBody.Text.Trim();
                working.IncludePresentationLetter = chkInclude.Checked;

                if (!toWorkingOnly)
                {
                    offerPdfSettings = CloneOfferPdfSettings(working);
                    EnsureDefaultPresentationLetterData();
                    MarkProjectDirty("project_info");
                    status.Text = "Carta de presentación actualizada.";
                }
            }

            return form.ShowDialog(this) == DialogResult.OK;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Carta de presentación", showUser: true);
            return false;
        }
    }

    private void ExportClosedXmlCartaPresentacion(XLWorkbook wb)
    {
        EnsureDefaultPresentationLetterData();
        var ws = wb.Worksheets.Add("CartaPresentacion");
        PrepareClosedXmlSheet(ws);
        AddSheetTitle(ws, "CARTA DE PRESENTACIÓN", 8);

        int r = 3;
        WriteInfoPair(ws, r++, "Incluir en PDF", offerPdfSettings.IncludePresentationLetter ? "Sí" : "No");
        WriteInfoPair(ws, r++, "Título", offerPdfSettings.PresentationLetterTitle);
        WriteInfoPair(ws, r++, "Proyecto", ProjectTitle());
        WriteInfoPair(ws, r++, "Cliente", currentClientName);
        WriteInfoPair(ws, r++, "Fecha", offerPdfSettings.OfferDate == default ? DateTime.Today : offerPdfSettings.OfferDate);

        ws.Cell(9, 1).Value = "Texto editable";
        ws.Cell(9, 1).Style.Font.Bold = true;
        ws.Cell(9, 1).Style.Font.FontColor = XLColor.FromColor(AppTheme.Navy);
        ws.Range(10, 1, 22, 8).Merge();
        ws.Cell(10, 1).Value = offerPdfSettings.PresentationLetterText;
        ws.Cell(10, 1).Style.Alignment.WrapText = true;
        ws.Cell(10, 1).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        ws.Cell(10, 1).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Cell(10, 1).Style.Fill.BackgroundColor = XLColor.FromColor(Color.FromArgb(250, 251, 253));

        ws.Range(3, 1, 7, 2).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Range(3, 1, 7, 2).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        ws.Range(3, 1, 7, 1).Style.Fill.BackgroundColor = XLColor.FromColor(Color.FromArgb(240, 244, 249));
        ws.Range(3, 1, 7, 1).Style.Font.Bold = true;

        ws.Column(1).Width = 24;
        ws.Column(2).Width = 42;
        for (int c = 3; c <= 8; c++) ws.Column(c).Width = 16;
        for (int row = 10; row <= 22; row++) ws.Row(row).Height = 24;
    }

    private async void ExportPresentationLetterDocxWithDialog()
    {
        EnsureDefaultPresentationLetterData();
        using var dialog = new SaveFileDialog
        {
            Title = "Exportar carta de presentación editable",
            Filter = "Documento Word (*.docx)|*.docx",
            FileName = SafeFileName(ProjectTitle()) + "_CartaPresentacion.docx",
            OverwritePrompt = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var exportContext = BuildExportContext();
        using (BeginBusyOperation("Exportando carta DOCX..."))
        {
            await RunBackgroundAsync("Exportar carta DOCX", () => services.WordLetterExporter.Export(exportContext, dialog.FileName), showProgressDialog: true);
        }
        status.Text = $"Carta DOCX exportada: {Path.GetFileName(dialog.FileName)}";
        MessageBox.Show("Carta DOCX exportada correctamente.", "Exportar Word", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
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
    private sealed class PdfEmbeddedImage
    {
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public int Width { get; set; }
        public int Height { get; set; }
    }

    private OfferPdfSettings CloneOfferPdfSettings(OfferPdfSettings source)
    {
        try
        {
            var json = JsonSerializer.Serialize(source ?? new OfferPdfSettings(), ProjectJsonOptions());
            return JsonSerializer.Deserialize<OfferPdfSettings>(json, ProjectJsonOptions()) ?? new OfferPdfSettings();
        }
        catch
        {
            return new OfferPdfSettings();
        }
    }

    private void EnsureDefaultOfferPdfData()
    {
        offerPdfSettings ??= new OfferPdfSettings();

        if (string.IsNullOrWhiteSpace(offerPdfSettings.OfferNumber))
        {
            string candidate = Path.GetFileNameWithoutExtension(currentProjectPath);
            offerPdfSettings.OfferNumber = string.IsNullOrWhiteSpace(candidate) ? DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) : candidate;
        }

        if (offerPdfSettings.OfferDate == default)
            offerPdfSettings.OfferDate = DateTime.Today;

        if (offerPdfSettings.ValidityDays <= 0)
            offerPdfSettings.ValidityDays = 30;

        if (offerPdfSettings.Productos == null)
            offerPdfSettings.Productos = new List<OfferProductSpecificationRow>();

        if (offerPdfSettings.Productos.Count == 0)
        {
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Tableros eléctricos", Marca = "BETEL, EMBU", Especificacion = "Equivalente técnico previa aprobación" });
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Equipamiento tableros", Marca = "Schneider Electric, Legrand", Especificacion = "Equivalente técnico previa aprobación" });
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Artefactos", Marca = "Living Light", Especificacion = "O equivalente técnico" });
            offerPdfSettings.Productos.Add(new OfferProductSpecificationRow { Categoria = "Generadores eléctricos", Marca = "ELECTROPOWER", Especificacion = "O equivalente técnico" });
        }

        if (offerPdfSettings.Planos == null)
            offerPdfSettings.Planos = new List<OfferPlanReferenceRow>();

        if (string.IsNullOrWhiteSpace(offerPdfSettings.PresentationLetterTitle))
            offerPdfSettings.PresentationLetterTitle = "CARTA DE PRESENTACIÓN";

        if (string.IsNullOrWhiteSpace(offerPdfSettings.PresentationLetterText))
            offerPdfSettings.PresentationLetterText = DefaultPresentationLetterText();
    }

    private bool ShowOfferPdfSettingsDialog(bool exportAfterSave)
    {
        try
        {
            EnsureDefaultOfferPdfData();
            var working = CloneOfferPdfSettings(offerPdfSettings);
            ApplyUserLetterheadTo(working);

            using var form = new Form
            {
                Text = "PDF de oferta - datos editables",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(1080, 760),
                MinimumSize = new Size(980, 680),
                BackColor = Color.White,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimizeBox = false,
                MaximizeBox = true
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 3,
                ColumnCount = 1,
                BackColor = Color.White,
                Padding = AppTheme.Pad(AppTheme.SpaceMD)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            form.Controls.Add(root);

            var headerPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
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
                    BackColor = Color.White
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
            var logoPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White };
            logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            var btnLogo = ActionButton("Buscar...", Color.White, AppTheme.Navy, 96);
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
                BackColor = Color.White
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
                RowCount = 2,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                BackColor = Color.White
            };
            textLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            textLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            textLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            tabTextos.Controls.Add(textLayout);
            tabs.TabPages.Add(tabTextos);

            Panel TextBoxCard(string label, TextBox box)
            {
                var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(6, 28, 6, 6) };
                panel.Paint += (_, e) => DrawBorder(panel, e.Graphics);
                var lbl = new Label { Text = label, AutoSize = true, Location = new Point(10, 7), ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold), BackColor = Color.White };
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

            var tabProductos = new TabPage("Productos y marcas");
            var gridProducts = MakeGrid();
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
            var gridPlans = MakeGrid();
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
            tabPlanos.Controls.Add(gridPlans);
            tabs.TabPages.Add(tabPlanos);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.White,
                Padding = AppTheme.Pad(0, 8, 0, 0)
            };
            var ok = ActionButton("Guardar", AppTheme.Navy, Color.White, 110);
            var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
            var preview = ActionButton("Vista previa PDF", Color.White, AppTheme.Navy, 150);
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
                    var previous = offerPdfSettings;
                    string previewPath = Path.Combine(Path.GetTempPath(), SafeFileName(ProjectTitle()) + "_VistaPreviaOferta.pdf");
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
                    ReportHandledException(ex, "Vista previa PDF oferta", showUser: true);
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
                working.ManualNetAmountUf = ParseDecimal(txtManualAmount.Text);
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
                _prefs.LetterheadCompanyName = working.CompanyName;
                _prefs.LetterheadRut = working.CompanyRut;
                _prefs.LetterheadAddress = working.CompanyAddress;
                _prefs.LetterheadPhone = working.CompanyPhone;
                _prefs.LetterheadEmail = working.CompanyEmail;
                _prefs.LetterheadWebsite = working.CompanyWebsite;
                _prefs.LetterheadLogoPath = working.LogoPath;
                if (!toWorkingOnly)
                    UserPreferencesStore.Save(_prefs);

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
                    offerPdfSettings = CloneOfferPdfSettings(working);
                    EnsureDefaultOfferPdfData();
                    MarkProjectDirty("project_info");
                }
            }

            bool accepted = form.ShowDialog(this) == DialogResult.OK;
            if (accepted)
                status.Text = "Datos de oferta PDF actualizados.";
            return accepted;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Editar oferta PDF", showUser: true);
            return false;
        }
    }

    private decimal OfferNetAmountUf()
    {
        EnsureDefaultOfferPdfData();
        var cost = GetCostBreakdown();
        if (offerPdfSettings.UseManualNetAmountUf && offerPdfSettings.ManualNetAmountUf > 0)
            return offerPdfSettings.ManualNetAmountUf;
        return cost.Venta;
    }

    private void ExportOfferPdf(string path)
    {
        ExportProjectToPdf(path);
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
            AppendText(sb, x, y, s.CompanyName, large ? 15 : 11, true, AppTheme.Navy, 280);
            AppendLine(sb, x, y - 8, x + (large ? 180 : 140), y - 8, AppTheme.Orange, 1.8m);
        }

        int infoX = hasLogo ? x + (large ? 170 : 130) : x;
        int infoY = hasLogo ? y - 6 : y - 24;
        string contact = string.Join(" | ", new[] { string.IsNullOrWhiteSpace(s.CompanyRut) ? "" : $"RUT: {s.CompanyRut}", s.CompanyAddress, s.CompanyPhone, s.CompanyEmail, s.CompanyWebsite }.Where(v => !string.IsNullOrWhiteSpace(v)));
        AppendText(sb, infoX, infoY, contact, large ? 8 : 7, false, AppTheme.Muted, large ? 350 : 310);
    }

    private void AppendFooter(StringBuilder sb, int pageNumber, OfferPdfSettings s)
    {
        AppendLine(sb, 50, 48, 545, 48, AppTheme.Border, 0.7m);
        AppendText(sb, 50, 31, s.CompanyName, 8, true, AppTheme.Muted, 230);
        AppendText(sb, 250, 31, string.Join(" | ", new[] { string.IsNullOrWhiteSpace(s.CompanyRut) ? "" : $"RUT: {s.CompanyRut}", s.CompanyPhone, s.CompanyEmail, s.CompanyWebsite }.Where(x => !string.IsNullOrWhiteSpace(x))), 7.5m, false, AppTheme.Muted, 220);
        AppendText(sb, 495, 31, $"Página {pageNumber} de __TOTAL_PAGES__", 7.5m, false, AppTheme.Muted, 50, alignRight: true);
    }

    private void AppendBudgetStatusPillPdf(StringBuilder sb, int x, int y, string statusText)
    {
        Color fill = statusText switch
        {
            "Aprobado" => Color.FromArgb(226, 247, 235),
            "Rechazado" => Color.FromArgb(255, 235, 235),
            "Enviado" => Color.FromArgb(229, 241, 255),
            "En revisión" => Color.FromArgb(255, 247, 225),
            _ => Color.FromArgb(241, 245, 249)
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
        AppendText(sb, x + 12, y, statusText, 9, true, text, 95);
    }

    private PdfEmbeddedImage? TryPrepareOfferLogo(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            using var original = Image.FromFile(path);
            int maxW = Math.Min(480, Math.Max(1, original.Width));
            int maxH = Math.Max(1, (int)Math.Round(original.Height * (maxW / (double)original.Width)));
            using var bitmap = new Bitmap(maxW, maxH);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.White);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(original, 0, 0, maxW, maxH);
            }
            using var ms = new MemoryStream();
            bitmap.Save(ms, ImageFormat.Jpeg);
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

    private byte[] BuildImageObject(PdfEmbeddedImage image)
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

    private byte[] WrapPdfStream(byte[] content)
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

    private void AppendText(StringBuilder sb, decimal x, decimal y, string text, decimal size, bool bold = false, Color? color = null, decimal maxWidth = 0, bool alignRight = false, bool alignCenter = false)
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

    private decimal ApproxTextWidth(string text, decimal size)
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

    private List<string> SplitParagraphs(string text)
    {
        return (text ?? "")
            .Replace("\r\n", "\n")
            .Split('\n')
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
    }

    private List<string> WrapText(string text, int maxChars)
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

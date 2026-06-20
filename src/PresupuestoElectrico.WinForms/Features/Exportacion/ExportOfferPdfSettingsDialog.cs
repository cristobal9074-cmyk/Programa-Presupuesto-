using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ExportOfferPdfSettingsDialog : Form
{
    private readonly ExportOrchestratorDeps _deps;
    private readonly Action<string>? _exportOfferPdf;
    private OfferPdfSettings _working = null!;

    private TextBox? txtCompany, txtRut, txtAddress, txtPhone, txtEmail, txtWeb, txtLogo;
    private TextBox? txtOfferTitle, txtOfferNumber, txtRevisionTag;
    private TextBox? txtRecipient, txtRecipientCompany, txtReference;
    private TextBox? txtDuration, txtManualAmount;
    private TextBox? txtSignatureName, txtSignatureRut, txtSignatureRole, txtSignatureRegistroSec, txtSignaturePhone, txtSignatureEmail, txtSignatureImage;
    private TextBox? txtScope, txtExclusions, txtConditions, txtObservations;
    private TextBox? txtLetterTitle, txtLetterText;
    private DateTimePicker? dtOfferDate;
    private NumericUpDown? numValidity;
    private CheckBox? chkIva, chkManual, chkLetterInclude;
    private DataGridView? gridProducts, gridPlans;

    public ExportOfferPdfSettingsDialog(ExportOrchestratorDeps deps, Action<string>? exportOfferPdf = null)
    {
        _deps = deps;
        _exportOfferPdf = exportOfferPdf;

        Text = "PDF de oferta - datos editables";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1080, 760);
        MinimumSize = new Size(980, 680);
        BackColor = AppTheme.Panel;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        MaximizeBox = true;

        BuildControls();
    }

    private void BuildControls()
    {
        _deps.EnsureDefaultOfferPdfData();
        _working = _deps.CloneOfferPdfSettings(_deps.GetOfferPdfSettings());
        _deps.ApplyUserLetterheadTo(_working);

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
        Controls.Add(root);

        var headerPanel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel };
        headerPanel.Controls.Add(new Label { Dock = DockStyle.Top, Height = 28, Text = "Todo lo que se edite aquí queda guardado en el proyecto: portada, monto, duración, condiciones, productos/marcas y listado de planos.", Font = AppTheme.Fonts.Body(), ForeColor = AppTheme.Muted, TextAlign = ContentAlignment.MiddleLeft });
        headerPanel.Controls.Add(new Label { Dock = DockStyle.Top, Height = 34, Text = "PDF de oferta con portada profesional", Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold), ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft });
        root.Controls.Add(headerPanel, 0, 0);

        var tabs = new TabControl { Dock = DockStyle.Fill, Font = AppTheme.Fonts.Body(), Padding = new Point(12, 5) };
        root.Controls.Add(tabs, 0, 1);

        BuildTabPortada(tabs);
        BuildTabComercial(tabs);
        BuildTabCarta(tabs);
        BuildTabTextos(tabs);
        BuildTabProductos(tabs);
        BuildTabPlanos(tabs);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(0, 8, 0, 0) };
        var ok = _deps.CreateActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var cancel = _deps.CreateActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        var preview = _deps.CreateActionButton("Vista previa PDF", AppTheme.Panel, AppTheme.Navy, 150);
        cancel.DialogResult = DialogResult.Cancel;

        ok.Click += (_, _) =>
        {
            ApplyValues();
            DialogResult = DialogResult.OK;
            Close();
        };

        preview.Click += (_, _) =>
        {
            if (_exportOfferPdf == null) return;
            try
            {
                ApplyValues(toWorkingOnly: true);
                var previous = _deps.GetOfferPdfSettings();
                string previewPath = Path.Combine(Path.GetTempPath(), _deps.SafeFileName(_deps.GetProjectTitle()) + "_VistaPreviaOferta.pdf");
                try
                {
                    _deps.SetOfferPdfSettings(_deps.CloneOfferPdfSettings(_working));
                    _exportOfferPdf(previewPath);
                }
                finally
                {
                    _deps.SetOfferPdfSettings(previous);
                }
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(previewPath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudo generar vista previa: {ex.Message}", "Vista previa PDF oferta", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        footer.Controls.Add(ok);
        footer.Controls.Add(cancel);
        footer.Controls.Add(preview);
        root.Controls.Add(footer, 0, 2);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void BuildTabPortada(TabControl tabs)
    {
        var tab = new TabPage("Portada");
        var table = MakeTable(15);
        tab.Controls.Add(table);
        tabs.TabPages.Add(tab);

        txtCompany = Txt(_working.CompanyName, 120);
        txtRut = Txt(_working.CompanyRut, 30);
        txtAddress = Txt(_working.CompanyAddress, 160);
        txtPhone = Txt(_working.CompanyPhone, 80);
        txtEmail = Txt(_working.CompanyEmail, 100);
        txtWeb = Txt(_working.CompanyWebsite, 100);
        txtLogo = Txt(_working.LogoPath, 260);

        var logoPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = AppTheme.Panel };
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        var btnLogo = _deps.CreateActionButton("Buscar...", AppTheme.Panel, AppTheme.Navy, 96);
        btnLogo.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Title = "Seleccionar logo", Filter = "Imagen (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos (*.*)|*.*", Multiselect = false };
            if (dlg.ShowDialog(this) == DialogResult.OK) txtLogo.Text = dlg.FileName;
        };
        logoPanel.Controls.Add(txtLogo, 0, 0);
        logoPanel.Controls.Add(btnLogo, 1, 0);

        txtOfferTitle = Txt(_working.OfferTitle, 120);
        txtOfferNumber = Txt(_working.OfferNumber, 80);
        txtRevisionTag = Txt(_working.RevisionTag, 20);
        dtOfferDate = new DateTimePicker { Dock = DockStyle.Fill, Value = _working.OfferDate == default ? DateTime.Today : _working.OfferDate, Format = DateTimePickerFormat.Long };
        txtRecipient = Txt(_working.RecipientName, 100);
        txtRecipientCompany = Txt(_working.RecipientCompany, 120);
        txtReference = Txt(_working.Reference, 140);

        AddRow(table, 0, "Empresa", txtCompany);
        AddRow(table, 1, "RUT", txtRut);
        AddRow(table, 2, "Dirección", txtAddress);
        AddRow(table, 3, "Teléfono", txtPhone);
        AddRow(table, 4, "Correo", txtEmail);
        AddRow(table, 5, "Web", txtWeb);
        AddRow(table, 6, "Logo", logoPanel);
        AddRow(table, 7, "Título oferta", txtOfferTitle);
        AddRow(table, 8, "N° oferta", txtOfferNumber);
        AddRow(table, 9, "Revisión", txtRevisionTag);
        AddRow(table, 10, "Fecha", dtOfferDate);
        AddRow(table, 11, "Destinatario", txtRecipient);
        AddRow(table, 12, "Empresa cliente", txtRecipientCompany);
        AddRow(table, 13, "Referencia", txtReference);
    }

    private void BuildTabComercial(TabControl tabs)
    {
        var tab = new TabPage("Comercial");
        var table = MakeTable(12);
        tab.Controls.Add(table);
        tabs.TabPages.Add(tab);

        txtDuration = Txt(_working.ProjectDuration, 80);
        numValidity = new NumericUpDown { Dock = DockStyle.Left, Width = 120, Minimum = 1, Maximum = 365, Value = Math.Max(1, Math.Min(365, _working.ValidityDays)) };
        chkIva = new CheckBox { Dock = DockStyle.Fill, Text = "Indicar que se debe agregar 19% IVA cuando corresponda", Checked = _working.IncludeIvaNote, ForeColor = AppTheme.TextDark };
        chkManual = new CheckBox { Dock = DockStyle.Fill, Text = "Usar monto manual en vez del total calculado", Checked = _working.UseManualNetAmountUf, ForeColor = AppTheme.TextDark };
        txtManualAmount = Txt(_working.ManualNetAmountUf > 0 ? _working.ManualNetAmountUf.ToString("N3") : "", 30);
        txtSignatureName = Txt(_working.SignatureName, 100);
        txtSignatureRut = Txt(_working.SignatureRut, 30);
        txtSignatureRole = Txt(_working.SignatureRole, 80);
        txtSignatureRegistroSec = Txt(_working.SignatureRegistroSec, 60);
        txtSignaturePhone = Txt(_working.SignaturePhone, 60);
        txtSignatureEmail = Txt(_working.SignatureEmail, 100);

        var sigImgRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent };
        sigImgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sigImgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        sigImgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        txtSignatureImage = Txt(_working.SignatureImagePath, 260);
        var btnSigBrowse = _deps.CreateActionButton("Buscar", AppTheme.Muted, AppTheme.OnPrimary, 76);
        var btnSigClear = _deps.CreateActionButton("Quitar", AppTheme.Muted, AppTheme.OnPrimary, 60);
        btnSigBrowse.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Title = "Imagen de firma PNG/JPG", Filter = "Imágenes (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos|*.*" };
            if (ofd.ShowDialog(this) == DialogResult.OK) txtSignatureImage!.Text = ofd.FileName;
        };
        btnSigClear.Click += (_, _) => txtSignatureImage!.Text = "";
        sigImgRow.Controls.Add(txtSignatureImage, 0, 0);
        sigImgRow.Controls.Add(btnSigBrowse, 1, 0);
        sigImgRow.Controls.Add(btnSigClear, 2, 0);

        AddRow(table, 0, "Duración proyecto", txtDuration);
        AddRow(table, 1, "Validez oferta", numValidity);
        AddRow(table, 2, "IVA", chkIva);
        AddRow(table, 3, "Monto", chkManual);
        AddRow(table, 4, "Monto manual UF", txtManualAmount);
        AddRow(table, 5, "Firma nombre", txtSignatureName);
        AddRow(table, 6, "Firma RUT", txtSignatureRut);
        AddRow(table, 7, "Firma cargo", txtSignatureRole);
        AddRow(table, 8, "N° Registro SEC", txtSignatureRegistroSec);
        AddRow(table, 9, "Firma teléfono", txtSignaturePhone);
        AddRow(table, 10, "Firma correo", txtSignatureEmail);
        AddRow(table, 11, "Imagen firma", sigImgRow);
    }

    private void BuildTabCarta(TabControl tabs)
    {
        var tab = new TabPage("Carta presentación");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        chkLetterInclude = new CheckBox { Dock = DockStyle.Fill, Text = "Incluir esta carta como primera hoja de contenido del PDF de oferta", Checked = _working.IncludePresentationLetter, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark };
        txtLetterTitle = Txt(_working.PresentationLetterTitle, 120);
        txtLetterText = Multi(_working.PresentationLetterText);

        layout.Controls.Add(chkLetterInclude, 0, 0);
        layout.Controls.Add(txtLetterTitle, 0, 1);
        layout.Controls.Add(TextBoxCard("Texto libre de presentación, alcance de oferta, exclusiones y condiciones de pago", txtLetterText), 0, 2);
        tab.Controls.Add(layout);
        tabs.TabPages.Add(tab);
    }

    private void BuildTabTextos(TabControl tabs)
    {
        var tab = new TabPage("Alcances / condiciones");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        tab.Controls.Add(layout);
        tabs.TabPages.Add(tab);

        txtScope = Multi(_working.ScopeText);
        txtExclusions = Multi(_working.ExclusionsText);
        txtConditions = Multi(_working.CommercialConditionsText);
        txtObservations = Multi(_working.ObservationsText);

        layout.Controls.Add(TextBoxCard("Alcances incluidos", txtScope), 0, 0);
        layout.Controls.Add(TextBoxCard("Exclusiones", txtExclusions), 1, 0);
        layout.Controls.Add(TextBoxCard("Condiciones comerciales", txtConditions), 0, 1);
        layout.Controls.Add(TextBoxCard("Observaciones / notas técnicas", txtObservations), 1, 1);

        var antBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = AppTheme.Pad(0, 0, 0, 6), BackColor = AppTheme.Panel };
        var btnFromAnt = _deps.CreateActionButton("Completar exclusiones desde antecedentes", AppTheme.Panel, AppTheme.Navy, 280);
        btnFromAnt.Click += (_, _) =>
        {
            string draft = new AntecedentesTecnicosService().BuildExclusionsDraft(_deps.ProjectSession.ProjectInfo.AntecedentesTecnicos);
            if (string.IsNullOrWhiteSpace(draft)) { AppToast.ShowInfo("No hay exclusiones marcadas en antecedentes técnicos."); return; }
            if (string.IsNullOrWhiteSpace(txtExclusions!.Text.Trim())) txtExclusions.Text = draft;
            else txtExclusions.Text = txtExclusions.Text.TrimEnd() + Environment.NewLine + draft;
        };
        antBar.Controls.Add(btnFromAnt);
        layout.Controls.Add(antBar, 0, 2);
        layout.SetColumnSpan(antBar, 2);
    }

    private void BuildTabProductos(TabControl tabs)
    {
        var tab = new TabPage("Productos y marcas");
        gridProducts = _deps.CreateGrid();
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
        foreach (var row in _working.Productos)
            gridProducts.Rows.Add(row.Categoria, row.Marca, row.Especificacion);
        tab.Controls.Add(gridProducts);
        tabs.TabPages.Add(tab);
    }

    private void BuildTabPlanos(TabControl tabs)
    {
        var tab = new TabPage("Listado de planos");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        gridPlans = _deps.CreateGrid();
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
        foreach (var row in _working.Planos)
            gridPlans.Rows.Add(row.Revision, row.Codigo, row.Descripcion, row.Disciplina);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = AppTheme.Pad(8, 6, 8, 0), BackColor = AppTheme.Panel };
        var btnImport = _deps.CreateActionButton("Importar planos vigentes desde antecedentes", AppTheme.Panel, AppTheme.Navy, 290);
        btnImport.Click += (_, _) =>
        {
            var svc = new AntecedentesTecnicosService();
            foreach (var plano in svc.GetPlanosVigentesParaOferta(_deps.ProjectSession.ProjectInfo.AntecedentesTecnicos))
            {
                bool exists = false;
                foreach (DataGridViewRow existing in gridPlans!.Rows)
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
                if (!exists) gridPlans.Rows.Add(plano.Revision, plano.Codigo, plano.Descripcion, plano.Disciplina);
            }
        };
        bar.Controls.Add(btnImport);
        layout.Controls.Add(bar, 0, 0);
        layout.Controls.Add(gridPlans, 0, 1);
        tab.Controls.Add(layout);
        tabs.TabPages.Add(tab);
    }

    private void ApplyValues(bool toWorkingOnly = false)
    {
        _working.CompanyName = AppTextValidator.NormalizeText(txtCompany!.Text, "", 120);
        _working.CompanyRut = AppTextValidator.NormalizeText(txtRut!.Text, "", 30);
        _working.CompanyAddress = AppTextValidator.NormalizeText(txtAddress!.Text, "", 160);
        _working.CompanyPhone = AppTextValidator.NormalizeText(txtPhone!.Text, "", 80);
        _working.CompanyEmail = AppTextValidator.NormalizeText(txtEmail!.Text, "", 100);
        _working.CompanyWebsite = AppTextValidator.NormalizeText(txtWeb!.Text, "", 100);
        _working.LogoPath = txtLogo!.Text.Trim();
        _working.OfferTitle = AppTextValidator.NormalizeText(txtOfferTitle!.Text, "PRESUPUESTO INSTALACIONES ELÉCTRICAS", 120);
        _working.OfferNumber = AppTextValidator.NormalizeText(txtOfferNumber!.Text, AppClock.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), 80);
        _working.RevisionTag = AppTextValidator.NormalizeText(txtRevisionTag!.Text, "Rev 0", 20);
        _working.OfferDate = dtOfferDate!.Value.Date;
        _working.RecipientName = AppTextValidator.NormalizeText(txtRecipient!.Text, "Sr.", 100);
        _working.RecipientCompany = AppTextValidator.NormalizeText(txtRecipientCompany!.Text, "", 120);
        _working.Reference = AppTextValidator.NormalizeText(txtReference!.Text, "Presupuesto Instalaciones Eléctricas", 140);
        _working.ProjectDuration = AppTextValidator.NormalizeText(txtDuration!.Text, "", 80);
        _working.ValidityDays = (int)numValidity!.Value;
        _working.IncludeIvaNote = chkIva!.Checked;
        _working.UseManualNetAmountUf = chkManual!.Checked;
        _working.ManualNetAmountUf = _deps.ParseDecimal(txtManualAmount!.Text);
        _working.SignatureName = AppTextValidator.NormalizeText(txtSignatureName!.Text, "", 100);
        _working.SignatureRut = AppTextValidator.NormalizeText(txtSignatureRut!.Text, "", 30);
        _working.SignatureRole = AppTextValidator.NormalizeText(txtSignatureRole!.Text, "", 80);
        _working.SignatureRegistroSec = AppTextValidator.NormalizeText(txtSignatureRegistroSec!.Text, "", 60);
        _working.SignaturePhone = AppTextValidator.NormalizeText(txtSignaturePhone!.Text, "", 60);
        _working.SignatureEmail = AppTextValidator.NormalizeText(txtSignatureEmail!.Text, "", 100);
        _working.SignatureImagePath = txtSignatureImage!.Text.Trim();
        _working.ScopeText = txtScope!.Text.Trim();
        _working.ExclusionsText = txtExclusions!.Text.Trim();
        _working.CommercialConditionsText = txtConditions!.Text.Trim();
        _working.ObservationsText = txtObservations!.Text.Trim();
        _working.IncludePresentationLetter = chkLetterInclude!.Checked;
        _working.PresentationLetterTitle = AppTextValidator.NormalizeText(txtLetterTitle!.Text, "CARTA DE PRESENTACIÓN", 120);
        _working.PresentationLetterText = txtLetterText!.Text.Trim();

        var prefs = UserPreferencesStore.Load();
        prefs.LetterheadCompanyName = _working.CompanyName;
        prefs.LetterheadRut = _working.CompanyRut;
        prefs.LetterheadAddress = _working.CompanyAddress;
        prefs.LetterheadPhone = _working.CompanyPhone;
        prefs.LetterheadEmail = _working.CompanyEmail;
        prefs.LetterheadWebsite = _working.CompanyWebsite;
        prefs.LetterheadLogoPath = _working.LogoPath;
        if (!toWorkingOnly)
            UserPreferencesStore.Save(prefs);

        _working.Productos = new List<OfferProductSpecificationRow>();
        foreach (DataGridViewRow row in gridProducts!.Rows)
        {
            if (row.IsNewRow) continue;
            string categoria = Convert.ToString(row.Cells[0].Value)?.Trim() ?? "";
            string marca = Convert.ToString(row.Cells[1].Value)?.Trim() ?? "";
            string especificacion = Convert.ToString(row.Cells[2].Value)?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(categoria + marca + especificacion)) continue;
            _working.Productos.Add(new OfferProductSpecificationRow { Categoria = categoria, Marca = marca, Especificacion = especificacion });
        }

        _working.Planos = new List<OfferPlanReferenceRow>();
        foreach (DataGridViewRow row in gridPlans!.Rows)
        {
            if (row.IsNewRow) continue;
            string revision = Convert.ToString(row.Cells[0].Value)?.Trim() ?? "";
            string codigo = Convert.ToString(row.Cells[1].Value)?.Trim() ?? "";
            string descripcion = Convert.ToString(row.Cells[2].Value)?.Trim() ?? "";
            string disciplina = Convert.ToString(row.Cells[3].Value)?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(revision + codigo + descripcion + disciplina)) continue;
            _working.Planos.Add(new OfferPlanReferenceRow { Revision = revision, Codigo = codigo, Descripcion = descripcion, Disciplina = string.IsNullOrWhiteSpace(disciplina) ? "Electricidad" : disciplina });
        }

        if (!toWorkingOnly)
        {
            _deps.SetOfferPdfSettings(_deps.CloneOfferPdfSettings(_working));
            _deps.EnsureDefaultOfferPdfData();
            _deps.MarkProjectDirty();
        }
    }

    private static TextBox Txt(string? value, int maxLength = 500) => new MaterialTextBox
    {
        Dock = DockStyle.Fill,
        Text = value ?? "",
        BorderStyle = BorderStyle.None,
        MaxLength = maxLength,
        Font = AppTheme.Fonts.Body()
    };

    private static TextBox Multi(string? value) => new TextBox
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

    private static Label Lbl(string text) => new Label
    {
        Dock = DockStyle.Fill,
        Text = text,
        TextAlign = ContentAlignment.MiddleLeft,
        ForeColor = AppTheme.TextDark,
        Font = AppTheme.Fonts.Body(FontStyle.Bold)
    };

    private static TableLayoutPanel MakeTable(int rows)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = rows, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        return t;
    }

    private static void AddRow(TableLayoutPanel table, int row, string label, Control control)
    {
        table.Controls.Add(Lbl(label), 0, row);
        table.Controls.Add(control, 1, row);
    }

    private static Panel TextBoxCard(string label, TextBox box)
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
}

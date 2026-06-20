using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class PreferenciasWorkspacePage
{
    private void ShowLetterheadDialog()
    {
        var prefs = Prefs;
        var owner = _deps.Host.OwnerForm;

        using var dlg = new Form
        {
            Text = "Membrete configurable",
            StartPosition = FormStartPosition.CenterParent,
            Size = AppTheme.Scale(new Size(700, 640)),
            MinimumSize = AppTheme.Scale(new Size(640, 580)),
            BackColor = AppTheme.Panel,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        dlg.Controls.Add(root);

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = "Membrete para documentos comerciales",
            Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var subtitle = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 20,
            Text = "Datos globales guardados en preferencias; se aplican a PDF y Excel de cualquier proyecto.",
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var header = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel };
        header.Controls.Add(subtitle);
        header.Controls.Add(title);
        root.Controls.Add(header, 0, 0);

        TextBox Txt(string value, int maxLength = 180) => new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            Text = value ?? "",
            MaxLength = maxLength,
            BorderStyle = BorderStyle.None,
            Font = AppTheme.Fonts.Body(),
        };

        var txtCompany = Txt(prefs.LetterheadCompanyName, 140);
        var txtRut = Txt(prefs.LetterheadRut, 30);
        var txtAddress = Txt(prefs.LetterheadAddress, 180);
        var txtPhone = Txt(prefs.LetterheadPhone, 80);
        var txtEmail = Txt(prefs.LetterheadEmail, 110);
        var txtWebsite = Txt(prefs.LetterheadWebsite, 110);
        var txtLogo = Txt(prefs.LetterheadLogoPath, 260);

        var logoPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = AppTheme.Panel };
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        logoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        var btnBrowse = MakeDialogBtn("Buscar", 82);
        var btnClear = MakeDialogBtn("Quitar", 64);
        btnBrowse.Click += (_, _) =>
        {
            using var open = new OpenFileDialog
            {
                Title = "Seleccionar logo de membrete",
                Filter = "Logo JPG/PNG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos (*.*)|*.*",
                Multiselect = false,
            };
            if (open.ShowDialog(dlg) == DialogResult.OK)
                txtLogo.Text = open.FileName;
        };
        btnClear.Click += (_, _) => txtLogo.Text = "";
        logoPanel.Controls.Add(txtLogo, 0, 0);
        logoPanel.Controls.Add(btnBrowse, 1, 0);
        logoPanel.Controls.Add(btnClear, 2, 0);

        var txtProfName = Txt(prefs.ProfessionalName, 140);
        var txtProfRut = Txt(prefs.ProfessionalRut, 30);
        var txtProfRole = Txt(prefs.ProfessionalRole, 100);
        var txtProfSec = Txt(prefs.ProfessionalRegistroSec, 60);
        var txtProfSig = Txt(prefs.ProfessionalSignatureImagePath, 260);

        var sigPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = AppTheme.Panel };
        sigPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sigPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        sigPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        var btnSigBrowse = MakeDialogBtn("Buscar", 82);
        var btnSigClear = MakeDialogBtn("Quitar", 64);
        btnSigBrowse.Click += (_, _) =>
        {
            using var open = new OpenFileDialog
            {
                Title = "Seleccionar imagen de firma",
                Filter = "Firma PNG/JPG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|Todos los archivos (*.*)|*.*",
                Multiselect = false,
            };
            if (open.ShowDialog(dlg) == DialogResult.OK)
                txtProfSig.Text = open.FileName;
        };
        btnSigClear.Click += (_, _) => txtProfSig.Text = "";
        sigPanel.Controls.Add(txtProfSig, 0, 0);
        sigPanel.Controls.Add(btnSigBrowse, 1, 0);
        sigPanel.Controls.Add(btnSigClear, 2, 0);

        var builder = new FormRowBuilder(150, boldLabels: true)
            .Row("Razón social", txtCompany)
            .Row("RUT", txtRut)
            .Row("Dirección", txtAddress)
            .Row("Teléfono", txtPhone)
            .Row("Correo", txtEmail)
            .Row("Web", txtWebsite)
            .Row("Logo JPG/PNG", logoPanel);

        var note = new Label
        {
            Text = "Recomendación: usa un logo PNG/JPG horizontal, idealmente con fondo blanco o transparente.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Italic),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = true
        };
        builder.Multiline("Nota", note, height: 36)
            .Section("Profesional firmante")
            .Row("Nombre", txtProfName)
            .Row("RUT", txtProfRut)
            .Row("Cargo", txtProfRole)
            .Row("N° Registro SEC", txtProfSec)
            .Row("Imagen firma", sigPanel);

        var table = builder.Build();
        table.BackColor = AppTheme.Panel;
        root.Controls.Add(table, 0, 1);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 8, 0, 0),
        };
        var btnSave = MakeDialogBtn("Guardar", 95);
        var btnCancel = MakeDialogBtn("Cancelar", 95);
        btnCancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        btnSave.Click += (_, _) =>
        {
            prefs.LetterheadCompanyName = AppTextValidator.NormalizeText(txtCompany.Text, "", 140);
            prefs.LetterheadRut = AppTextValidator.NormalizeText(txtRut.Text, "", 30);
            prefs.LetterheadAddress = AppTextValidator.NormalizeText(txtAddress.Text, "", 180);
            prefs.LetterheadPhone = AppTextValidator.NormalizeText(txtPhone.Text, "", 80);
            prefs.LetterheadEmail = AppTextValidator.NormalizeText(txtEmail.Text, "", 110);
            prefs.LetterheadWebsite = AppTextValidator.NormalizeText(txtWebsite.Text, "", 110);
            prefs.LetterheadLogoPath = txtLogo.Text.Trim();
            prefs.ProfessionalName = AppTextValidator.NormalizeText(txtProfName.Text, "", 140);
            prefs.ProfessionalRut = AppTextValidator.NormalizeText(txtProfRut.Text, "", 30);
            prefs.ProfessionalRole = AppTextValidator.NormalizeText(txtProfRole.Text, "", 100);
            prefs.ProfessionalRegistroSec = AppTextValidator.NormalizeText(txtProfSec.Text, "", 60);
            prefs.ProfessionalSignatureImagePath = txtProfSig.Text.Trim();
            UserPreferencesStore.Save(prefs);
            _deps.Host.SetStatus("Membrete guardado · Se usará en PDF y Excel");
            dlg.DialogResult = DialogResult.OK;
        };
        footer.Controls.Add(btnSave);
        footer.Controls.Add(btnCancel);
        root.Controls.Add(footer, 0, 2);

        dlg.AcceptButton = btnSave;
        dlg.CancelButton = btnCancel;
        dlg.ShowDialog(owner);
    }
}

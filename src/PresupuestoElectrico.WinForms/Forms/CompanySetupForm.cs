using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Aparece en el primer uso cuando no hay datos de empresa configurados.
/// El usuario no puede cerrarla sin ingresar al menos la razón social.
/// </summary>
internal sealed class CompanySetupForm : Form
{
    private TextBox txtCompanyName = null!;
    private TextBox txtRut = null!;
    private TextBox txtAddress = null!;
    private TextBox txtPhone = null!;
    private TextBox txtEmail = null!;
    private TextBox txtWebsite = null!;
    private Button btnSave = null!;
    private Label lblError = null!;

    public new string CompanyName => txtCompanyName.Text.Trim();
    public string Rut            => txtRut.Text.Trim();
    public string Address        => txtAddress.Text.Trim();
    public string Phone          => txtPhone.Text.Trim();
    public string Email          => txtEmail.Text.Trim();
    public string Website        => txtWebsite.Text.Trim();

    public CompanySetupForm()
    {
        BuildUi();
    }

    private void BuildUi()
    {
        Text            = "Configuración de empresa — Primer uso";
        StartPosition   = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox     = false;
        MinimizeBox     = false;
        ShowInTaskbar   = false;
        ClientSize      = new Size(480, 420);
        BackColor       = AppTheme.Panel;
        Font            = new Font("Segoe UI", 9.5f);

        int y = 20;

        var lblTitle = new Label
        {
            Text      = "Configura los datos de tu empresa",
            Font      = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = AppTheme.Navy,
            Location  = new Point(24, y),
            AutoSize  = true
        };
        Controls.Add(lblTitle);
        y += 36;

        var lblSub = new Label
        {
            Text      = "Estos datos se usarán en presupuestos, PDFs y exportaciones.\nPuedes editarlos después en Configuración → Empresa.",
            ForeColor = AppTheme.Muted,
            Location  = new Point(24, y),
            Size      = new Size(432, 36),
            AutoSize  = false
        };
        Controls.Add(lblSub);
        y += 46;

        txtCompanyName = AddField("Razón social *", ref y, required: true);
        txtRut         = AddField("RUT empresa",    ref y);
        txtAddress     = AddField("Dirección",      ref y);
        txtPhone       = AddField("Teléfono",       ref y);
        txtEmail       = AddField("E-mail",         ref y);
        txtWebsite     = AddField("Sitio web",      ref y);

        btnSave = new Button
        {
            Text      = "Guardar y continuar",
            Location  = new Point(24, y + 8),
            Size      = new Size(200, 36),
            BackColor = AppTheme.Navy,
            ForeColor = AppTheme.OnPrimary,
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += OnSave;
        Controls.Add(btnSave);

        lblError = new Label
        {
            Location  = new Point(240, y + 16),
            Size      = new Size(216, 22),
            ForeColor = AppTheme.Red,
            Font      = new Font("Segoe UI", 8.5f),
            Text      = ""
        };
        Controls.Add(lblError);

        AcceptButton = btnSave;
    }

    private TextBox AddField(string label, ref int y, bool required = false)
    {
        var lbl = new Label
        {
            Text      = label,
            Location  = new Point(24, y),
            AutoSize  = true,
            ForeColor = required ? AppTheme.Navy : AppTheme.Muted
        };
        Controls.Add(lbl);

        var txt = new TextBox
        {
            Location  = new Point(24, y + 18),
            Size      = new Size(432, 24),
            BorderStyle = BorderStyle.FixedSingle,
            Font      = new Font("Segoe UI", 9.5f)
        };
        Controls.Add(txt);
        y += 52;
        return txt;
    }

    private void OnSave(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txtCompanyName.Text))
        {
            lblError.Text = "La razón social es obligatoria.";
            txtCompanyName.Focus();
            return;
        }
        lblError.Text = "";

        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (DialogResult != DialogResult.OK && e.CloseReason == CloseReason.UserClosing)
            e.Cancel = true;

        base.OnFormClosing(e);
    }
}

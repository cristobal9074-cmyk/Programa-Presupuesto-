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
        BackColor       = Color.White;
        Font            = new Font("Segoe UI", 9.5f);

        int y = 20;

        var lblTitle = new Label
        {
            Text      = "Configura los datos de tu empresa",
            Font      = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = Color.FromArgb(12, 59, 94),
            Location  = new Point(24, y),
            AutoSize  = true
        };
        Controls.Add(lblTitle);
        y += 36;

        var lblSub = new Label
        {
            Text      = "Estos datos se usarán en presupuestos, PDFs y exportaciones.\nPuedes editarlos después en Configuración → Empresa.",
            ForeColor = Color.FromArgb(90, 90, 90),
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
            BackColor = Color.FromArgb(12, 59, 94),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font      = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += OnSave;
        Controls.Add(btnSave);

        AcceptButton = btnSave;
    }

    private TextBox AddField(string label, ref int y, bool required = false)
    {
        var lbl = new Label
        {
            Text      = label,
            Location  = new Point(24, y),
            AutoSize  = true,
            ForeColor = required ? Color.FromArgb(12, 59, 94) : Color.FromArgb(60, 60, 60)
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
            MessageBox.Show(
                "La razón social es obligatoria para continuar.",
                "Datos de empresa",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            txtCompanyName.Focus();
            return;
        }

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

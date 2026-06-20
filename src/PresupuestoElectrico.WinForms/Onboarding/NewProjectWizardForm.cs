using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class NewProjectWizardResult
{
    public string ProjectName { get; set; } = "Proyecto sin nombre";
    public string ClientName { get; set; } = "Cliente sin nombre";
    public string Location { get; set; } = "Sin ubicación";
    public string InstallationType { get; set; } = "Edificio habitacional";
    public string BaseCatalog { get; set; } = "Catalogo vacio";
    public string FirstItemCode { get; set; } = "1.1";
    public string FirstItemDescription { get; set; } = "Instalacion electrica inicial";
    public string FirstItemUnit { get; set; } = "GL";
    public bool DoNotShowAgain { get; set; }
}

/// <summary>
/// Onboarding profesional para crear un proyecto inicial sin cortar campos en DPI altos.
/// </summary>
public sealed class NewProjectWizardForm : Form
{
    private readonly TextBox txtProjectName = new();
    private readonly TextBox txtClient = new();
    private readonly TextBox txtLocation = new();
    private readonly ComboBox cboType = new();
    private readonly ComboBox cboCatalog = new();
    private readonly TextBox txtItemCode = new();
    private readonly TextBox txtItemDescription = new();
    private readonly ComboBox cboUnit = new();
    private readonly CheckBox chkDoNotShowAgain = new();
    private Point dragStart;
    private bool dragging;

    public NewProjectWizardResult Result { get; private set; } = new();

    public NewProjectWizardForm()
    {
        Text = "Nuevo proyecto";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(820, 680);
        MinimumSize = new Size(760, 620);
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = AppTheme.BorderSoft;
        Font = AppTheme.Fonts.Body();
        Padding = new Padding(1);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(0),
            BackColor = AppTheme.Panel
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
        Controls.Add(root);

        root.Controls.Add(BuildDialogHeader(), 0, 0);

        var content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(32, 26, 32, 18),
            AutoScroll = true
        };
        root.Controls.Add(content, 0, 1);

        var contentRoot = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        contentRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        contentRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        contentRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 392));
        contentRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        content.Controls.Add(contentRoot);

        contentRoot.Controls.Add(BuildIntroHeader(), 0, 0);

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 8,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 8, 0, 0),
            Margin = AppTheme.Pad(0)
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 8; i++)
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        contentRoot.Controls.Add(form, 0, 1);

        ConfigureDefaults();

        AddRow(form, 0, "Nombre del proyecto", txtProjectName);
        AddRow(form, 1, "Cliente", txtClient);
        AddRow(form, 2, "Ubicacion", txtLocation);
        AddRow(form, 3, "Tipo de instalacion", cboType);
        AddRow(form, 4, "Catalogo base", cboCatalog);
        AddRow(form, 5, "Primera partida", txtItemCode);
        AddRow(form, 6, "Descripcion partida", txtItemDescription);
        AddRow(form, 7, "Unidad", cboUnit);

        chkDoNotShowAgain.Text = "No mostrar este asistente al iniciar";
        chkDoNotShowAgain.Dock = DockStyle.Fill;
        chkDoNotShowAgain.ForeColor = AppTheme.Muted;
        chkDoNotShowAgain.Font = AppTheme.Fonts.BodySmall();
        chkDoNotShowAgain.Padding = AppTheme.Pad(0, 6, 0, 0);
        contentRoot.Controls.Add(chkDoNotShowAgain, 0, 2);

        root.Controls.Add(BuildFooter(), 0, 2);
    }

    private Control BuildDialogHeader()
    {
        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Navy,
            Padding = AppTheme.Pad(22, 0, 12, 0)
        };
        AttachDragHandlers(header);

        var title = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Nuevo proyecto",
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.Navy
        };
        AttachDragHandlers(title);

        var close = new Button
        {
            Dock = DockStyle.Right,
            Width = 44,
            Text = "X",
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Navy,
            ForeColor = AppTheme.OnPrimary,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        close.FlatAppearance.BorderSize = 0;
        close.FlatAppearance.MouseOverBackColor = AppTheme.Red;
        close.Click += (_, _) => CancelWizard();

        header.Controls.Add(title);
        header.Controls.Add(close);
        return header;
    }

    private static Control BuildIntroHeader()
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        header.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Crear primer presupuesto electrico",
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.BottomLeft
        }, 0, 0);

        header.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Flujo: Itemizado (partidas del contrato) → APU (costo unitario de cada partida) → Cubicación (medición de cantidades). No es Excel: cada dato tiene su lugar y se reutiliza entre proyectos.",
            Font = AppTheme.Fonts.BodySmall(),
            ForeColor = AppTheme.Muted,
            TextAlign = ContentAlignment.TopLeft
        }, 0, 1);

        return header;
    }

    private void ConfigureDefaults()
    {
        txtProjectName.Text = "Proyecto nuevo";
        txtClient.Text = "Cliente sin nombre";
        txtLocation.Text = "Sin ubicación";

        cboType.Items.AddRange(new object[] { "Edificio habitacional", "Oficinas", "Retail", "Industrial", "Educacional", "Salud", "Otro" });
        cboType.DropDownStyle = ComboBoxStyle.DropDownList;
        cboType.SelectedIndex = 0;

        cboCatalog.Items.AddRange(new object[] { "Catalogo vacio", "Base minima electrica", "Importare lista Excel despues" });
        cboCatalog.DropDownStyle = ComboBoxStyle.DropDownList;
        cboCatalog.SelectedIndex = 1;

        txtItemCode.Text = "1.1";
        txtItemDescription.Text = "Instalacion electrica inicial";

        cboUnit.Items.AddRange(new object[] { "GL", "UN", "ML", "M2", "M3" });
        cboUnit.DropDownStyle = ComboBoxStyle.DropDownList;
        cboUnit.SelectedIndex = 0;
    }

    private Control BuildFooter()
    {
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(32, 14, 32, 14)
        };

        var btnCreate = MakeButton("Crear proyecto", AppTheme.Navy, AppTheme.OnPrimary, 140);
        var btnSkip = MakeButton("Omitir", AppTheme.PanelSoft, AppTheme.TextDark, 92);

        btnCreate.Click += (_, _) => AcceptWizard();
        btnSkip.Click += (_, _) => CancelWizard();

        footer.Controls.Add(btnCreate);
        footer.Controls.Add(btnSkip);

        AcceptButton = btnCreate;
        CancelButton = btnSkip;

        return footer;
    }

    private void AddRow(TableLayoutPanel form, int row, string label, Control input)
    {
        var lbl = new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            Padding = AppTheme.Pad(2, 0, 12, 0)
        };

        input.Dock = DockStyle.Fill;
        input.Font = AppTheme.Fonts.Body();
        input.BackColor = AppTheme.PanelSoft;
        input.ForeColor = AppTheme.TextDark;
        input.Margin = AppTheme.Pad(0, 4, 0, 4);
        input.MinimumSize = new Size(0, 34);

        form.Controls.Add(lbl, 0, row);
        form.Controls.Add(input, 1, row);
    }

    private static Button MakeButton(string text, Color back, Color fore, int width)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = AppTheme.Metrics.ButtonHeight,
            BackColor = back,
            ForeColor = fore,
            FlatStyle = FlatStyle.Flat,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            Margin = AppTheme.Pad(AppTheme.SpaceSM, 0, 0, 0)
        };
        btn.FlatAppearance.BorderColor = AppTheme.BorderSoft;
        return btn;
    }

    private void AcceptWizard()
    {
        Result = new NewProjectWizardResult
        {
            ProjectName = Clean(txtProjectName.Text, "Proyecto sin nombre"),
            ClientName = Clean(txtClient.Text, "Cliente sin nombre"),
            Location = Clean(txtLocation.Text, "Sin ubicación"),
            InstallationType = Convert.ToString(cboType.SelectedItem) ?? "Edificio habitacional",
            BaseCatalog = Convert.ToString(cboCatalog.SelectedItem) ?? "Catalogo vacio",
            FirstItemCode = Clean(txtItemCode.Text, "1.1"),
            FirstItemDescription = Clean(txtItemDescription.Text, "Instalacion electrica inicial"),
            FirstItemUnit = Convert.ToString(cboUnit.SelectedItem) ?? "GL",
            DoNotShowAgain = chkDoNotShowAgain.Checked
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private void CancelWizard()
    {
        Result.DoNotShowAgain = chkDoNotShowAgain.Checked;
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void AttachDragHandlers(Control control)
    {
        control.MouseDown += Header_MouseDown;
        control.MouseMove += Header_MouseMove;
        control.MouseUp += Header_MouseUp;
    }

    private void Header_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        dragging = true;
        dragStart = e.Location;
    }

    private void Header_MouseMove(object? sender, MouseEventArgs e)
    {
        if (!dragging) return;
        Left += e.X - dragStart.X;
        Top += e.Y - dragStart.Y;
    }

    private void Header_MouseUp(object? sender, MouseEventArgs e)
    {
        dragging = false;
    }

    private static string Clean(string? value, string fallback)
    {
        string text = (value ?? "").Trim();
        return string.IsNullOrWhiteSpace(text) ? fallback : text;
    }
}

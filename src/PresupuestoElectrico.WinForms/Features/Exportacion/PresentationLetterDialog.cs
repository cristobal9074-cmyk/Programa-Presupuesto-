using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class PresentationLetterDialog : Form
{
    private readonly ExportOrchestratorDeps _deps;

    public PresentationLetterDialog(ExportOrchestratorDeps deps)
    {
        _deps = deps;

        Text = "Carta de presentación";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(800, 600);
        MinimumSize = new Size(700, 500);
        BackColor = AppTheme.Panel;
        FormBorderStyle = FormBorderStyle.Sizable;

        _deps.EnsureDefaultOfferPdfData();
        var working = _deps.CloneOfferPdfSettings(_deps.GetOfferPdfSettings());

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
        Controls.Add(root);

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

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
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
            DialogResult = DialogResult.OK;
            Close();
        };
        cancel.Click += (_, _) => Close();

        footer.Controls.Add(ok);
        footer.Controls.Add(cancel);
        root.Controls.Add(footer, 0, 3);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}

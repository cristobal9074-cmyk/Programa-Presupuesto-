using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Hist.: diseñador WYSIWYG básico de informes.
/// No reemplaza ClosedXML/QuestPDF; genera preferencias visuales que luego consumen los exportadores.
/// </summary>
public sealed class ReportTemplateDesignerForm : Form
{
    private readonly Func<string, Color, Color, int, Button> makeButton;
    private readonly TextBox txtName = new();
    private readonly CheckedListBox sections = new();
    private readonly ListBox order = new();
    private readonly Panel preview = new();

    public ReportTemplatePreferences Template { get; private set; }

    public ReportTemplateDesignerForm(ReportTemplatePreferences template, Func<string, Color, Color, int, Button> makeButton)
    {
        Template = Clone(template ?? new ReportTemplatePreferences());
        this.makeButton = makeButton ?? DefaultButton;

        Text = "Diseñador de informe";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(820, 560);
        MinimumSize = new Size(760, 500);
        BackColor = AppTheme.Panel;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 315));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        Controls.Add(root);

        var editor = BuildEditorPanel();
        root.Controls.Add(editor, 0, 0);

        preview.Dock = DockStyle.Fill;
        preview.BackColor = AppTheme.Bg;
        preview.Paint += (_, e) => DrawPreview(e.Graphics, preview.ClientRectangle);
        root.Controls.Add(preview, 1, 0);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = this.makeButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var cancel = this.makeButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        var up = this.makeButton("Subir", AppTheme.Panel, AppTheme.Navy, 88);
        var down = this.makeButton("Bajar", AppTheme.Panel, AppTheme.Navy, 88);
        ok.Click += (_, _) => SaveAndClose();
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        up.Click += (_, _) => MoveSelected(-1);
        down.Click += (_, _) => MoveSelected(1);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(down);
        buttons.Controls.Add(up);
        root.Controls.Add(buttons, 0, 1);
        root.SetColumnSpan(buttons, 2);

        LoadTemplateToUi();
    }

    private Control BuildEditorPanel()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = AppTheme.Panel };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 155));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        panel.Controls.Add(Header("Nombre plantilla"), 0, 0);
        txtName.Dock = DockStyle.Fill;
        txtName.BorderStyle = BorderStyle.FixedSingle;
        txtName.Font = AppTheme.Fonts.Body();
        txtName.TextChanged += (_, _) => preview.Invalidate();
        panel.Controls.Add(txtName, 0, 1);

        panel.Controls.Add(Header("Secciones visibles"), 0, 2);
        sections.Dock = DockStyle.Fill;
        sections.CheckOnClick = true;
        sections.Font = AppTheme.Fonts.Body();
        sections.BackColor = AppTheme.PanelSoft;
        sections.ForeColor = AppTheme.TextDark;
        sections.ItemCheck += (_, _) => BeginInvoke(new Action(() => preview.Invalidate()));
        panel.Controls.Add(sections, 0, 3);

        panel.Controls.Add(Header("Orden de campos / bloques"), 0, 4);
        order.Dock = DockStyle.Fill;
        order.Font = AppTheme.Fonts.Body();
        order.BackColor = AppTheme.PanelSoft;
        order.ForeColor = AppTheme.TextDark;
        order.SelectedIndexChanged += (_, _) => preview.Invalidate();
        panel.Controls.Add(order, 0, 5);
        return panel;
    }

    private static Label Header(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        ForeColor = AppTheme.Muted,
        Font = AppTheme.Fonts.Table(FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleLeft,
        BackColor = AppTheme.Panel
    };

    private void LoadTemplateToUi()
    {
        txtName.Text = Template.TemplateName;
        sections.Items.Clear();
        sections.Items.Add("Portada", Template.ShowCover);
        sections.Items.Add("Resumen ejecutivo", Template.ShowExecutiveSummary);
        sections.Items.Add("Detalle itemizado", Template.ShowItemizedDetail);
        sections.Items.Add("Detalle cubicación", Template.ShowCubicacionDetail);
        sections.Items.Add("Vigencia de precios", Template.ShowPriceValidity);
        sections.Items.Add("Condiciones comerciales", Template.ShowTermsAndConditions);

        order.Items.Clear();
        foreach (string field in Template.OrderedFields.Where(x => !string.IsNullOrWhiteSpace(x)))
            order.Items.Add(field);
        if (order.Items.Count == 0)
            foreach (string field in new[] { "Logo", "Proyecto", "Cliente", "Resumen UF", "Itemizado", "Condiciones", "Firma" }) order.Items.Add(field);
        preview.Invalidate();
    }

    private void SaveAndClose()
    {
        Template.TemplateName = string.IsNullOrWhiteSpace(txtName.Text) ? "Oferta profesional" : txtName.Text.Trim();
        Template.ShowCover = sections.GetItemChecked(0);
        Template.ShowExecutiveSummary = sections.GetItemChecked(1);
        Template.ShowItemizedDetail = sections.GetItemChecked(2);
        Template.ShowCubicacionDetail = sections.GetItemChecked(3);
        Template.ShowPriceValidity = sections.GetItemChecked(4);
        Template.ShowTermsAndConditions = sections.GetItemChecked(5);
        Template.OrderedFields = order.Items.Cast<object>().Select(x => Convert.ToString(x) ?? "").Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        DialogResult = DialogResult.OK;
    }

    private void MoveSelected(int delta)
    {
        int index = order.SelectedIndex;
        if (index < 0) return;
        int next = index + delta;
        if (next < 0 || next >= order.Items.Count) return;
        object item = order.Items[index];
        order.Items.RemoveAt(index);
        order.Items.Insert(next, item);
        order.SelectedIndex = next;
        preview.Invalidate();
    }

    private void DrawPreview(Graphics g, Rectangle bounds)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(AppTheme.Bg);
        var page = new Rectangle(bounds.Left + 34, bounds.Top + 24, Math.Max(220, bounds.Width - 68), Math.Max(320, bounds.Height - 48));
        AppTheme.DrawElevatedCard(g, page, AppTheme.Radius.Lg, AppTheme.Elevation.Modal, AppTheme.OnPrimary, AppTheme.Border);

        var header = new Rectangle(page.Left, page.Top, page.Width, 72);
        using var navy = new SolidBrush(AppTheme.Navy);
        using var accent = new SolidBrush(AppTheme.Blue);
        g.FillRectangle(navy, header);
        g.FillRectangle(accent, header.Left, header.Bottom - 5, header.Width, 5);
        TextRenderer.DrawText(g, TemplateNamePreview(), AppTheme.Fonts.Title(FontStyle.Bold), new Rectangle(header.Left + 24, header.Top + 16, header.Width - 48, 28), AppTheme.OnPrimary, TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, "Presupuesto Eléctrico PRO", AppTheme.Fonts.Table(), new Rectangle(header.Left + 24, header.Top + 44, header.Width - 48, 18), AppTheme.WithAlpha(AppTheme.OnPrimary, 220), TextFormatFlags.EndEllipsis);

        int y = header.Bottom + 22;
        foreach (string field in order.Items.Cast<object>().Select(x => Convert.ToString(x) ?? "").Take(8))
        {
            int h = field.Contains("Itemizado", StringComparison.OrdinalIgnoreCase) ? 70 : 38;
            var block = new Rectangle(page.Left + 26, y, page.Width - 52, h);
            using var blockBrush = new SolidBrush(AppTheme.PanelSoft);
            using var border = new Pen(AppTheme.BorderSoft);
            using var path = AppTheme.RoundedRect(block, AppTheme.Radius.Md);
            g.FillPath(blockBrush, path);
            g.DrawPath(border, path);
            TextRenderer.DrawText(g, field, AppTheme.Fonts.Body(FontStyle.Bold), new Rectangle(block.Left + 14, block.Top + 10, block.Width - 28, 22), AppTheme.TextDark, TextFormatFlags.EndEllipsis);
            y += h + 10;
            if (y > page.Bottom - 36) break;
        }
    }

    private string TemplateNamePreview() => string.IsNullOrWhiteSpace(txtName.Text) ? Template.TemplateName : txtName.Text.Trim();

    private static ReportTemplatePreferences Clone(ReportTemplatePreferences source) => new()
    {
        TemplateName = source.TemplateName,
        ShowCover = source.ShowCover,
        ShowExecutiveSummary = source.ShowExecutiveSummary,
        ShowItemizedDetail = source.ShowItemizedDetail,
        ShowCubicacionDetail = source.ShowCubicacionDetail,
        ShowPriceValidity = source.ShowPriceValidity,
        ShowTermsAndConditions = source.ShowTermsAndConditions,
        OrderedFields = source.OrderedFields?.ToList() ?? new()
    };

    private static Button DefaultButton(string text, Color bg, Color fg, int width) => new()
    {
        Text = text,
        Width = width,
        Height = 36,
        BackColor = bg,
        ForeColor = fg,
        FlatStyle = FlatStyle.Flat,
        Font = AppTheme.Fonts.Body(FontStyle.Bold)
    };
}

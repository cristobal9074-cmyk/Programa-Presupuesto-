using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class ItemizadoWorkspacePage
{
    private void AddAssistedPartidaFromDialog()
    {
        try
        {
            var suggestion = ShowNewPartidaAssistantDialog();
            if (suggestion == null) return;
            PushUndoPoint("Agregar partida asistida");
            AddItemizadoBelow(suggestion.Value.Description, suggestion.Value.Unit);
            int row = SelectedRow(gridItemizado);
            if (row >= 0 && row < Itemizado.Count)
            {
                Itemizado[row].Item = suggestion.Value.Code;
                Itemizado[row].Unidad = suggestion.Value.Unit;
                Itemizado[row].Descripcion = suggestion.Value.Description;
                LoadItemizadoGrid();
            }
            MarkProjectDirty("itemizado", "project_info");
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Nueva partida asistida", showUser: true);
        }
    }

    private (string Code, string Description, string Unit)? ShowNewPartidaAssistantDialog()
    {
        using var dlg = new Form
        {
            Text = "Nueva partida asistida",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(720, 430),
            MinimumSize = new Size(640, 380),
            BackColor = AppTheme.Panel,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        dlg.Controls.Add(root);

        root.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Escribe el nombre de la partida. El asistente sugiere código, unidad y descripción usando historial del proyecto y catálogo de materiales.",
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, BackColor = AppTheme.Panel };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) form.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.Controls.Add(form, 0, 1);

        TextBox txtName = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, PlaceholderText = "Ej.: canalización PVC alumbrado piso tipo", Font = AppTheme.Fonts.Body() };
        TextBox txtCode = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Font = AppTheme.Fonts.Body() };
        TextBox txtUnit = new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Font = AppTheme.Fonts.Body(), Text = "GL" };
        Label Lbl(string t) => new() { Dock = DockStyle.Fill, Text = t, Font = AppTheme.Fonts.Body(FontStyle.Bold), ForeColor = AppTheme.TextDark, TextAlign = ContentAlignment.MiddleLeft, BackColor = AppTheme.Panel };
        form.Controls.Add(Lbl("Nombre"), 0, 0); form.Controls.Add(txtName, 1, 0);
        form.Controls.Add(Lbl("Código"), 0, 1); form.Controls.Add(txtCode, 1, 1);
        form.Controls.Add(Lbl("Unidad"), 0, 2); form.Controls.Add(txtUnit, 1, 2);

        var preview = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(),
            TextAlign = ContentAlignment.TopLeft,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Text = "Sugerencias aparecerán aquí."
        };
        root.Controls.Add(preview, 0, 2);

        txtName.TextChanged += (_, _) =>
        {
            var s = SuggestPartidaFromText(txtName.Text);
            txtCode.Text = s.Code;
            txtUnit.Text = s.Unit;
            preview.Text = $"Descripción sugerida:\n{s.Description}\n\nBase: {s.Source}";
        };

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Crear partida", AppTheme.Navy, Color.White, 130);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 100);
        cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                AppToast.ShowWarning("Escribe el nombre de la partida.");
                return;
            }
            dlg.Tag = (txtCode.Text.Trim(), AppTextValidator.NormalizeText(txtName.Text, "Nueva partida", 180), string.IsNullOrWhiteSpace(txtUnit.Text) ? "GL" : txtUnit.Text.Trim().ToUpperInvariant());
            dlg.DialogResult = DialogResult.OK;
        };
        footer.Controls.Add(ok); footer.Controls.Add(cancel);
        root.Controls.Add(footer, 0, 3);

        if (dlg.ShowDialog(_deps.Host.OwnerForm) == DialogResult.OK && dlg.Tag is ValueTuple<string, string, string> result)
            return (result.Item1, result.Item2, result.Item3);
        return null;
    }

    private (string Code, string Description, string Unit, string Source) SuggestPartidaFromText(string input)
    {
        string text = (input ?? "").Trim();
        string norm = text.ToLowerInvariant();
        var similar = Itemizado.Where(x => !x.EsTitulo && !string.IsNullOrWhiteSpace(x.Descripcion))
            .Select(x => new { Item = x, Score = SimilarityScore(norm, x.Descripcion.ToLowerInvariant()) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .FirstOrDefault();
        if (similar != null && similar.Score >= 2)
            return (NextItemCode(), text, similar.Item.Unidad, $"historial similar: {similar.Item.Item} · {similar.Item.Descripcion}");

        string unit = "GL";
        if (norm.Contains("bandeja") || norm.Contains("tuber") || norm.Contains("canaliz") || norm.Contains("conduit") || norm.Contains("cable")) unit = "ML";
        else if (norm.Contains("tablero") || norm.Contains("equipo") || norm.Contains("luminaria") || norm.Contains("enchufe") || norm.Contains("interruptor")) unit = "UN";
        else if (norm.Contains("mano de obra") || norm.Contains("hh")) unit = "HH";

        string source = "reglas del catálogo eléctrico";
        try
        {
            var materiales = _deps.Session.Materiales;
            var searchService = services.MaterialSearch;
            var material = materiales
                .Select(m => new { Material = m, Score = SimilarityScore(norm, (m.Descripcion ?? "").ToLowerInvariant()) })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .FirstOrDefault();
            if (material != null && !string.IsNullOrWhiteSpace(material.Material.Unidad))
            {
                unit = material.Material.Unidad;
                source = $"material similar: {material.Material.Codigo} · {material.Material.Descripcion}";
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] ItemizadoPro: búsqueda de unidad por material: {ex.Message}"); }

        return (NextItemCode(), text, unit, source);
    }

    private string NextItemCode()
    {
        var nums = Itemizado.Where(x => !x.EsTitulo).Select(x => x.Item).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        int max = 0;
        foreach (string n in nums)
        {
            var last = n.Split('.').LastOrDefault();
            if (int.TryParse(last, out int value)) max = Math.Max(max, value);
        }
        return max <= 0 ? "1.1.001" : $"1.1.{max + 1:000}";
    }

    private static int SimilarityScore(string a, string b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return 0;
        int score = 0;
        foreach (string token in a.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (b.Contains(token)) score++;
        return score;
    }

    private static Button ActionButton(string text, Color bg, Color fg, int width)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = fg,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(6, 0, 0, 0)
        };
        b.FlatAppearance.BorderColor = bg;
        return b;
    }
}

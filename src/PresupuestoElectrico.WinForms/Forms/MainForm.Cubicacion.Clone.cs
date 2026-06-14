using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private sealed class PartidaCloneComboItem
    {
        public required ItemizadoRow Item { get; init; }
        public int CubicacionRows { get; init; }

        public override string ToString()
        {
            string item = string.IsNullOrWhiteSpace(Item.Item) ? "Sin número" : Item.Item.Trim();
            string desc = string.IsNullOrWhiteSpace(Item.Descripcion) ? "Sin descripción" : Item.Descripcion.Trim();
            string suffix = CubicacionRows == 1 ? "1 línea" : $"{CubicacionRows:N0} líneas";
            return $"{item} · {desc}  ({suffix})";
        }
    }

    private void ShowCloneCubicacionDialog()
    {
        try
        {
            EndCubicacionGridEdits();
            SaveQtyHeaderValues();
            SaveCubicacionFromGrids();

            var partidas = Itemizado
                .Where(x => !x.EsTitulo)
                .OrderBy(x => x.Item, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Descripcion, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (partidas.Count < 2)
            {
                MessageBox.Show(
                    "Necesitas al menos dos partidas reales para copiar una cubicación.",
                    "Copiar cubicación",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var sourceDefault = partidas.FirstOrDefault(x => string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase)) ?? partidas.First();
            string suggestedTargetId = FindSuggestedCloneTargetId(sourceDefault.Id, partidas);

            using var dlg = new Form
            {
                Text = "Copiar cubicación entre partidas",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(760, 520),
                MinimumSize = new Size(680, 460),
                BackColor = AppTheme.Bg,
                Font = AppTheme.Fonts.Body()
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = AppTheme.Pad(AppTheme.SpaceLG),
                BackColor = AppTheme.Bg
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 172));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            dlg.Controls.Add(root);

            var title = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Clonar cubicación completa",
                ForeColor = AppTheme.Navy,
                BackColor = AppTheme.Bg,
                Font = AppTheme.Fonts.Title(FontStyle.Bold),
                TextAlign = ContentAlignment.BottomLeft
            };
            root.Controls.Add(title, 0, 0);

            var form = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                Margin = AppTheme.Pad(0, 0, 0, AppTheme.SpaceMD)
            };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.Controls.Add(form, 0, 1);

            var sourceCombo = MakePartidaCloneCombo(partidas);
            var targetCombo = MakePartidaCloneCombo(partidas);
            var replaceCheck = new CheckBox
            {
                Text = "Reemplazar cubicación existente en la partida destino",
                Dock = DockStyle.Fill,
                Checked = true,
                BackColor = AppTheme.Panel,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.BodySmall()
            };
            var copyMetaPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0)
            };
            var copyHeadersCheck = new CheckBox
            {
                Text = "Encabezados de zonas",
                Checked = true,
                AutoSize = true,
                BackColor = AppTheme.Panel,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.BodySmall(),
                Margin = AppTheme.Pad(0, 8, 18, 0)
            };
            var copyCommentsCheck = new CheckBox
            {
                Text = "Comentarios de celdas",
                Checked = true,
                AutoSize = true,
                BackColor = AppTheme.Panel,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.BodySmall(),
                Margin = AppTheme.Pad(0, 8, 18, 0)
            };
            copyMetaPanel.Controls.Add(copyHeadersCheck);
            copyMetaPanel.Controls.Add(copyCommentsCheck);

            AddCloneDialogLabel(form, "Origen", 0);
            AddCloneDialogLabel(form, "Destino", 1);
            AddCloneDialogLabel(form, "Modo", 2);
            AddCloneDialogLabel(form, "También copiar", 3);
            form.Controls.Add(sourceCombo, 1, 0);
            form.Controls.Add(targetCombo, 1, 1);
            form.Controls.Add(replaceCheck, 1, 2);
            form.Controls.Add(copyMetaPanel, 1, 3);

            SelectCloneComboItem(sourceCombo, sourceDefault.Id);
            if (!string.IsNullOrWhiteSpace(suggestedTargetId))
                SelectCloneComboItem(targetCombo, suggestedTargetId);
            else
                SelectFirstDifferentCloneTarget(sourceCombo, targetCombo);

            var preview = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Panel,
                ForeColor = AppTheme.TextDark,
                Font = AppTheme.Fonts.BodySmall(),
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                TextAlign = ContentAlignment.TopLeft
            };
            root.Controls.Add(preview, 0, 2);

            void RefreshPreview()
            {
                var src = (sourceCombo.SelectedItem as PartidaCloneComboItem)?.Item;
                var dst = (targetCombo.SelectedItem as PartidaCloneComboItem)?.Item;
                if (src == null || dst == null)
                {
                    preview.Text = "Selecciona origen y destino.";
                    return;
                }

                int srcRows = CountCubicacionRows(src.Id);
                int dstRows = CountCubicacionRows(dst.Id);
                int srcComments = CubicacionCellComments.Count(x => string.Equals(x.ItemId, src.Id, StringComparison.OrdinalIgnoreCase));
                bool hasHeaders = qtyHeadersByItem.ContainsKey(src.Id);
                string sameWarning = string.Equals(src.Id, dst.Id, StringComparison.OrdinalIgnoreCase)
                    ? "\n\n⚠ La partida origen y destino no pueden ser la misma."
                    : "";
                string replaceText = replaceCheck.Checked
                    ? $"Se eliminarán {dstRows:N0} línea(s) actuales del destino antes de copiar."
                    : "Se agregará una copia al final de la cubicación destino.";

                preview.Text =
                    $"Origen: {src.Item} · {src.Descripcion}\n" +
                    $"Destino: {dst.Item} · {dst.Descripcion}\n\n" +
                    $"Copiará {srcRows:N0} línea(s) de cubicación. {replaceText}\n" +
                    $"Encabezados de zonas: {(copyHeadersCheck.Checked && hasHeaders ? "se copiarán" : "no se copiarán / no existen en origen")}\n" +
                    $"Comentarios: {(copyCommentsCheck.Checked ? $"{srcComments:N0} comentario(s)" : "no se copiarán")}" +
                    sameWarning;
            }

            sourceCombo.SelectedIndexChanged += (_, _) =>
            {
                SelectFirstDifferentCloneTarget(sourceCombo, targetCombo);
                RefreshPreview();
            };
            targetCombo.SelectedIndexChanged += (_, _) => RefreshPreview();
            replaceCheck.CheckedChanged += (_, _) => RefreshPreview();
            copyHeadersCheck.CheckedChanged += (_, _) => RefreshPreview();
            copyCommentsCheck.CheckedChanged += (_, _) => RefreshPreview();
            RefreshPreview();

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = AppTheme.Bg,
                WrapContents = false
            };
            var clone = ActionButton("Copiar cubicación", AppTheme.Navy, Color.White, 170);
            var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
            cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
            clone.Click += (_, _) =>
            {
                var src = (sourceCombo.SelectedItem as PartidaCloneComboItem)?.Item;
                var dst = (targetCombo.SelectedItem as PartidaCloneComboItem)?.Item;
                if (src == null || dst == null) return;
                if (string.Equals(src.Id, dst.Id, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("El origen y destino deben ser partidas distintas.", "Copiar cubicación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (CountCubicacionRows(src.Id) == 0)
                {
                    MessageBox.Show("La partida origen no tiene cubicación para copiar.", "Copiar cubicación", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (replaceCheck.Checked && CountCubicacionRows(dst.Id) > 0)
                {
                    var confirm = MessageBox.Show(
                        $"La partida destino ya tiene cubicación.\n\n{dst.Item} · {dst.Descripcion}\n\n¿Reemplazarla por la cubicación de origen?",
                        "Confirmar reemplazo",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);
                    if (confirm != DialogResult.Yes) return;
                }

                PushUndoPoint("Copiar cubicación entre partidas");
                var result = services.Cubicacion.CloneItemCubicacion(
                    Cubicacion,
                    src.Id,
                    dst.Id,
                    qtyHeadersByItem,
                    CubicacionCellComments,
                    new CubicacionCloneOptions(replaceCheck.Checked, copyHeadersCheck.Checked, copyCommentsCheck.Checked));

                currentItemId = dst.Id;
                MarkProjectDirty("cubicacion", "qty_headers", "project_info");
                RefreshCubicacionAfterClone(dst.Id);
                status.Text = $"Cubicación copiada: {result.RowsCopied:N0} línea(s) hacia {dst.Item}.";
                dlg.DialogResult = DialogResult.OK;
            };
            footer.Controls.Add(clone);
            footer.Controls.Add(cancel);
            root.Controls.Add(footer, 0, 3);

            dlg.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Copiar cubicación entre partidas", showUser: true);
        }
    }

    private ComboBox MakePartidaCloneCombo(IReadOnlyList<ItemizadoRow> partidas)
    {
        var combo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.BodySmall(),
            Margin = AppTheme.Pad(0, 3, 0, 3)
        };

        foreach (var item in partidas)
        {
            combo.Items.Add(new PartidaCloneComboItem
            {
                Item = item,
                CubicacionRows = CountCubicacionRows(item.Id)
            });
        }

        return combo;
    }

    private void AddCloneDialogLabel(TableLayoutPanel form, string text, int row)
    {
        form.Controls.Add(new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(0, 0, AppTheme.SpaceMD, 0)
        }, 0, row);
    }

    private int CountCubicacionRows(string itemId)
    {
        return Cubicacion.Count(x => string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase) &&
            (!string.IsNullOrWhiteSpace(x.Codigo) || x.Cantidad != 0m || (x.QtyExpressions != null && x.QtyExpressions.Any(v => !string.IsNullOrWhiteSpace(v)))));
    }

    private void SelectCloneComboItem(ComboBox combo, string itemId)
    {
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is PartidaCloneComboItem item && string.Equals(item.Item.Id, itemId, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }

        if (combo.Items.Count > 0 && combo.SelectedIndex < 0)
            combo.SelectedIndex = 0;
    }

    private void SelectFirstDifferentCloneTarget(ComboBox sourceCombo, ComboBox targetCombo)
    {
        string sourceId = (sourceCombo.SelectedItem as PartidaCloneComboItem)?.Item.Id ?? "";
        if (targetCombo.SelectedItem is PartidaCloneComboItem current && !string.Equals(current.Item.Id, sourceId, StringComparison.OrdinalIgnoreCase))
            return;

        for (int i = 0; i < targetCombo.Items.Count; i++)
        {
            if (targetCombo.Items[i] is PartidaCloneComboItem item && !string.Equals(item.Item.Id, sourceId, StringComparison.OrdinalIgnoreCase))
            {
                targetCombo.SelectedIndex = i;
                return;
            }
        }
    }

    private string FindSuggestedCloneTargetId(string sourceItemId, IReadOnlyList<ItemizadoRow> partidas)
    {
        var source = partidas.FirstOrDefault(x => string.Equals(x.Id, sourceItemId, StringComparison.OrdinalIgnoreCase));
        if (source == null) return "";

        string sourceKey = NormalizeCloneSimilarityText(source.Descripcion);
        var sourceTokens = sourceKey.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var candidate = partidas
            .Where(x => !string.Equals(x.Id, sourceItemId, StringComparison.OrdinalIgnoreCase))
            .Select(x => new
            {
                Item = x,
                Score = CloneSimilarityScore(sourceTokens, NormalizeCloneSimilarityText(x.Descripcion), source.Item, x.Item),
                Rows = CountCubicacionRows(x.Id)
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Rows)
            .ThenBy(x => x.Item.Item, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(x => x.Score > 0);

        return candidate?.Item.Id ?? "";
    }

    private static int CloneSimilarityScore(HashSet<string> sourceTokens, string candidateText, string sourceItem, string candidateItem)
    {
        if (sourceTokens.Count == 0 || string.IsNullOrWhiteSpace(candidateText)) return 0;

        int score = candidateText.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(sourceTokens.Contains);
        string sourcePrefix = Regex.Replace(sourceItem ?? "", @"\d+$", "");
        string candidatePrefix = Regex.Replace(candidateItem ?? "", @"\d+$", "");
        if (!string.IsNullOrWhiteSpace(sourcePrefix) && string.Equals(sourcePrefix, candidatePrefix, StringComparison.OrdinalIgnoreCase))
            score += 2;
        return score;
    }

    private static string NormalizeCloneSimilarityText(string? value)
    {
        string text = Regex.Replace(value ?? "", @"\d+", " ").ToUpperInvariant();
        text = Regex.Replace(text, @"[^A-ZÁÉÍÓÚÜÑ]+", " ");
        var stop = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DE", "DEL", "LA", "EL", "LOS", "LAS", "Y", "EN", "A", "PARA", "POR", "CON", "SIN", "NRO", "NO"
        };

        return string.Join(" ", text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(x => x.Length > 2 && !stop.Contains(x)));
    }

    private void RefreshCubicacionAfterClone(string targetItemId)
    {
        LoadPartidasCubicacionGrid();
        if (gridPartidas != null && gridPartidas.Columns.Contains("Id"))
            SelectGridRowByCellValue(gridPartidas, "Id", targetItemId, "Descripcion");
        LoadCubicacionGrids();
        RefreshCubicacionCompletionIndicators();
        UpdateHeaderBreadcrumbText();
    }
}

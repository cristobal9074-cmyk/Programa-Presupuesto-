using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    private void InstallCubicacionCommentHandlers()
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;

        gridFixed.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && IsQtyGridColumn(e.ColumnIndex))
                ShowCubicacionCellCommentDialog(e.RowIndex, QtyOffsetFromGlobal(e.ColumnIndex));
        };

        gridFixed.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (!IsQtyGridColumn(e.ColumnIndex)) return;
            if (!HasCubicacionCellComment(e.RowIndex, QtyOffsetFromGlobal(e.ColumnIndex))) return;

            e.Paint(e.ClipBounds, e.PaintParts);
            var points = new[]
            {
                new Point(e.CellBounds.Right - 12, e.CellBounds.Top + 1),
                new Point(e.CellBounds.Right - 1, e.CellBounds.Top + 1),
                new Point(e.CellBounds.Right - 1, e.CellBounds.Top + 12)
            };
            if (e.Graphics == null) return;
            using var brush = new SolidBrush(AppTheme.Orange);
            e.Graphics.FillPolygon(brush, points);
            e.Handled = true;
        };

        gridFixed.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || !IsQtyGridColumn(e.ColumnIndex)) return;
            var comment = GetCubicacionCellComment(e.RowIndex, QtyOffsetFromGlobal(e.ColumnIndex));
            if (comment != null)
                e.ToolTipText = $"Comentario{(comment.IsResolved ? " (resuelto)" : "")}:\n{comment.Comment}\n\n{comment.Author} · {comment.UpdatedAt:g}";
        };
    }

    private void ShowCubicacionCellCommentDialog(int row, int col)
    {
        try
        {
            int absoluteRow = ToAbsoluteCubicacionRowIndex(row);
            string key = CubicacionCommentKey(row, col);
            var existing = CubicacionCellComments.FirstOrDefault(x => string.Equals(CubicacionCommentKey(x), key, StringComparison.OrdinalIgnoreCase));

            using var dlg = new Form
            {
                Text = "Comentario de cubicación",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(560, 360),
                MinimumSize = new Size(480, 300),
                BackColor = AppTheme.Panel
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = AppTheme.Pad(AppTheme.SpaceMD),
                BackColor = AppTheme.Panel
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            dlg.Controls.Add(root);

            string headerText = $"Partida {CurrentPartidaLabel()} · fila {absoluteRow + 1:N0} · {DefaultQtyHeaderLabel(col)}";
            root.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = headerText,
                Font = AppTheme.Fonts.Body(FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                BackColor = AppTheme.Panel,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            var meta = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = AppTheme.Panel, WrapContents = false };
            var chkResolved = new CheckBox
            {
                Text = "Resuelto",
                Checked = existing?.IsResolved == true,
                AutoSize = true,
                ForeColor = AppTheme.TextDark,
                BackColor = AppTheme.Panel,
                Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
                Margin = AppTheme.Pad(0, 6, 18, 0)
            };
            meta.Controls.Add(chkResolved);
            root.Controls.Add(meta, 0, 1);

            var txt = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                Font = AppTheme.Fonts.Body(),
                Text = existing?.Comment ?? "",
                BackColor = AppTheme.PanelSoft,
                ForeColor = AppTheme.TextDark
            };
            root.Controls.Add(txt, 0, 2);

            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
            var save = ActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 100);
            var delete = ActionButton("Eliminar", AppTheme.Panel, AppTheme.Red, 100);
            var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 100);
            cancel.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;
            delete.Click += (_, _) =>
            {
                CubicacionCellComments.RemoveAll(x => string.Equals(CubicacionCommentKey(x), key, StringComparison.OrdinalIgnoreCase));
                MarkProjectDirty("project_info");
                gridFixed.Invalidate();
                dlg.DialogResult = DialogResult.OK;
            };
            save.Click += (_, _) =>
            {
                string commentText = txt.Text.Trim();
                if (string.IsNullOrWhiteSpace(commentText))
                {
                    CubicacionCellComments.RemoveAll(x => string.Equals(CubicacionCommentKey(x), key, StringComparison.OrdinalIgnoreCase));
                }
                else if (existing == null)
                {
                    CubicacionCellComments.Add(new CubicacionCellCommentRow
                    {
                        ItemId = currentItemId,
                        VisualRow = absoluteRow,
                        ColumnKey = $"Q{col + 1}",
                        Comment = commentText,
                        Author = UserDisplayName(),
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now,
                        IsResolved = chkResolved.Checked,
                        ResolvedAt = chkResolved.Checked ? DateTime.Now : null,
                        ResolvedBy = chkResolved.Checked ? UserDisplayName() : ""
                    });
                }
                else
                {
                    existing.Comment = commentText;
                    existing.Author = UserDisplayName();
                    existing.UpdatedAt = DateTime.Now;
                    existing.IsResolved = chkResolved.Checked;
                    existing.ResolvedAt = chkResolved.Checked ? DateTime.Now : null;
                    existing.ResolvedBy = chkResolved.Checked ? UserDisplayName() : "";
                }

                MarkProjectDirty("project_info");
                gridFixed.Invalidate();
                status.Text = "Comentario de cubicación guardado.";
                dlg.DialogResult = DialogResult.OK;
            };

            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            footer.Controls.Add(delete);
            root.Controls.Add(footer, 0, 3);

            dlg.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Comentario de cubicación", showUser: true);
        }
    }

    private bool HasCubicacionCellComment(int row, int col) => GetCubicacionCellComment(row, col) != null;

    private CubicacionCellCommentRow? GetCubicacionCellComment(int row, int col)
    {
        string key = CubicacionCommentKey(row, col);
        return CubicacionCellComments.FirstOrDefault(x => string.Equals(CubicacionCommentKey(x), key, StringComparison.OrdinalIgnoreCase));
    }

    private string CubicacionCommentKey(int row, int col)
    {
        int absoluteRow = ToAbsoluteCubicacionRowIndex(row);
        return $"{currentItemId}|{absoluteRow}|Q{col + 1}";
    }

    private static string CubicacionCommentKey(CubicacionCellCommentRow comment) => $"{comment.ItemId}|{comment.VisualRow}|{comment.ColumnKey}";

    private string CurrentPartidaLabel()
    {
        var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase));
        return item == null ? "sin partida" : $"{item.Item} {item.Descripcion}".Trim();
    }
}

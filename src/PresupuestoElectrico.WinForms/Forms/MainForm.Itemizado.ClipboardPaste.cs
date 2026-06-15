using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Pegado inteligente de itemizado desde portapapeles.
/// La lógica de parseo vive en PegarItemizadoUseCase (Application).
/// Este archivo sólo maneja el diálogo de preview y la integración con la grilla.
/// </summary>
public sealed partial class MainForm
{
    private readonly PegarItemizadoUseCase _pegarItemizadoUseCase = new();

    // ─── Entrada pública (botón "Pegar" y Ctrl+V) ────────────────────────

    private void PasteItemizadoFromClipboard()
    {
        try
        {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(text)) return;

            var result = _pegarItemizadoUseCase.Execute(text);
            if (result.Rows.Count == 0)
            {
                ShowToast("Pegar itemizado", "No se encontraron partidas en el portapapeles.", ToastKind.Warning);
                return;
            }

            if (!ShowItemizadoClipboardPreview(result)) return;

            if (Itemizado.Count > 0)
            {
                var resp = MessageBox.Show(
                    $"Esto reemplazará el itemizado actual ({Itemizado.Count} partidas) y borrará la cubicación asociada.\n\n¿Continuar?",
                    "Pegar itemizado",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (resp != DialogResult.Yes) return;
            }

            PushUndoPoint("Pegar itemizado desde portapapeles");
            Itemizado.Clear();
            Cubicacion.Clear();
            qtyHeadersByItem.Clear();
            Itemizado.AddRange(result.Rows);
            MarkProjectDirty("itemizado", "cubicacion", "qty_headers");
            LoadItemizadoGrid();

            int partidas = result.Rows.Count(r => !r.EsTitulo);
            int titulos  = result.Rows.Count(r => r.EsTitulo);
            string detail = titulos > 0
                ? $"{partidas} partidas · {titulos} títulos"
                : $"{partidas} partidas";
            status.Text = $"Itemizado pegado: {detail}.";
            ShowToast("Itemizado pegado", detail, ToastKind.Success);

            Navigate("Cubicacion");
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Pegar itemizado desde portapapeles", showUser: true);
        }
    }

    // ─── Preview dialog ───────────────────────────────────────────────────

    private bool ShowItemizadoClipboardPreview(PegarItemizadoResult result)
    {
        int partidas = result.Rows.Count(r => !r.EsTitulo);
        int titulos  = result.Rows.Count(r => r.EsTitulo);

        using var form = new Form
        {
            Text = "Pegar itemizado desde portapapeles",
            Size = new Size(780, 520),
            MinimumSize = new Size(640, 420),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            BackColor = AppTheme.Bg,
            Font = AppTheme.Fonts.Table()
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        form.Controls.Add(root);

        // ── Encabezado ──────────────────────────────────────────────────
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        header.Paint += (_, e) => AppTheme.DrawElevatedCard(e.Graphics,
            new Rectangle(0, 0, header.Width - 1, header.Height - 1),
            AppTheme.Radius.Md, AppTheme.Elevation.Card, AppTheme.Panel, AppTheme.Border);
        root.Controls.Add(header, 0, 0);

        string summaryText = titulos > 0
            ? $"{partidas} partidas y {titulos} títulos detectados"
            : $"{partidas} partidas detectadas";
        if (!string.IsNullOrWhiteSpace(result.Warning))
            summaryText += $"  ⚠ {result.Warning}";

        var lblSummary = new Label
        {
            Text = summaryText,
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(14, 0, 0, 0),
            BackColor = Color.Transparent
        };
        var lblMap = new Label
        {
            Text = result.ColumnMap,
            Dock = DockStyle.Top,
            Height = 22,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(14, 0, 0, 0),
            BackColor = Color.Transparent
        };
        header.Controls.Add(lblMap);
        header.Controls.Add(lblSummary);
        lblSummary.BringToFront();

        // ── Nota de truncado ─────────────────────────────────────────────
        var lblNote = new Label
        {
            Dock = DockStyle.Fill,
            Text = result.Rows.Count > 12
                ? $"Previsualización de las primeras 12 filas (total: {result.Rows.Count})"
                : "Previsualización completa",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(2, 4, 0, 0)
        };
        root.Controls.Add(lblNote, 0, 1);

        // ── Grilla de preview ────────────────────────────────────────────
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            ReadOnly = true,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 32,
            RowTemplate = { Height = 28 },
            EnableHeadersVisualStyles = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        grid.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
        grid.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        grid.GridColor = AppTheme.BorderSoft;

        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Item",   HeaderText = "ÍTEM",         Width = 90 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Desc",   HeaderText = "DESCRIPCIÓN",  FillWeight = 100, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Unidad", HeaderText = "UD",           Width = 58 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Tipo",   HeaderText = "TIPO",         Width = 72 });

        foreach (var row in result.Rows.Take(12))
        {
            int r = grid.Rows.Add(row.Item, row.Descripcion, row.Unidad, row.EsTitulo ? "Título" : "Partida");
            if (row.EsTitulo)
            {
                grid.Rows[r].DefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
                grid.Rows[r].DefaultCellStyle.ForeColor = AppTheme.Navy;
                grid.Rows[r].DefaultCellStyle.Font = AppTheme.Fonts.Table(FontStyle.Bold);
            }
        }
        root.Controls.Add(grid, 0, 2);

        // ── Botones ──────────────────────────────────────────────────────
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(0, 6, 0, 0)
        };
        root.Controls.Add(buttons, 0, 3);

        var btnCancel = new Button
        {
            Text = "Cancelar",
            Width = 100,
            Height = 34,
            DialogResult = DialogResult.Cancel,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Panel,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(6, 0, 0, 0)
        };
        btnCancel.FlatAppearance.BorderColor = AppTheme.Border;

        var btnImport = new Button
        {
            Text = $"Importar {partidas} partida{(partidas != 1 ? "s" : "")}",
            Width = 180,
            Height = 34,
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
            BackColor = AppTheme.Blue,
            ForeColor = Color.White,
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            Margin = AppTheme.Pad(6, 0, 0, 0)
        };
        btnImport.FlatAppearance.BorderColor = AppTheme.Blue;

        buttons.Controls.Add(btnCancel);
        buttons.Controls.Add(btnImport);
        form.AcceptButton = btnImport;
        form.CancelButton = btnCancel;

        return form.ShowDialog(this) == DialogResult.OK;
    }

    // ─── Hook Ctrl+V en la grilla ────────────────────────────────────────

    internal void InstallItemizadoSmartPasteHook()
    {
        if (gridItemizado == null) return;

        Action afterCellPaste = () =>
        {
            SaveItemizadoFromGrid();
            MarkProjectDirty("itemizado");
        };

        gridItemizado.KeyDown += (_, e) =>
        {
            if (!e.Control || e.KeyCode != Keys.V) return;
            if (gridItemizado.IsCurrentCellInEditMode) return;

            try
            {
                if (!Clipboard.ContainsText()) return;
                string text = Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(text)) return;

                var lines = PegarItemizadoUseCase.ParseTable(text);
                bool isMultiRow = lines.Count > 1;

                if (!isMultiRow)
                {
                    if (DoCellPaste(gridItemizado, text, afterCellPaste))
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                    }
                    return;
                }

                if (Itemizado.Count == 0)
                {
                    PasteItemizadoFromClipboard();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }

                // Grilla con datos + multi-fila: preguntar
                using var prompt = new Form
                {
                    Text = "Pegar itemizado",
                    Size = new Size(400, 160),
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    StartPosition = FormStartPosition.CenterParent,
                    MaximizeBox = false, MinimizeBox = false,
                    BackColor = AppTheme.Bg,
                    Font = AppTheme.Fonts.Table()
                };
                var lbl = new Label
                {
                    Text = "El portapapeles contiene varias filas.\n¿Importar como nuevo itemizado o pegar en celdas?",
                    Dock = DockStyle.Top, Height = 60,
                    Padding = AppTheme.Pad(16, 14, 16, 0),
                    ForeColor = AppTheme.TextDark
                };
                var flow = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom, Height = 50,
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = AppTheme.Pad(12, 8, 12, 0),
                    BackColor = AppTheme.Bg
                };
                var btnCell  = new Button { Text = "Pegar en celdas", Width = 130, Height = 34, DialogResult = DialogResult.No,  FlatStyle = FlatStyle.Flat, BackColor = AppTheme.Panel, ForeColor = AppTheme.Navy };
                var btnTable = new Button { Text = "Importar tabla",  Width = 130, Height = 34, DialogResult = DialogResult.Yes, FlatStyle = FlatStyle.Flat, BackColor = AppTheme.Blue,  ForeColor = Color.White };
                btnCell.FlatAppearance.BorderColor  = AppTheme.Border;
                btnTable.FlatAppearance.BorderColor = AppTheme.Blue;
                flow.Controls.Add(btnCell);
                flow.Controls.Add(btnTable);
                prompt.Controls.Add(lbl);
                prompt.Controls.Add(flow);
                prompt.AcceptButton = btnTable;
                prompt.CancelButton = btnCell;

                var answer = prompt.ShowDialog(this);
                if (answer == DialogResult.Yes)
                    PasteItemizadoFromClipboard();
                else
                    DoCellPaste(gridItemizado, text, afterCellPaste);

                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            catch (Exception ex)
            {
                ReportHandledException(ex, "Pegar itemizado inteligente", showUser: true);
            }
        };
    }
}

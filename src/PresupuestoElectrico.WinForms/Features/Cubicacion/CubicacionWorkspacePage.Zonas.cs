using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    // ─────────────────────────────────────────────────────────────────────────
    // Zonas del proyecto: las zonas son entidades globales que se definen una
    // vez y se aplican a todas las partidas. Cada ZonaProyecto mapea
    // posicionalmente a QtyExpressions[i] en CubicacionRow.
    //
    // Migración: proyectos formato ≤5 tenían etiquetas por partida en
    // QtyHeadersByItem. MigrateQtyHeadersToZonas() promueve el conjunto
    // más amplio de etiquetas encontrado a zonas globales.
    // ─────────────────────────────────────────────────────────────────────────

    internal void MigrateQtyHeadersToZonas()
    {
        // Encontrar el conjunto de etiquetas más completo entre todas las partidas.
        string[]? bestHeaders = null;
        int bestNonEmpty = 0;

        foreach (var kv in qtyHeadersByItem)
        {
            if (kv.Value == null) continue;
            int nonEmpty = kv.Value.Count(v => !string.IsNullOrWhiteSpace(v));
            if (nonEmpty > bestNonEmpty)
            {
                bestNonEmpty = nonEmpty;
                bestHeaders = kv.Value;
            }
        }

        if (bestHeaders != null && bestNonEmpty > 0)
        {
            for (int i = 0; i < Math.Min(bestHeaders.Length, QtyColumnCount); i++)
            {
                string label = string.IsNullOrWhiteSpace(bestHeaders[i])
                    ? $"Zona {i + 1}"
                    : bestHeaders[i];
                ZonasProyecto.Add(new ZonaProyecto { Nombre = label, Orden = i, Activa = true });
            }
        }
        else
        {
            // Sin datos previos: crear 5 zonas por defecto.
            for (int i = 0; i < 5; i++)
                ZonasProyecto.Add(new ZonaProyecto { Nombre = $"Zona {i + 1}", Orden = i, Activa = true });
        }
    }

    private int ActiveZoneCount => Math.Max(1, Math.Min(QtyColumnCount, ZonasProyecto.Count(z => z.Activa)));

    private string GetZonaNombre(int zoneOffset)
    {
        var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        if (zoneOffset >= 0 && zoneOffset < activas.Count)
            return activas[zoneOffset].Nombre;
        return $"Zona {zoneOffset + 1}";
    }

    private void ShowZonasProyectoDialog()
    {
        using var dlg = new Form
        {
            Text = "Zonas del proyecto",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(520, 500),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        dlg.Controls.Add(root);

        // Cabecera
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 0, 0, 8)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.Controls.Add(header, 0, 0);

        var lblInfo = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Las zonas se aplican a todas las partidas del proyecto.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.Controls.Add(lblInfo, 0, 0);

        // Lista de zonas — declarada antes del closure de btnGenerar
        var lstZonas = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Body(),
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            BorderStyle = BorderStyle.FixedSingle,
            SelectionMode = SelectionMode.One
        };
        RefreshZonasListBox(lstZonas);
        root.Controls.Add(lstZonas, 0, 1);

        var btnGenerar = ActionButton("⚡ Generar por pisos", AppTheme.Blue, AppTheme.OnPrimary, 160);
        btnGenerar.Margin = AppTheme.Pad(0, 6, 0, 6);
        btnGenerar.Click += (_, _) =>
        {
            dlg.Hide();
            ShowGenerarZonasPorPisosDialog();
            dlg.Show();
            RefreshZonasListBox(lstZonas);
        };
        header.Controls.Add(btnGenerar, 1, 0);

        // Barra de edición
        var editBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0, 4, 0, 4)
        };
        editBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        editBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
        editBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        editBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        root.Controls.Add(editBar, 0, 2);

        var txtNombre = new TextBox
        {
            Dock = DockStyle.Fill,
            Font = AppTheme.Fonts.Body(),
            BackColor = AppTheme.PanelSoft,
            ForeColor = AppTheme.TextDark,
            PlaceholderText = "Nombre de la zona..."
        };
        editBar.Controls.Add(txtNombre, 0, 0);

        var btnAgregar = ActionButton("+ Agregar", AppTheme.Navy, AppTheme.OnPrimary, 100);
        btnAgregar.Margin = AppTheme.Pad(4, 6, 0, 6);
        editBar.Controls.Add(btnAgregar, 1, 0);

        var btnRenombrar = ActionButton("Renombrar", AppTheme.Panel, AppTheme.Navy, 94);
        btnRenombrar.Margin = AppTheme.Pad(4, 6, 0, 6);
        editBar.Controls.Add(btnRenombrar, 2, 0);

        var btnEliminar = ActionButton("Eliminar", AppTheme.Red, AppTheme.OnPrimary, 94);
        btnEliminar.Margin = AppTheme.Pad(4, 6, 0, 6);
        editBar.Controls.Add(btnEliminar, 3, 0);

        // Botones finales
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel,
            Margin = AppTheme.Pad(0)
        };
        root.Controls.Add(footer, 0, 3);

        var btnCerrar = ActionButton("Cerrar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        btnCerrar.Margin = AppTheme.Pad(0, 6, 0, 6);
        btnCerrar.Click += (_, _) => dlg.Close();
        footer.Controls.Add(btnCerrar);

        // Rellenar nombre al seleccionar
        lstZonas.SelectedIndexChanged += (_, _) =>
        {
            int idx = lstZonas.SelectedIndex;
            var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
            if (idx >= 0 && idx < activas.Count)
                txtNombre.Text = activas[idx].Nombre;
        };

        btnAgregar.Click += (_, _) =>
        {
            string nombre = txtNombre.Text.Trim();
            if (string.IsNullOrWhiteSpace(nombre)) return;
            if (ZonasProyecto.Count(z => z.Activa) >= CubicacionZoneLimits.RecommendedMaxZones)
            {
                ShowToast("Límite alcanzado", $"El máximo recomendado es {CubicacionZoneLimits.RecommendedMaxZones} zonas activas.", ToastKind.Warning);
                return;
            }
            PushUndoPoint("Agregar zona al proyecto", captureUiState: false);
            int orden = ZonasProyecto.Count == 0 ? 0 : ZonasProyecto.Max(z => z.Orden) + 1;
            ZonasProyecto.Add(new ZonaProyecto { Nombre = nombre, Orden = orden, Activa = true });
            MarkProjectDirty("zonas");
            RefreshZonasListBox(lstZonas);
            txtNombre.Clear();
            ApplyZonasToGrid();
        };

        btnRenombrar.Click += (_, _) =>
        {
            int idx = lstZonas.SelectedIndex;
            var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
            if (idx < 0 || idx >= activas.Count) return;
            string nombre = txtNombre.Text.Trim();
            if (string.IsNullOrWhiteSpace(nombre)) return;
            PushUndoPoint("Renombrar zona", captureUiState: false);
            activas[idx].Nombre = nombre;
            MarkProjectDirty("zonas");
            RefreshZonasListBox(lstZonas);
            ApplyZonasToGrid();
        };

        btnEliminar.Click += (_, _) =>
        {
            int idx = lstZonas.SelectedIndex;
            var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
            if (idx < 0 || idx >= activas.Count) return;
            if (activas.Count <= 1)
            {
                ShowToast("Mínimo 1 zona", "El proyecto debe tener al menos una zona activa.", ToastKind.Warning);
                return;
            }
            var confirm = MessageBox.Show(
                $"¿Eliminar la zona \"{activas[idx].Nombre}\"?\nLas cantidades ingresadas en esta columna se perderán.",
                "Eliminar zona",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
            PushUndoPoint("Eliminar zona", captureUiState: false);
            ZonasProyecto.Remove(activas[idx]);
            ReindexZonas();
            MarkProjectDirty("zonas");
            RefreshZonasListBox(lstZonas);
            ApplyZonasToGrid();
        };

        dlg.ShowDialog(this);
    }

    private void RefreshZonasListBox(ListBox lst)
    {
        lst.Items.Clear();
        var activas = ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden).ToList();
        foreach (var z in activas)
            lst.Items.Add(z.Nombre);
    }

    private void ReindexZonas()
    {
        int orden = 0;
        foreach (var z in ZonasProyecto.Where(z => z.Activa).OrderBy(z => z.Orden))
            z.Orden = orden++;
    }

    private void ShowGenerarZonasPorPisosDialog()
    {
        using var dlg = new Form
        {
            Text = "Generar zonas por pisos",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(400, 320),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceMD)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dlg.Controls.Add(root);

        TextBox AddRow(string label, string value, int row)
        {
            root.Controls.Add(new Label
            {
                Dock = DockStyle.Fill,
                Text = label,
                ForeColor = AppTheme.Muted,
                Font = AppTheme.Fonts.BodySmall(),
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, row);
            var txt = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = value,
                Font = AppTheme.Fonts.Body(),
                BackColor = AppTheme.PanelSoft
            };
            root.Controls.Add(txt, 1, row);
            return txt;
        }

        var txtPisos = AddRow("Número de pisos:", "5", 0);
        var txtPrefijo = AddRow("Prefijo:", "Piso ", 1);
        var txtSectores = AddRow("Sectores por piso\n(0 = sin sectores):", "0", 2);
        var txtLetrasSectores = AddRow("Letras de sector:", "A,B,C,D,E", 3);

        var btnFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel
        };
        root.SetColumnSpan(btnFlow, 2);
        root.Controls.Add(btnFlow, 0, 4);

        var btnGenerar = ActionButton("Generar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var btnCancelar = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        btnGenerar.Margin = AppTheme.Pad(4, 6, 0, 6);
        btnCancelar.Margin = AppTheme.Pad(0, 6, 0, 6);
        btnFlow.Controls.Add(btnGenerar);
        btnFlow.Controls.Add(btnCancelar);

        btnCancelar.Click += (_, _) => dlg.DialogResult = DialogResult.Cancel;

        btnGenerar.Click += (_, _) =>
        {
            if (!int.TryParse(txtPisos.Text.Trim(), out int pisos) || pisos < 1 || pisos > 200)
            {
                ShowToast("Número de pisos inválido", "Ingresa un número entre 1 y 200.", ToastKind.Warning);
                return;
            }
            if (!int.TryParse(txtSectores.Text.Trim(), out int sectores) || sectores < 0 || sectores > 26)
            {
                ShowToast("Sectores inválido", "Ingresa un número entre 0 y 26.", ToastKind.Warning);
                return;
            }

            string prefijo = txtPrefijo.Text.Trim();
            if (string.IsNullOrWhiteSpace(prefijo)) prefijo = "Piso ";

            string[] letras = txtLetrasSectores.Text
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToArray();
            if (letras.Length == 0) letras = new[] { "A", "B", "C", "D", "E", "F" };

            var nuevasZonas = new List<string>();
            for (int p = 1; p <= pisos; p++)
            {
                if (sectores == 0)
                {
                    nuevasZonas.Add($"{prefijo}{p}");
                }
                else
                {
                    for (int s = 0; s < sectores && s < letras.Length; s++)
                        nuevasZonas.Add($"{prefijo}{p} {letras[s]}");
                }
            }

            if (nuevasZonas.Count > CubicacionZoneLimits.RecommendedMaxZones)
            {
                ShowToast("Demasiadas zonas", $"La combinación genera {nuevasZonas.Count} zonas. El máximo recomendado es {CubicacionZoneLimits.RecommendedMaxZones}.", ToastKind.Warning);
                return;
            }

            PushUndoPoint("Generar zonas por pisos", captureUiState: false);
            ZonasProyecto.Clear();
            for (int i = 0; i < nuevasZonas.Count; i++)
                ZonasProyecto.Add(new ZonaProyecto { Nombre = nuevasZonas[i], Orden = i, Activa = true });

            MarkProjectDirty("zonas");
            ApplyZonasToGrid();
            dlg.DialogResult = DialogResult.OK;
        };

        dlg.AcceptButton = btnGenerar;
        dlg.CancelButton = btnCancelar;
        dlg.ShowDialog(this);
    }

    // Reconstruye las columnas de zona en la grilla cuando cambia ZonasProyecto.
    private void ApplyZonasToGrid()
    {
        if (gridFixed == null || gridFixed.IsDisposed) return;
        LoadCubicacionGrids();
        LoadQtyHeaderValues();
        ApplyCubicacionZoneVisibility();
        UpdateCubicacionFormulaBar();
    }
}

using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

partial class CubicacionWorkspacePage
{
    internal void ShowCopyQtyZoneDialog()
    {
        if (string.IsNullOrWhiteSpace(currentItemId))
        {
            ShowToast("Selecciona una partida", "Para hacer acarreo primero debes seleccionar una partida origen.", ToastKind.Warning);
            return;
        }

        SaveCubicacionFromGrids();
        var sourceRows = services.Cubicacion.GetRowsForItem(Cubicacion, currentItemId)
            .Where(x => x.QtyExpressions != null && x.QtyExpressions.Any(v => !string.IsNullOrWhiteSpace(v)))
            .ToList();
        if (sourceRows.Count == 0)
        {
            ShowToast("Sin cantidades para acarrear", "La partida actual no tiene expresiones de zona guardadas.", ToastKind.Warning);
            return;
        }

        var targetItems = Itemizado.Where(x => !x.EsTitulo && !string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase)).ToList();
        if (targetItems.Count == 0)
        {
            ShowToast("No hay destino", "Crea otra partida para copiar la zona seleccionada.", ToastKind.Warning);
            return;
        }

        using var form = new Form
        {
            Text = "Acarreo de zona entre partidas",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(620, 360),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        form.Controls.Add(layout);

        var info = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Copia una columna/zona de cantidades desde la partida actual hacia otra partida. Mantiene los materiales por fila cuando ya existen y recalcula el total.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.SetColumnSpan(info, 2);
        layout.Controls.Add(info, 0, 0);

        var headers = GetQtyHeadersForItemId(currentItemId);
        var cboZone = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        for (int i = 0; i < QtyColumnCount; i++)
            cboZone.Items.Add($"{i + 1}. {headers[i]}");
        cboZone.SelectedIndex = Math.Min(QtyColumnCount - 1, QtyOffsetOrZero(gridFixed?.CurrentCell?.ColumnIndex ?? -1));

        var cboTarget = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        foreach (var item in targetItems)
            cboTarget.Items.Add(new ComboItem(item.Id, $"{item.Item} · {item.Descripcion}"));
        if (cboTarget.Items.Count > 0) cboTarget.SelectedIndex = 0;

        var chkReplace = new CheckBox
        {
            Dock = DockStyle.Fill,
            Text = "Reemplazar la zona destino si ya tiene datos",
            Checked = true,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        };

        AddDialogLabel(layout, "Zona origen", 0, 1);
        layout.Controls.Add(cboZone, 1, 1);
        AddDialogLabel(layout, "Partida destino", 0, 2);
        layout.Controls.Add(cboTarget, 1, 2);
        layout.Controls.Add(chkReplace, 1, 3);

        var preview = new Label
        {
            Dock = DockStyle.Fill,
            Text = $"Origen: {CurrentPartidaLabel()}\nFilas con cantidad: {sourceRows.Count:N0}\nConsejo: usa esto para acarrear una zona/piso similar sin copiar toda la partida.",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.TopLeft,
            BackColor = AppTheme.PanelSoft,
            Padding = AppTheme.Pad(10)
        };
        layout.SetColumnSpan(preview, 2);
        layout.Controls.Add(preview, 0, 4);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Copiar zona", AppTheme.Navy, AppTheme.OnPrimary, 130);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        layout.SetColumnSpan(buttons, 2);
        layout.Controls.Add(buttons, 0, 5);

        cancel.Click += (_, _) => form.Close();
        ok.Click += (_, _) =>
        {
            if (cboTarget.SelectedItem is not ComboItem target) return;
            int zoneIndex = Math.Max(0, cboZone.SelectedIndex);
            var result = CopyQtyZoneToItem(currentItemId, target.Value, zoneIndex, chkReplace.Checked);
            form.Close();
            LoadCubicacionGrids();
            ShowToast("Acarreo completado", $"Zona {zoneIndex + 1} copiada a {result.TargetLabel}. Filas actualizadas: {result.RowsTouched:N0}.", ToastKind.Success);
        };

        form.ShowDialog(this);
    }

    private (int RowsTouched, string TargetLabel) CopyQtyZoneToItem(string sourceItemId, string targetItemId, int zoneIndex, bool replaceExisting)
    {
        var sourceRows = services.Cubicacion.GetRowsForItem(Cubicacion, sourceItemId);
        int touched = 0;
        for (int i = 0; i < sourceRows.Count; i++)
        {
            var source = sourceRows[i];
            var expressions = NormalizeQtyExpressions(source.QtyExpressions);
            if (zoneIndex >= expressions.Length || string.IsNullOrWhiteSpace(expressions[zoneIndex])) continue;

            var target = services.Cubicacion.GetOrCreateVisualRow(Cubicacion, targetItemId, i);
            if (string.IsNullOrWhiteSpace(target.Codigo))
            {
                target.Tipo = source.Tipo;
                target.Codigo = source.Codigo;
                target.Descripcion = source.Descripcion;
                target.Unidad = source.Unidad;
                target.MatUf = source.MatUf;
                target.MoUf = source.MoUf;
                target.Area = source.Area;
            }

            var targetExpressions = NormalizeQtyExpressions(target.QtyExpressions);
            if (replaceExisting || string.IsNullOrWhiteSpace(targetExpressions[zoneIndex]))
            {
                targetExpressions[zoneIndex] = expressions[zoneIndex];
                target.QtyExpressions = TrimQtyExpressions(targetExpressions);
                target.Cantidad = EvaluateStoredQtyExpressions(target);
                touched++;
            }
        }

        if (qtyHeadersByItem.TryGetValue(sourceItemId, out var sourceHeaders) && sourceHeaders.Length > zoneIndex)
        {
            var targetHeaders = GetQtyHeadersForItemId(targetItemId);
            targetHeaders[zoneIndex] = sourceHeaders[zoneIndex];
            qtyHeadersByItem[targetItemId] = targetHeaders;
        }

        MarkProjectDirty("cubicacion");
        RefreshCubicacionCompletionIndicators();
        string label = Itemizado.FirstOrDefault(x => x.Id == targetItemId)?.Item ?? "destino";
        return (touched, label);
    }

    internal void ShowCubicacionRowRulesDialog()
    {
        if (string.IsNullOrWhiteSpace(currentItemId))
        {
            ShowToast("Selecciona una partida", "Primero selecciona la partida y la fila que quieres configurar.", ToastKind.Warning);
            return;
        }

        SaveCubicacionFromGrids();
        int visualRow = GetCurrentCubicacionRowIndex();
        int absoluteRow = ToAbsoluteCubicacionRowIndex(visualRow);
        var row = services.Cubicacion.GetVisualRow(Cubicacion, currentItemId, absoluteRow);
        if (row == null || string.IsNullOrWhiteSpace(row.Codigo))
        {
            ShowToast("Fila sin material", "Selecciona una fila de cubicación con código antes de editar reglas.", ToastKind.Warning);
            return;
        }

        using var form = new Form
        {
            Text = "Reglas profesionales por fila",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(620, 410),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 8,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            Margin = AppTheme.Pad(0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        for (int i = 1; i <= 6; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        form.Controls.Add(layout);

        var info = new Label
        {
            Dock = DockStyle.Fill,
            Text = $"{row.Codigo} · {row.Descripcion}\nLas celdas -1 usan la regla global del proyecto; 0 fuerza 0% en esta fila.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.SetColumnSpan(info, 2);
        layout.Controls.Add(info, 0, 0);

        var txtFormula = new TextBox { Dock = DockStyle.Fill, Text = row.TotalExpression, Font = AppTheme.Fonts.Monospace(AppTheme.FontBody) };
        var numRound = NewDecimalBox(row.RedondeoMultiplo, 0m, 100000m, 3);
        var cboRound = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        cboRound.Items.AddRange(new object[] { "Ninguno", "Arriba", "Abajo", "Cercano" });
        cboRound.SelectedItem = string.IsNullOrWhiteSpace(row.RedondeoModo) ? "Ninguno" : row.RedondeoModo;
        if (cboRound.SelectedIndex < 0) cboRound.SelectedIndex = 0;
        var numMerma = NewDecimalBox(row.MermaPctOverride, -1m, 100m, 2);
        var numHerr = NewDecimalBox(row.HerramientasPctOverride, -1m, 100m, 2);

        AddDialogLabel(layout, "Fórmula total", 0, 1);
        layout.Controls.Add(txtFormula, 1, 1);
        AddDialogLabel(layout, "Redondeo múltiplo", 0, 2);
        layout.Controls.Add(numRound, 1, 2);
        AddDialogLabel(layout, "Modo redondeo", 0, 3);
        layout.Controls.Add(cboRound, 1, 3);
        AddDialogLabel(layout, "Merma % fila", 0, 4);
        layout.Controls.Add(numMerma, 1, 4);
        AddDialogLabel(layout, "Herramientas % fila", 0, 5);
        layout.Controls.Add(numHerr, 1, 5);

        var hint = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Variables disponibles: q1, q2, zona1, zona_1 y nombres de cabecera normalizados. Ejemplo: zona_1 + zona_2 * 1.1. Para rollos de cable de 100 ML: múltiplo 100 y modo Arriba.",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.BodySmall(FontStyle.Bold),
            BackColor = AppTheme.PanelSoft,
            Padding = AppTheme.Pad(10),
            TextAlign = ContentAlignment.TopLeft
        };
        layout.SetColumnSpan(hint, 2);
        layout.Controls.Add(hint, 0, 6);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Guardar reglas", AppTheme.Navy, AppTheme.OnPrimary, 130);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        layout.SetColumnSpan(buttons, 2);
        layout.Controls.Add(buttons, 0, 7);

        cancel.Click += (_, _) => form.Close();
        ok.Click += (_, _) =>
        {
            row.TotalExpression = txtFormula.Text.Trim();
            row.RedondeoMultiplo = numRound.Value;
            row.RedondeoModo = Convert.ToString(cboRound.SelectedItem) ?? "Ninguno";
            row.MermaPctOverride = numMerma.Value;
            row.HerramientasPctOverride = numHerr.Value;
            row.Cantidad = EvaluateStoredQtyExpressions(row);
            MarkProjectDirty("cubicacion");
            InvalidateCubicacionVirtualRows(visualRow);
            LoadCubicacionGrids();
            form.Close();
            ShowToast("Reglas guardadas", $"Cantidad recalculada: {FormatQty(row.Cantidad)}", ToastKind.Success);
        };

        form.ShowDialog(this);
    }


    internal void SeedProfessionalElectricalCatalog()
    {
        var starter = new[]
        {
            StarterMaterial("PVC20", "Tubería conduit PVC 20 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", "Genérico", "PVC-20", 0m, 0m),
            StarterMaterial("PVC25", "Tubería conduit PVC 25 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", "Genérico", "PVC-25", 0m, 0m),
            StarterMaterial("PVC32", "Tubería conduit PVC 32 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", "Genérico", "PVC-32", 0m, 0m),
            StarterMaterial("PVC40", "Tubería conduit PVC 40 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", "Genérico", "PVC-40", 0m, 0m),
            StarterMaterial("EMT20", "Tubería EMT 20 mm galvanizada", "ML", "Canalización", "Conduit", "EMT", "Interior seco", "Genérico", "EMT-20", 0m, 0m),
            StarterMaterial("EMT25", "Tubería EMT 25 mm galvanizada", "ML", "Canalización", "Conduit", "EMT", "Interior seco", "Genérico", "EMT-25", 0m, 0m),
            StarterMaterial("THHN2.5-NEX", "Conductor cobre THHN 2,5 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", "Nexans", "THHN-2.5", 0m, 0m),
            StarterMaterial("THHN2.5-MAD", "Conductor cobre THHN 2,5 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", "Madeco", "THHN-2.5", 0m, 0m),
            StarterMaterial("THHN4", "Conductor cobre THHN 4 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", "Genérico", "THHN-4", 0m, 0m),
            StarterMaterial("THHN6", "Conductor cobre THHN 6 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", "Genérico", "THHN-6", 0m, 0m),
            StarterMaterial("CAJA-CH", "Caja chuqui metálica/PVC", "UN", "Canalización", "Cajas", "Derivación", "Interior", "Genérico", "CAJA-CHUQUI", 0m, 0m),
            StarterMaterial("BAN100", "Bandeja portaconductor 100 mm", "ML", "Bandejas", "Portaconductor", "Galvanizada", "Interior", "Genérico", "BAN-100", 0m, 0m),
            StarterMaterial("BAN150", "Bandeja portaconductor 150 mm", "ML", "Bandejas", "Portaconductor", "Galvanizada", "Interior", "Genérico", "BAN-150", 0m, 0m),
            StarterMaterial("TAB-12", "Tablero eléctrico 12 circuitos embutido", "UN", "Tableros", "Distribución", "Metálico", "Interior", "Genérico", "TAB-12C", 0m, 0m)
        };

        int added = 0;
        foreach (var material in starter)
        {
            if (Materiales.Any(x => string.Equals(x.Codigo, material.Codigo, StringComparison.OrdinalIgnoreCase)))
                continue;
            Materiales.Add(material);
            added++;
        }

        if (added == 0)
        {
            ShowToast("Base eléctrica ya cargada", "No se agregaron materiales porque los códigos base ya existen.", ToastKind.Info);
            return;
        }

        InvalidateMaterialSearchIndex();
        ReloadMaterialAdvancedFilterOptions(force: true);
        MarkProjectDirty("materiales");
        if (txtMaterialGridSearch != null) txtMaterialGridSearch.Text = "";
        LoadMaterialesGrid("", resetPage: true);
        ShowToast("Base eléctrica cargada", $"Se agregaron {added:N0} materiales eléctricos editables. Completa precios reales antes de ofertar.", ToastKind.Success);
    }

    private static MaterialRow StarterMaterial(
        string codigo,
        string descripcion,
        string unidad,
        string categoria,
        string subcategoria,
        string familia,
        string instalacion,
        string marca,
        string equivalencia,
        decimal matUf,
        decimal moUf)
    {
        return new MaterialRow
        {
            Codigo = codigo,
            Descripcion = descripcion,
            Unidad = unidad,
            Categoria = categoria,
            Subcategoria = subcategoria,
            Subcategoria2 = familia,
            TipoInstalacion = instalacion,
            EspecificacionTecnica = "Base eléctrica inicial editable",
            Marca = marca,
            EquivalenciaKey = equivalencia,
            MatUf = matUf,
            MoUf = moUf,
            MonedaPrecio = "UF",
            Proveedor = "Por definir",
            OrigenPrecio = "Base eléctrica Hist.",
            FechaPrecio = DateTime.Today,
            UltimaActualizacionPrecio = AppClock.Now,
            EstadoPrecio = matUf > 0m || moUf > 0m ? "OK" : "Pendiente precio"
        };
    }

    private NumericUpDown NewDecimalBox(decimal value, decimal min, decimal max, int decimals)
    {
        return new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Minimum = min,
            Maximum = max,
            DecimalPlaces = decimals,
            Increment = decimals >= 2 ? 0.25m : 1m,
            Value = Math.Min(max, Math.Max(min, value)),
            TextAlign = HorizontalAlignment.Right,
            Font = AppTheme.Fonts.Body()
        };
    }

    private void AddDialogLabel(TableLayoutPanel layout, string text, int column, int row)
    {
        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = text,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, column, row);
    }

    private sealed record ComboItem(string Value, string Text)
    {
        public override string ToString() => Text;
    }
}

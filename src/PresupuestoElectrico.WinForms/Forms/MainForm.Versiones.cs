
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private BudgetVersionData CreateBudgetVersionSnapshot()
    {
        projectModifiedAt = DateTime.Now;

        var data = new BudgetVersionData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = AppTextValidator.NormalizeText(ProjectTitle(), "Proyecto sin nombre", 80),
                Cliente = AppTextValidator.NormalizeText(currentClientName, "Cliente sin nombre", 80),
                UsuarioNombre = AppTextValidator.NormalizeText(UserDisplayName(), Environment.UserName, 60),
                UsuarioRol = AppTextValidator.NormalizeText(UserRole(), "Usuario", 50),
                Ubicacion = AppTextValidator.NormalizeText(currentLocation, "Sin ubicación", 120),
                FechaCreacion = projectCreatedAt,
                FechaModificacion = projectModifiedAt,
                ValorUfClp = valorUfClp,
                MonedaPresupuesto = projectCurrency,
                TipoCambioUsdClp = tipoCambioUsdClp,
                FechaTipoCambio = fechaTipoCambio,
                AutoActualizarIndicadores = autoActualizarIndicadores,
                EstadoPresupuesto = currentBudgetStatus,
                GastosGeneralesPct = gastosGeneralesPct,
                UtilidadPct = utilidadPct,
                MetrosCuadrados = metrosCuadrados,
                Variables = projectVariables.ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase)
            },
            Itemizado = CloneForVersion(Itemizado),
            Materiales = CloneForVersion(Materiales),
            Cubicacion = CloneForVersion(Cubicacion),
            Plantillas = CloneForVersion(Plantillas),
            Apus = CloneForVersion(Apus),
            OrdenesCambio = CloneForVersion(OrdenesCambio),
            QtyHeadersByItem = qtyHeadersByItem.ToDictionary(x => x.Key, x => (x.Value ?? Array.Empty<string>()).ToArray()),
            Zonas = ZonasProyecto.Select(z => new ZonaProyecto { Id = z.Id, Nombre = z.Nombre, Orden = z.Orden, Activa = z.Activa }).ToList(),
            Mediciones = CloneForVersion(Mediciones),
            Calculadora = CloneForVersion(GetCalculadoraSnapshot())
        };

        return data;
    }

    private List<T> CloneForVersion<T>(List<T> source)
    {
        if (source == null || source.Count == 0) return new List<T>();
        string json = JsonSerializer.Serialize(source, ProjectJsonOptions());
        return JsonSerializer.Deserialize<List<T>>(json, ProjectJsonOptions()) ?? new List<T>();
    }

    private void ApplyBudgetVersionSnapshot(BudgetVersionData data)
    {
        if (data == null)
            throw new InvalidOperationException("La versión no contiene datos válidos.");

        Itemizado.Clear();
        Materiales.Clear();
        Cubicacion.Clear();
        Plantillas.Clear();
        Apus.Clear();
        OrdenesCambio.Clear();
        qtyHeadersByItem.Clear();
        projectVariables.Clear();

        if (data.Itemizado != null) Itemizado.AddRange(CloneForVersion(data.Itemizado));
        if (data.Materiales != null) Materiales.AddRange(CloneForVersion(data.Materiales));
        if (data.Cubicacion != null) Cubicacion.AddRange(CloneForVersion(data.Cubicacion));
        if (data.Plantillas != null) Plantillas.AddRange(CloneForVersion(data.Plantillas));
        if (data.Apus != null) Apus.AddRange(CloneForVersion(data.Apus));
        if (data.OrdenesCambio != null) OrdenesCambio.AddRange(CloneForVersion(data.OrdenesCambio));

        if (data.QtyHeadersByItem != null)
        {
            foreach (var kv in data.QtyHeadersByItem)
                qtyHeadersByItem[kv.Key] = kv.Value ?? Array.Empty<string>();
        }

        ZonasProyecto.Clear();
        if (data.Zonas != null && data.Zonas.Count > 0)
            ZonasProyecto.AddRange(data.Zonas);
        else
            MigrateQtyHeadersToZonas();

        Mediciones.Clear();
        if (data.Mediciones != null)
            Mediciones.AddRange(CloneForVersion(data.Mediciones));

        if (data.Proyecto != null)
        {
            currentProjectName = AppTextValidator.NormalizeText(data.Proyecto.Nombre, "Proyecto sin nombre", 80);
            currentClientName = AppTextValidator.NormalizeText(data.Proyecto.Cliente, "Cliente sin nombre", 80);
            currentLocation = AppTextValidator.NormalizeText(data.Proyecto.Ubicacion, "Sin ubicación", 120);
            currentUserName = AppTextValidator.NormalizeText(data.Proyecto.UsuarioNombre, Environment.UserName, 60);
            currentUserRole = AppTextValidator.NormalizeText(data.Proyecto.UsuarioRol, "Usuario", 50);
            projectCreatedAt = data.Proyecto.FechaCreacion == default ? DateTime.Now : data.Proyecto.FechaCreacion;
            projectModifiedAt = DateTime.Now;
            valorUfClp = data.Proyecto.ValorUfClp;
            projectCurrency = NormalizeProjectCurrency(data.Proyecto.MonedaPresupuesto);
            tipoCambioUsdClp = data.Proyecto.TipoCambioUsdClp;
            fechaTipoCambio = data.Proyecto.FechaTipoCambio;
            autoActualizarIndicadores = data.Proyecto.AutoActualizarIndicadores;
            currentBudgetStatus = NormalizeBudgetStatus(data.Proyecto.EstadoPresupuesto);
            gastosGeneralesPct = data.Proyecto.GastosGeneralesPct <= 0 ? 14m : data.Proyecto.GastosGeneralesPct;
            utilidadPct = data.Proyecto.UtilidadPct <= 0 ? 18m : data.Proyecto.UtilidadPct;
            metrosCuadrados = data.Proyecto.MetrosCuadrados;
            if (data.Proyecto.Variables != null)
            {
                foreach (var kv in data.Proyecto.Variables)
                {
                    if (QuantityFormulaService.IsValidVariableName(kv.Key))
                        projectVariables[QuantityFormulaService.NormalizeVariableName(kv.Key)] = kv.Value;
                }
            }
        }

        LoadCalculadoraSnapshot(data.Calculadora);
        currentItemId = Itemizado.FirstOrDefault(x => !x.EsTitulo)?.Id ?? "";
        currentTemplate = Plantillas.FirstOrDefault()?.Nombre ?? "";
        InvalidateMaterialSearchIndex();
    }

    private string NextBudgetVersionCode()
    {
        int max = 0;
        foreach (var v in BudgetVersions)
        {
            var match = Regex.Match(v.Codigo ?? "", @"^V(\d+)$", RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out int n))
                max = Math.Max(max, n);
        }
        return "V" + (max + 1).ToString(CultureInfo.InvariantCulture);
    }

    private BudgetVersionRow? SelectedBudgetVersion(DataGridView grid)
    {
        if (grid.CurrentRow == null) return null;
        string id = Convert.ToString(grid.CurrentRow.Cells["Id"].Value) ?? "";
        return BudgetVersions.FirstOrDefault(v => v.Id == id);
    }

    private (decimal Material, decimal ManoObra, decimal Directo, decimal Gg, decimal Utilidad, decimal Venta, int Partidas, int Materiales, int Lineas) GetBudgetVersionTotals(BudgetVersionData data)
    {
        var cost = services.BudgetCalculation.CalculateBudget(
            data.Cubicacion ?? new List<CubicacionRow>(),
            BudgetSettings.FromProject(data.Proyecto),
            data.Apus ?? new List<ApuRow>(),
            data.Itemizado ?? new List<ItemizadoRow>());

        decimal mat = cost.MaterialesUf;
        decimal mo = cost.ManoObraUf;
        decimal directo = cost.CostoDirectoUf;
        decimal gg = cost.GastosGeneralesUf;
        decimal utilidad = cost.UtilidadUf;
        decimal venta = cost.TotalVentaUf;

        int partidas = (data.Itemizado ?? new List<ItemizadoRow>()).Count(x => !x.EsTitulo);
        int materiales = data.Materiales?.Count ?? 0;
        int lineas = (data.Cubicacion ?? new List<CubicacionRow>()).Count(x => !string.IsNullOrWhiteSpace(x.Codigo));

        return (mat, mo, directo, gg, utilidad, venta, partidas, materiales, lineas);
    }

    private void ShowVersiones()
    {
        var card = CleanCard("VERSIONES DE PRESUPUESTO", "Guarda V1 preliminar, V2 revisado, V3 final y restaura cualquier versión dentro del mismo archivo .pepro");
        workspace.Controls.Add(card);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 135));
        card.Controls.Add(root);
        root.BringToFront();

        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        root.Controls.Add(top, 0, 0);

        var active = BudgetVersions.FirstOrDefault(v => v.Id == activeBudgetVersionId);
        var currentTotals = GetBudgetVersionTotals(CreateBudgetVersionSnapshot());

        var summary = new Label
        {
            Dock = DockStyle.Fill,
            Text = $"Versiones guardadas: {BudgetVersions.Count:N0}\nVersión activa: {(active == null ? "Sin versión activa" : active.Codigo + " · " + active.Nombre)}\nTotal actual: {FormatMoneyFromUf(currentTotals.Venta)}",
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = AppTheme.Pad(8, 0, 0, 0)
        };
        top.Controls.Add(summary, 0, 0);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Color.White, Padding = AppTheme.Pad(AppTheme.SpaceSM) };
        var btnNew = ActionButton("+ Crear versión actual", AppTheme.Navy, Color.White, 170);
        var btnUpdate = ActionButton("Actualizar versión", Color.White, AppTheme.Navy, 160);
        var btnRestore = ActionButton("Restaurar", Color.White, AppTheme.Navy, 110);
        var btnDuplicate = ActionButton("Duplicar", Color.White, AppTheme.Navy, 105);
        var btnEdit = ActionButton("Editar datos", Color.White, AppTheme.Navy, 120);
        var btnDelete = ActionButton("Eliminar", Color.White, AppTheme.Red, 105);
        var btnCompare = ActionButton("Comparar actual", Color.White, AppTheme.Navy, 145);
        actions.Controls.Add(btnNew);
        actions.Controls.Add(btnUpdate);
        actions.Controls.Add(btnRestore);
        actions.Controls.Add(btnDuplicate);
        actions.Controls.Add(btnEdit);
        actions.Controls.Add(btnDelete);
        actions.Controls.Add(btnCompare);
        top.Controls.Add(actions, 1, 0);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.White };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 67));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        root.Controls.Add(body, 0, 1);

        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Id", "ID");
        grid.Columns["Id"].Visible = false;
        grid.Columns.Add("Codigo", "VERSIÓN");
        grid.Columns.Add("Nombre", "NOMBRE");
        grid.Columns.Add("Estado", "ESTADO");
        grid.Columns.Add("Fecha", "FECHA");
        grid.Columns.Add("Total", $"TOTAL {ProjectCurrencyLabel()}");
        grid.Columns.Add("Lineas", "LÍNEAS");
        grid.Columns[1].Width = 85;
        grid.Columns[2].Width = 260;
        grid.Columns[3].Width = 115;
        grid.Columns[4].Width = 135;
        grid.Columns[5].Width = 120;
        grid.Columns[6].Width = 80;

        foreach (var v in BudgetVersions.OrderBy(v => v.FechaCreacion))
        {
            var totals = GetBudgetVersionTotals(v.Snapshot);
            int rowIndex = grid.Rows.Add(v.Id, v.Codigo, v.Nombre, v.Estado, v.FechaModificacion.ToString("dd-MM-yyyy HH:mm"), ConvertUfToProjectCurrency(totals.Venta).ToString(ProjectCurrencyNumberFormat()), totals.Lineas);
            if (v.Id == activeBudgetVersionId)
            {
                grid.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(229, 241, 255);
                grid.Rows[rowIndex].DefaultCellStyle.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
            }
        }
        body.Controls.Add(grid, 0, 0);

        var detail = new Label
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(250, 252, 255),
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(),
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            TextAlign = ContentAlignment.TopLeft
        };
        detail.Paint += (_, e) => DrawBorder(detail, e.Graphics);
        body.Controls.Add(detail, 1, 0);

        void RefreshDetail()
        {
            var v = SelectedBudgetVersion(grid);
            if (v == null)
            {
                detail.Text = "Selecciona una versión para ver el resumen.\n\nUsa '+ Crear versión actual' para guardar el estado del presupuesto dentro del mismo .pepro.";
                return;
            }

            var totals = GetBudgetVersionTotals(v.Snapshot);
            string activeMark = v.Id == activeBudgetVersionId ? "Sí" : "No";
            detail.Text =
                $"{v.Codigo} · {v.Nombre}\n" +
                $"Estado: {v.Estado}\n" +
                $"Activa: {activeMark}\n" +
                $"Creada: {v.FechaCreacion:dd-MM-yyyy HH:mm}\n" +
                $"Modificada: {v.FechaModificacion:dd-MM-yyyy HH:mm}\n" +
                $"Por: {v.CreadoPor}\n\n" +
                $"Materiales: {FormatMoneyFromUf(totals.Material)}\n" +
                $"Mano de obra: {FormatMoneyFromUf(totals.ManoObra)}\n" +
                $"Costo directo: {FormatMoneyFromUf(totals.Directo)}\n" +
                $"Total venta: {FormatMoneyFromUf(totals.Venta)}\n\n" +
                $"Partidas: {totals.Partidas:N0}\n" +
                $"Materiales lista: {totals.Materiales:N0}\n" +
                $"Líneas cubicación: {totals.Lineas:N0}\n\n" +
                $"Nota:\n{(string.IsNullOrWhiteSpace(v.Nota) ? "Sin nota." : v.Nota)}";
        }

        grid.SelectionChanged += (_, _) => RefreshDetail();
        if (grid.Rows.Count > 0) grid.Rows[0].Selected = true;
        RefreshDetail();

        var help = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Uso recomendado: crea V1 al terminar el presupuesto preliminar, V2 cuando hagas correcciones, y V3 como cierre final. Todas quedan guardadas dentro del mismo archivo .pepro, sin crear archivos separados.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(),
            Padding = AppTheme.Pad(10, 12, 10, 0),
            TextAlign = ContentAlignment.TopLeft
        };
        root.Controls.Add(help, 0, 2);

        btnNew.Click += (_, _) => CreateBudgetVersionInteractive();
        btnUpdate.Click += (_, _) =>
        {
            var v = SelectedBudgetVersion(grid);
            if (v != null) UpdateBudgetVersionFromCurrent(v);
        };
        btnRestore.Click += (_, _) =>
        {
            var v = SelectedBudgetVersion(grid);
            if (v != null) RestoreBudgetVersion(v);
        };
        btnDuplicate.Click += (_, _) =>
        {
            var v = SelectedBudgetVersion(grid);
            if (v != null) DuplicateBudgetVersion(v);
        };
        btnEdit.Click += (_, _) =>
        {
            var v = SelectedBudgetVersion(grid);
            if (v != null) EditBudgetVersionMeta(v);
        };
        btnDelete.Click += (_, _) =>
        {
            var v = SelectedBudgetVersion(grid);
            if (v != null) DeleteBudgetVersion(v);
        };
        btnCompare.Click += (_, _) =>
        {
            var v = SelectedBudgetVersion(grid);
            if (v != null) ShowBudgetVersionCompare(v);
        };
    }

    private (bool Ok, string Codigo, string Nombre, string Estado, string Nota) BudgetVersionDialog(string codigo, string nombre, string estado, string nota, string title, string ignoreVersionId = "")
    {
        using var form = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(560, 390),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = Color.White
        };

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        form.Controls.Add(table);

        Label L(string text) => new Label { Dock = DockStyle.Fill, Text = text, TextAlign = ContentAlignment.MiddleLeft, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold) };
        var txtCodigo = new MaterialTextBox { Dock = DockStyle.Fill, Text = codigo, MaxLength = 12, BorderStyle = BorderStyle.None };
        var txtNombre = new MaterialTextBox { Dock = DockStyle.Fill, Text = nombre, MaxLength = 80, BorderStyle = BorderStyle.None };
        var cboEstado = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboEstado.Items.AddRange(new object[] { "Preliminar", "Revisado", "Aprobado", "Final", "Congelado" });
        cboEstado.SelectedItem = string.IsNullOrWhiteSpace(estado) ? "Preliminar" : estado;
        if (cboEstado.SelectedIndex < 0) cboEstado.SelectedIndex = 0;
        var txtNota = new MaterialTextBox { Dock = DockStyle.Fill, Text = nota, Multiline = true, ScrollBars = ScrollBars.Vertical, MaxLength = 500, BorderStyle = BorderStyle.None };

        table.Controls.Add(L("Código"), 0, 0);
        table.Controls.Add(txtCodigo, 1, 0);
        table.Controls.Add(L("Nombre"), 0, 1);
        table.Controls.Add(txtNombre, 1, 1);
        table.Controls.Add(L("Estado"), 0, 2);
        table.Controls.Add(cboEstado, 1, 2);
        table.Controls.Add(L("Nota"), 0, 3);
        table.Controls.Add(txtNota, 1, 3);

        var help = new Label { Dock = DockStyle.Fill, Text = "Ejemplo: V1 Preliminar, V2 Revisado, V3 Final.", ForeColor = AppTheme.Muted, Font = AppTheme.Fonts.BodySmall(), TextAlign = ContentAlignment.MiddleLeft };
        table.Controls.Add(help, 0, 4);
        table.SetColumnSpan(help, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White };
        var ok = ActionButton("Guardar", AppTheme.Navy, Color.White, 110);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
        cancel.Click += (_, _) => { form.DialogResult = DialogResult.Cancel; form.Close(); };
        ok.Click += (_, _) =>
        {
            string cleanCode = Regex.Replace((txtCodigo.Text ?? "").Trim().ToUpperInvariant(), @"[^A-Z0-9\-_]", "");
            string cleanName = AppTextValidator.NormalizeText(txtNombre.Text, "Versión sin nombre", 80);

            if (string.IsNullOrWhiteSpace(cleanCode))
            {
                MessageBox.Show("El código de versión es obligatorio.", "Versión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtCodigo.Focus();
                return;
            }

            if (BudgetVersions.Any(v => v.Id != ignoreVersionId && string.Equals(v.Codigo, cleanCode, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Ya existe una versión con ese código.", "Versión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtCodigo.Focus();
                txtCodigo.SelectAll();
                return;
            }

            txtCodigo.Text = cleanCode;
            txtNombre.Text = cleanName;
            form.DialogResult = DialogResult.OK;
            form.Close();
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        table.Controls.Add(buttons, 0, 5);
        table.SetColumnSpan(buttons, 2);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(this) != DialogResult.OK)
            return (false, codigo, nombre, estado, nota);

        return (true, txtCodigo.Text.Trim().ToUpperInvariant(), txtNombre.Text.Trim(), Convert.ToString(cboEstado.SelectedItem) ?? "Preliminar", txtNota.Text.Trim());
    }

    private void CreateBudgetVersionInteractive()
    {
        try
        {
            SaveCurrentUiStateSafe();

            string code = NextBudgetVersionCode();
            string defaultName = code switch
            {
                "V1" => "Preliminar",
                "V2" => "Revisado",
                "V3" => "Final",
                _ => "Nueva versión"
            };

            var dialog = BudgetVersionDialog(code, defaultName, code == "V3" ? "Final" : "Preliminar", "", "Crear versión del presupuesto");
            if (!dialog.Ok) return;

            var version = new BudgetVersionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Codigo = dialog.Codigo,
                Nombre = dialog.Nombre,
                Estado = dialog.Estado,
                Nota = dialog.Nota,
                CreadoPor = UserDisplayName(),
                FechaCreacion = DateTime.Now,
                FechaModificacion = DateTime.Now,
                Snapshot = CreateBudgetVersionSnapshot()
            };

            PushUndoPoint("Crear versión de presupuesto", captureUiState: false);
            BudgetVersions.Add(version);
            activeBudgetVersionId = version.Id;
            MarkProjectDirty();

            ClearWorkspaceControls();
            ShowVersiones();
            status.Text = $"Versión creada: {version.Codigo} · {version.Nombre}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Crear versión de presupuesto", showUser: true);
        }
    }

    private void UpdateBudgetVersionFromCurrent(BudgetVersionRow version)
    {
        if (MessageBox.Show(
            $"¿Actualizar {version.Codigo} con el presupuesto actual?\n\nEsto reemplaza el contenido guardado dentro de esa versión.",
            "Actualizar versión",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            SaveCurrentUiStateSafe();
            PushUndoPoint("Actualizar versión de presupuesto", captureUiState: false);
            version.Snapshot = CreateBudgetVersionSnapshot();
            version.FechaModificacion = DateTime.Now;
            version.CreadoPor = UserDisplayName();
            activeBudgetVersionId = version.Id;
            MarkProjectDirty();

            ClearWorkspaceControls();
            ShowVersiones();
            status.Text = $"Versión actualizada: {version.Codigo}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Actualizar versión de presupuesto", showUser: true);
        }
    }

    private void RestoreBudgetVersion(BudgetVersionRow version)
    {
        if (MessageBox.Show(
            $"¿Restaurar {version.Codigo} · {version.Nombre}?\n\nEl presupuesto actual será reemplazado por esta versión. Las demás versiones guardadas se mantendrán dentro del .pepro.",
            "Restaurar versión",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            SaveCurrentUiStateSafe();
            PushUndoPoint("Restaurar versión de presupuesto", captureUiState: false);
            ApplyBudgetVersionSnapshot(version.Snapshot);
            activeBudgetVersionId = version.Id;
            MarkProjectDirty();
            RefreshChrome();

            ClearWorkspaceControls();
            ShowVersiones();
            status.Text = $"Versión restaurada: {version.Codigo} · {version.Nombre}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Restaurar versión de presupuesto", showUser: true);
        }
    }

    private void DuplicateBudgetVersion(BudgetVersionRow source)
    {
        try
        {
            string code = NextBudgetVersionCode();
            var dialog = BudgetVersionDialog(code, "Copia de " + source.Nombre, source.Estado, source.Nota, "Duplicar versión");
            if (!dialog.Ok) return;

            string json = JsonSerializer.Serialize(source.Snapshot, ProjectJsonOptions());
            var clone = JsonSerializer.Deserialize<BudgetVersionData>(json, ProjectJsonOptions()) ?? new BudgetVersionData();

            PushUndoPoint("Duplicar versión de presupuesto", captureUiState: false);
            var copy = new BudgetVersionRow
            {
                Id = Guid.NewGuid().ToString("N"),
                Codigo = dialog.Codigo,
                Nombre = dialog.Nombre,
                Estado = dialog.Estado,
                Nota = dialog.Nota,
                CreadoPor = UserDisplayName(),
                FechaCreacion = DateTime.Now,
                FechaModificacion = DateTime.Now,
                Snapshot = clone
            };
            BudgetVersions.Add(copy);
            activeBudgetVersionId = copy.Id;
            MarkProjectDirty();

            ClearWorkspaceControls();
            ShowVersiones();
            status.Text = $"Versión duplicada: {copy.Codigo}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Duplicar versión de presupuesto", showUser: true);
        }
    }

    private void EditBudgetVersionMeta(BudgetVersionRow version)
    {
        try
        {
            var dialog = BudgetVersionDialog(version.Codigo, version.Nombre, version.Estado, version.Nota, "Editar datos de versión", version.Id);
            if (!dialog.Ok) return;

            PushUndoPoint("Editar datos de versión", captureUiState: false);
            version.Codigo = dialog.Codigo;
            version.Nombre = dialog.Nombre;
            version.Estado = dialog.Estado;
            version.Nota = dialog.Nota;
            version.FechaModificacion = DateTime.Now;
            MarkProjectDirty();

            ClearWorkspaceControls();
            ShowVersiones();
            status.Text = $"Datos de versión actualizados: {version.Codigo}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Editar versión de presupuesto", showUser: true);
        }
    }

    private void DeleteBudgetVersion(BudgetVersionRow version)
    {
        if (MessageBox.Show(
            $"¿Eliminar {version.Codigo} · {version.Nombre}?\n\nEsta acción elimina la versión guardada dentro del archivo.",
            "Eliminar versión",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        try
        {
            PushUndoPoint("Eliminar versión de presupuesto", captureUiState: false);
            BudgetVersions.Remove(version);
            if (activeBudgetVersionId == version.Id)
                activeBudgetVersionId = BudgetVersions.FirstOrDefault()?.Id ?? "";
            MarkProjectDirty();

            ClearWorkspaceControls();
            ShowVersiones();
            status.Text = $"Versión eliminada: {version.Codigo}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Eliminar versión de presupuesto", showUser: true);
        }
    }

    private void ShowBudgetVersionCompare(BudgetVersionRow version)
    {
        try
        {
            var selected = GetBudgetVersionTotals(version.Snapshot);
            var current = GetBudgetVersionTotals(CreateBudgetVersionSnapshot());

            using var form = new Form
            {
                Text = $"Comparar actual vs {version.Codigo}",
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(920, 560),
                BackColor = Color.White
            };

            var grid = MakeGrid();
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.Columns.Add("Concepto", "CONCEPTO");
            grid.Columns.Add("Actual", "ACTUAL");
            grid.Columns.Add("Version", version.Codigo);
            grid.Columns.Add("Diferencia", "DIF.");
            grid.Columns.Add("Impacto", "IMPACTO VISUAL");
            grid.Columns[0].Width = 220;
            grid.Columns[1].Width = 150;
            grid.Columns[2].Width = 150;
            grid.Columns[3].Width = 150;
            grid.Columns[4].Width = 190;

            void StyleDiffRow(int rowIndex, decimal delta)
            {
                if (rowIndex < 0 || rowIndex >= grid.Rows.Count) return;
                var row = grid.Rows[rowIndex];
                row.Cells[4].Value = delta == 0m ? "Sin cambios" : (delta > 0m ? "Aumenta respecto a versión" : "Baja respecto a versión");
                row.DefaultCellStyle.BackColor = delta == 0m
                    ? AppTheme.Panel
                    : delta > 0m ? AppTheme.WarningSoft : AppTheme.SuccessSoft;
                row.Cells[3].Style.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
            }

            void AddMoney(string name, decimal a, decimal b)
            {
                decimal delta = a - b;
                int row = grid.Rows.Add(name, a.ToString("N3") + " UF", b.ToString("N3") + " UF", delta.ToString("+#,##0.000;-#,##0.000;0.000") + " UF", "");
                StyleDiffRow(row, delta);
            }

            void AddNumber(string name, int a, int b)
            {
                decimal delta = a - b;
                int row = grid.Rows.Add(name, a.ToString("N0"), b.ToString("N0"), delta.ToString("+#,##0;-#,##0;0"), "");
                StyleDiffRow(row, delta);
            }

            AddMoney("Materiales", current.Material, selected.Material);
            AddMoney("Mano de obra", current.ManoObra, selected.ManoObra);
            AddMoney("Costo directo", current.Directo, selected.Directo);
            AddMoney("Gastos generales", current.Gg, selected.Gg);
            AddMoney("Utilidad", current.Utilidad, selected.Utilidad);
            AddMoney("Total venta", current.Venta, selected.Venta);
            AddNumber("Partidas", current.Partidas, selected.Partidas);
            AddNumber("Materiales en lista", current.Materiales, selected.Materiales);
            AddNumber("Líneas de cubicación", current.Lineas, selected.Lineas);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(AppTheme.SpaceMD)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var title = new Label
            {
                Dock = DockStyle.Fill,
                Text = $"Comparación visual: Actual vs {version.Codigo} · rojo/ámbar = aumento, verde = baja",
                Font = AppTheme.Fonts.Title(FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                BackColor = AppTheme.Panel,
                TextAlign = ContentAlignment.MiddleLeft
            };
            root.Controls.Add(title, 0, 0);
            root.Controls.Add(grid, 0, 1);
            form.Controls.Add(root);
            form.ShowDialog(this);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Comparar versiones de presupuesto", showUser: true);
        }
    }

    // ── Timeline de cambios por partida ──────────────────────────────────────

    private sealed record FeatureComboItem(string Id, string Text)
    {
        public override string ToString() => Text;
    }

    private void ShowPartidaTimeline()
    {
        EnsureTimelineFromVersions();
        var card = CleanCard("TIMELINE DE CAMBIOS POR PARTIDA", "Historial de cantidades, precios y delta de costo por partida individual");
        workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root);
        root.BringToFront();
        var filter = new ComboBox { Dock = DockStyle.Left, Width = 420, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        filter.Items.Add("Todas las partidas");
        foreach (var item in Itemizado.Where(x => !x.EsTitulo)) filter.Items.Add(new FeatureComboItem(item.Id, $"{item.Item} · {item.Descripcion}"));
        filter.SelectedIndex = 0;
        root.Controls.Add(filter, 0, 0);
        var grid = BuildTimelineGrid(null);
        root.Controls.Add(grid, 0, 1);
        filter.SelectedIndexChanged += (_, _) =>
        {
            root.Controls.Remove(grid);
            grid.Dispose();
            string? id = filter.SelectedItem is FeatureComboItem ci ? ci.Id : null;
            grid = BuildTimelineGrid(id);
            root.Controls.Add(grid, 0, 1);
        };
    }

    private DataGridView BuildTimelineGrid(string? itemId)
    {
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Fecha", "FECHA");
        grid.Columns.Add("Item", "ITEM");
        grid.Columns.Add("Usuario", "USUARIO");
        grid.Columns.Add("Campo", "CAMPO");
        grid.Columns.Add("Anterior", "ANTES");
        grid.Columns.Add("Nuevo", "DESPUÉS");
        grid.Columns.Add("Delta", "DELTA UF");
        var itemMap = Itemizado.ToDictionary(x => x.Id, x => x, StringComparer.OrdinalIgnoreCase);
        foreach (var row in PartidaTimeline.Where(x => string.IsNullOrWhiteSpace(itemId) || string.Equals(x.ItemId, itemId, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Fecha).Take(500))
        {
            itemMap.TryGetValue(row.ItemId, out var item);
            int idx = grid.Rows.Add(row.Fecha.ToString("dd/MM/yyyy HH:mm"), item?.Item ?? "", row.Usuario, row.Campo, row.ValorAnterior, row.ValorNuevo, row.DeltaCostoUf.ToString("+0.000;-0.000;0.000"));
            if (row.DeltaCostoUf > 0) grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 248, 225);
            if (row.DeltaCostoUf < 0) grid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(232, 245, 233);
        }
        return grid;
    }

    private void EnsureTimelineFromVersions()
    {
        if (PartidaTimeline.Any(x => x.Origen == "Versiones")) return;
        if (BudgetVersions.Count < 2) return;
        var ordered = BudgetVersions.OrderBy(x => x.FechaCreacion).ToList();
        for (int i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var curr = ordered[i];
            var prevByItem = (prev.Snapshot?.Cubicacion ?? new List<CubicacionRow>()).GroupBy(x => x.ItemId).ToDictionary(g => g.Key ?? "", g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
            var currByItem = (curr.Snapshot?.Cubicacion ?? new List<CubicacionRow>()).GroupBy(x => x.ItemId).ToDictionary(g => g.Key ?? "", g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
            foreach (string id in prevByItem.Keys.Union(currByItem.Keys, StringComparer.OrdinalIgnoreCase).Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                decimal old = prevByItem.TryGetValue(id, out var o) ? o : 0m;
                decimal neu = currByItem.TryGetValue(id, out var n) ? n : 0m;
                if (old == neu) continue;
                PartidaTimeline.Add(new PartidaChangeTimelineRow
                {
                    ItemId = id,
                    Fecha = curr.FechaCreacion,
                    Usuario = string.IsNullOrWhiteSpace(curr.CreadoPor) ? UserDisplayName() : curr.CreadoPor,
                    Campo = "Costo versión",
                    ValorAnterior = FormatUf(old),
                    ValorNuevo = FormatUf(neu),
                    DeltaCostoUf = neu - old,
                    Origen = "Versiones"
                });
            }
        }
    }

    // ── Comparador visual de versiones ───────────────────────────────────────

    private void ShowVisualVersionDiff()
    {
        var card = CleanCard("COMPARADOR DE VERSIONES VISUAL", "Diff lado a lado entre dos versiones: agregadas, eliminadas y modificadas por color");
        workspace.Controls.Add(card);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = Color.White };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(root); root.BringToFront();
        var selectors = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White };
        var a = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        var b = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        foreach (var v in BudgetVersions.OrderBy(x => x.FechaCreacion)) { a.Items.Add(new FeatureComboItem(v.Id, v.Codigo + " · " + v.Nombre)); b.Items.Add(new FeatureComboItem(v.Id, v.Codigo + " · " + v.Nombre)); }
        if (a.Items.Count > 0) a.SelectedIndex = 0;
        if (b.Items.Count > 1) b.SelectedIndex = 1; else if (b.Items.Count > 0) b.SelectedIndex = 0;
        var refresh = ActionButton("Comparar", AppTheme.Navy, Color.White, 110);
        selectors.Controls.Add(new Label { Text = "Versión A", Width = 70, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(), ForeColor = AppTheme.Muted });
        selectors.Controls.Add(a);
        selectors.Controls.Add(new Label { Text = "Versión B", Width = 70, TextAlign = ContentAlignment.MiddleLeft, Font = AppTheme.Fonts.Body(), ForeColor = AppTheme.Muted });
        selectors.Controls.Add(b);
        selectors.Controls.Add(refresh);
        root.Controls.Add(selectors, 0, 0);
        root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Verde = agregado · Rojo = eliminado · Amarillo = modificado", Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted, BackColor = Color.White }, 0, 1);
        var grid = BuildVisualDiffGrid(SelectedVersion(a), SelectedVersion(b));
        root.Controls.Add(grid, 0, 2);
        refresh.Click += (_, _) =>
        {
            root.Controls.Remove(grid);
            grid.Dispose();
            grid = BuildVisualDiffGrid(SelectedVersion(a), SelectedVersion(b));
            root.Controls.Add(grid, 0, 2);
        };
    }

    private BudgetVersionRow? SelectedVersion(ComboBox box)
        => box.SelectedItem is FeatureComboItem ci ? BudgetVersions.FirstOrDefault(x => x.Id == ci.Id) : null;

    private DataGridView BuildVisualDiffGrid(BudgetVersionRow? va, BudgetVersionRow? vb)
    {
        var grid = MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.Columns.Add("Estado", "ESTADO");
        grid.Columns.Add("Item", "ITEM");
        grid.Columns.Add("Descripcion", "DESCRIPCIÓN");
        grid.Columns.Add("A", "VERSIÓN A UF");
        grid.Columns.Add("B", "VERSIÓN B UF");
        grid.Columns.Add("Delta", "DELTA UF");
        if (va == null || vb == null)
        {
            grid.Rows.Add("Sin datos", "", "Necesitas al menos dos versiones guardadas.", "", "", "");
            return grid;
        }
        var aRows = VersionTotalsByItem(va);
        var bRows = VersionTotalsByItem(vb);
        var itemMap = Itemizado.ToDictionary(x => x.Id, x => x, StringComparer.OrdinalIgnoreCase);
        foreach (string id in aRows.Keys.Union(bRows.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(x => x))
        {
            decimal old = aRows.TryGetValue(id, out var o) ? o : 0m;
            decimal neu = bRows.TryGetValue(id, out var n) ? n : 0m;
            string estado = old == 0m && neu > 0m ? "Agregado" : old > 0m && neu == 0m ? "Eliminado" : old != neu ? "Modificado" : "Sin cambio";
            if (estado == "Sin cambio") continue;
            itemMap.TryGetValue(id, out var item);
            int idx = grid.Rows.Add(estado, item?.Item ?? "", item?.Descripcion ?? id, old.ToString("N3"), neu.ToString("N3"), (neu - old).ToString("+0.000;-0.000;0.000"));
            grid.Rows[idx].DefaultCellStyle.BackColor = estado switch
            {
                "Agregado" => Color.FromArgb(232, 245, 233),
                "Eliminado" => Color.FromArgb(255, 235, 238),
                _ => Color.FromArgb(255, 248, 225)
            };
        }
        return grid;
    }

    private Dictionary<string, decimal> VersionTotalsByItem(BudgetVersionRow version)
        => (version.Snapshot?.Cubicacion ?? new List<CubicacionRow>())
            .GroupBy(x => x.ItemId ?? "")
            .Where(g => !string.IsNullOrWhiteSpace(g.Key))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.UfTotal), StringComparer.OrdinalIgnoreCase);
}

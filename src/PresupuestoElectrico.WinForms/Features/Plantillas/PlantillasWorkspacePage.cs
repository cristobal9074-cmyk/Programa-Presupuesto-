using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class PlantillasWorkspacePage : WorkspacePageBase
{
    private readonly PlantillasPageDeps _deps;

    private DataGridView gridPlantillas = new();
    private DataGridView gridPlantillaItems = new();
    private string currentTemplate = "";

    private List<TemplateRow> Plantillas => _deps.Session.Plantillas;
    private List<MaterialRow> Materiales => _deps.Session.Materiales;
    private List<CubicacionRow> Cubicacion => _deps.Session.Cubicacion;

    public override NavigationPage Page => NavigationPage.Plantillas;

    public PlantillasWorkspacePage(PlantillasPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        currentTemplate = _deps.Session.Plantillas.FirstOrDefault()?.Nombre ?? "";
        BuildUi();
        RefreshFromSession();
    }

    public override void OnNavigatedTo() => RefreshFromSession();

    private void RefreshFromSession()
    {
        LoadPlantillasGrid();

        if (!string.IsNullOrWhiteSpace(currentTemplate))
        {
            SelectTemplateRowByName(currentTemplate);
            return;
        }

        if (gridPlantillas.Rows.Count > 0)
        {
            gridPlantillas.CurrentCell = gridPlantillas.Rows[0].Cells["Nombre"];
            gridPlantillas.Rows[0].Selected = true;
            currentTemplate = Convert.ToString(gridPlantillas.Rows[0].Cells["Nombre"].Value) ?? "";
            _deps.OnTemplateChanged(currentTemplate);
            LoadPlantillaItemsByName(currentTemplate);
        }
    }

    private void BuildUi()
    {
        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.Bg,
            Margin = AppTheme.Pad(0),
            Padding = AppTheme.Pad(0)
        };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        Controls.Add(main);

        var left = CleanCard("BIBLIOTECA DE PLANTILLAS", "Recetas automáticas para partidas repetitivas");
        left.Margin = AppTheme.Pad(8, 8, 6, 8);
        main.Controls.Add(left, 0, 0);

        var leftTools = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 42, WrapContents = false, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(2, 0, 0, 6)
        };
        var tplNew = ActionButton("+ Nueva", AppTheme.Navy, AppTheme.OnPrimary, 105);
        var tplEdit = ActionButton("Editar", AppTheme.Panel, AppTheme.Navy, 90);
        var tplDelete = ActionButton("Eliminar", AppTheme.Red, AppTheme.OnPrimary, 100);
        var tplImport = ActionButton("Importar", AppTheme.Panel, AppTheme.Navy, 105);
        var tplExport = ActionButton("Exportar", AppTheme.Panel, AppTheme.Navy, 105);
        tplNew.Click += (_, _) => { _deps.Host.PushUndoPoint("Crear plantilla"); AddTemplate(); };
        tplEdit.Click += (_, _) => { _deps.Host.PushUndoPoint("Editar plantilla"); EditSelectedTemplate(); };
        tplDelete.Click += (_, _) => { _deps.Host.PushUndoPoint("Eliminar plantilla"); DeleteSelectedTemplate(); };
        tplImport.Click += (_, _) => ImportTemplatesWithDialog();
        tplExport.Click += (_, _) => ExportTemplatesWithDialog();
        leftTools.Controls.AddRange(new Control[] { tplNew, tplEdit, tplDelete, tplImport, tplExport });
        left.Controls.Add(leftTools);
        leftTools.BringToFront();

        gridPlantillas.Dock = DockStyle.Fill;
        gridPlantillas.ReadOnly = true;
        gridPlantillas.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        gridPlantillas.SelectionChanged += (_, _) => SelectTemplate();
        gridPlantillas.CellClick += (_, _) => SelectTemplate();
        gridPlantillas.CellDoubleClick += (_, _) => EditSelectedTemplate();
        left.Controls.Add(gridPlantillas);
        gridPlantillas.BringToFront();
        leftTools.BringToFront();

        var right = CleanCard("COMPONENTES DE PLANTILLA", "Insumos directos y sub-plantillas compuestas");
        right.Margin = AppTheme.Pad(6, 8, 8, 8);
        main.Controls.Add(right, 1, 0);

        var rightTools = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 42, WrapContents = false, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(2, 0, 0, 6)
        };
        var itemNew = ActionButton("+ Insumo", AppTheme.Navy, AppTheme.OnPrimary, 105);
        var itemSub = ActionButton("+ Sub-plantilla", AppTheme.Orange, AppTheme.OnPrimary, 135);
        var itemEdit = ActionButton("Editar", AppTheme.Panel, AppTheme.Navy, 90);
        var itemDelete = ActionButton("Eliminar", AppTheme.Red, AppTheme.OnPrimary, 100);
        itemNew.Click += (_, _) => { _deps.Host.PushUndoPoint("Agregar insumo de plantilla"); AddTemplateItem(); };
        itemSub.Click += (_, _) => { _deps.Host.PushUndoPoint("Agregar sub-plantilla"); AddTemplateSubTemplate(); };
        itemEdit.Click += (_, _) => { _deps.Host.PushUndoPoint("Editar componente de plantilla"); EditSelectedTemplateItem(); };
        itemDelete.Click += (_, _) => { _deps.Host.PushUndoPoint("Eliminar componente de plantilla"); DeleteSelectedTemplateItem(); };
        rightTools.Controls.AddRange(new Control[] { itemNew, itemSub, itemEdit, itemDelete });
        right.Controls.Add(rightTools);
        rightTools.BringToFront();

        gridPlantillaItems.Dock = DockStyle.Fill;
        gridPlantillaItems.ReadOnly = true;
        gridPlantillaItems.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        gridPlantillaItems.CellDoubleClick += (_, _) => EditSelectedTemplateItem();
        right.Controls.Add(gridPlantillaItems);
        gridPlantillaItems.BringToFront();
        rightTools.BringToFront();

        main.SizeChanged += (_, _) =>
        {
            try
            {
                main.ColumnStyles.Clear();
                main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
                main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            }
            catch (Exception ex)
            {
                _deps.Host.ReportError(ex, "Redimensionar plantillas");
            }
        };
    }

    private void LoadPlantillasGrid()
    {
        if (gridPlantillas == null) return;
        gridPlantillas.Columns.Clear();
        gridPlantillas.Rows.Clear();

        gridPlantillas.Columns.Add("Nombre", "NOMBRE");
        gridPlantillas.Columns.Add("Estructura", "TIPO");
        gridPlantillas.Columns.Add("Componentes", "COMP.");
        gridPlantillas.Columns.Add("Descripcion", "DESCRIPCIÓN");
        gridPlantillas.Columns.Add("Unidad", "UNI");
        gridPlantillas.Columns.Add("Area", "ÁREA");
        gridPlantillas.Columns.Add("Keywords", "KEYWORDS");

        gridPlantillas.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        gridPlantillas.Columns["Nombre"].Width = 165;
        gridPlantillas.Columns["Estructura"].Width = 95;
        gridPlantillas.Columns["Componentes"].Width = 58;
        gridPlantillas.Columns["Descripcion"].Width = 225;
        gridPlantillas.Columns["Unidad"].Width = 55;
        gridPlantillas.Columns["Area"].Width = 90;
        gridPlantillas.Columns["Keywords"].Width = 230;

        foreach (DataGridViewColumn col in gridPlantillas.Columns)
            col.SortMode = DataGridViewColumnSortMode.NotSortable;

        foreach (var tpl in Plantillas)
        {
            int directos = tpl.Items.Count(x => !IsTemplateReference(x));
            int sub = tpl.Items.Count(x => IsTemplateReference(x));
            string tipo = sub > 0 ? "Compuesta" : "Simple";
            string comp = sub > 0 ? $"{directos}+{sub}" : directos.ToString("N0");

            int r = gridPlantillas.Rows.Add(tpl.Nombre, tipo, comp, tpl.Descripcion, tpl.UnidadBase, tpl.Area, tpl.Keywords);
            if (sub > 0)
            {
                gridPlantillas.Rows[r].DefaultCellStyle.BackColor = AppTheme.WarningSoft;
                gridPlantillas.Rows[r].DefaultCellStyle.ForeColor = AppTheme.Navy;
            }
        }

        gridPlantillas.ClearSelection();
        UpdateGridEmptyState(gridPlantillas, "Plantillas",
            "Biblioteca de plantillas vacía",
            "Crea plantillas para partidas repetitivas como canalización, bandejas, alimentadores o centros de enchufe.",
            "Crear plantilla", AddTemplate);
    }

    private void SelectTemplate()
    {
        if (gridPlantillas == null || gridPlantillas.Rows.Count == 0)
        {
            currentTemplate = "";
            _deps.OnTemplateChanged(currentTemplate);
            LoadPlantillaItemsByName("");
            return;
        }

        DataGridViewRow? row = gridPlantillas.CurrentRow;
        if (row == null && gridPlantillas.SelectedRows.Count > 0)
            row = gridPlantillas.SelectedRows[0];

        if (row == null)
        {
            currentTemplate = "";
            _deps.OnTemplateChanged(currentTemplate);
            LoadPlantillaItemsByName("");
            return;
        }

        string nombre = "";
        if (gridPlantillas.Columns.Contains("Nombre"))
            nombre = Convert.ToString(row.Cells["Nombre"].Value) ?? "";
        else if (row.Cells.Count > 0)
            nombre = Convert.ToString(row.Cells[0].Value) ?? "";

        currentTemplate = nombre.Trim();
        _deps.OnTemplateChanged(currentTemplate);
        LoadPlantillaItemsByName(currentTemplate);
    }

    private void LoadPlantillaItems() => LoadPlantillaItemsByName(currentTemplate);

    private void LoadPlantillaItemsByName(string templateName)
    {
        if (gridPlantillaItems == null) return;
        gridPlantillaItems.Columns.Clear();
        gridPlantillaItems.Rows.Clear();

        gridPlantillaItems.Columns.Add("Clase", "CLASE");
        gridPlantillaItems.Columns.Add("Codigo", "CÓDIGO / PLANTILLA");
        gridPlantillaItems.Columns.Add("Descripcion", "DESCRIPCIÓN");
        gridPlantillaItems.Columns.Add("Unidad", "UD");
        gridPlantillaItems.Columns.Add("Tipo", "TIPO");
        gridPlantillaItems.Columns.Add("Factor", "FACTOR");
        gridPlantillaItems.Columns.Add("Minimo", "MÍNIMO");

        gridPlantillaItems.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        gridPlantillaItems.Columns["Clase"].Width = 95;
        gridPlantillaItems.Columns["Codigo"].Width = 160;
        gridPlantillaItems.Columns["Descripcion"].Width = 360;
        gridPlantillaItems.Columns["Unidad"].Width = 55;
        gridPlantillaItems.Columns["Tipo"].Width = 70;
        gridPlantillaItems.Columns["Factor"].Width = 90;
        gridPlantillaItems.Columns["Minimo"].Width = 90;

        foreach (DataGridViewColumn col in gridPlantillaItems.Columns)
            col.SortMode = DataGridViewColumnSortMode.NotSortable;

        TemplateRow? tpl = null;
        string name = (templateName ?? "").Trim();

        if (!string.IsNullOrWhiteSpace(name))
            tpl = Plantillas.FirstOrDefault(p => string.Equals(p.Nombre.Trim(), name, StringComparison.OrdinalIgnoreCase));

        if (tpl == null && gridPlantillas != null && gridPlantillas.CurrentRow != null)
        {
            string gridName = gridPlantillas.Columns.Contains("Nombre")
                ? Convert.ToString(gridPlantillas.CurrentRow.Cells["Nombre"].Value) ?? ""
                : Convert.ToString(gridPlantillas.CurrentRow.Cells[0].Value) ?? "";
            tpl = Plantillas.FirstOrDefault(p => string.Equals(p.Nombre.Trim(), gridName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (tpl == null && Plantillas.Count > 0)
            tpl = Plantillas[0];

        if (tpl == null)
        {
            currentTemplate = "";
            _deps.OnTemplateChanged(currentTemplate);
            _deps.Host.RefreshChrome();
            UpdateGridEmptyState(gridPlantillaItems, "PlantillaItems",
                "Sin plantilla seleccionada",
                "Selecciona una plantilla de la biblioteca o crea una nueva para agregar componentes.",
                "Crear plantilla", AddTemplate, forceVisible: true);
            return;
        }

        currentTemplate = tpl.Nombre;
        _deps.OnTemplateChanged(currentTemplate);
        _deps.Host.RefreshChrome();

        foreach (var item in tpl.Items)
        {
            if (IsTemplateReference(item))
            {
                string childName = TemplateReferenceName(item);
                var child = FindTemplateByName(childName);
                string desc = child == null
                    ? "⚠ Sub-plantilla no encontrada"
                    : $"↳ {child.Descripcion} ({child.Items.Count:N0} componentes)";

                int r = gridPlantillaItems.Rows.Add("PLANTILLA", childName, desc, child?.UnidadBase ?? "", "TPL", item.Factor.ToString("N3"), item.Minimo.ToString("N2"));
                gridPlantillaItems.Rows[r].DefaultCellStyle.BackColor = child == null
                    ? AppTheme.ErrorSoft
                    : AppTheme.WarningSoft;
                gridPlantillaItems.Rows[r].DefaultCellStyle.ForeColor = child == null ? AppTheme.Red : AppTheme.Navy;
                continue;
            }

            var mat = Materiales.FirstOrDefault(m =>
                string.Equals(m.Codigo.Trim(), item.Codigo.Trim(), StringComparison.OrdinalIgnoreCase));

            gridPlantillaItems.Rows.Add("MATERIAL", item.Codigo, mat?.Descripcion ?? item.Codigo, mat?.Unidad ?? "", item.Tipo, item.Factor.ToString("N3"), item.Minimo.ToString("N2"));
        }

        gridPlantillaItems.ClearSelection();
        UpdateGridEmptyState(gridPlantillaItems, "PlantillaItems",
            "Plantilla sin componentes",
            "Agrega insumos directos o sub-plantillas para reutilizar esta receta en la cubicación.",
            "Agregar insumo", AddTemplateItem);
    }

    private TemplateRow? CurrentTemplateRow()
    {
        string name = (currentTemplate ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name) && gridPlantillas?.CurrentRow != null)
            name = Convert.ToString(gridPlantillas.CurrentRow.Cells["Nombre"].Value) ?? "";
        return Plantillas.FirstOrDefault(p => string.Equals(p.Nombre.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private void AddTemplate()
    {
        var tpl = new TemplateRow
        {
            Nombre = UniqueTemplateName("Nueva plantilla"),
            Descripcion = "Plantilla de cubicación",
            UnidadBase = "ML",
            Area = "General",
            Keywords = ""
        };

        if (!EditTemplateDialog(tpl, "Nueva plantilla", null)) return;

        Plantillas.Add(tpl);
        currentTemplate = tpl.Nombre;
        _deps.OnTemplateChanged(currentTemplate);
        LoadPlantillasGrid();
        SelectTemplateRowByName(tpl.Nombre);
        _deps.Host.SetStatus($"Plantilla creada: {tpl.Nombre}");
    }

    private void EditSelectedTemplate()
    {
        var tpl = CurrentTemplateRow();
        if (tpl == null)
        {
            _deps.Host.ShowToast("Plantillas", "Selecciona una plantilla para editar.", ToastKind.Info);
            return;
        }

        string originalName = tpl.Nombre;
        var copy = new TemplateRow
        {
            Nombre = tpl.Nombre,
            Descripcion = tpl.Descripcion,
            UnidadBase = tpl.UnidadBase,
            Keywords = tpl.Keywords,
            Area = tpl.Area,
            Items = tpl.Items.Select(CloneTemplateItem).ToList()
        };

        if (!EditTemplateDialog(copy, "Editar plantilla", originalName)) return;

        tpl.Nombre = copy.Nombre;
        tpl.Descripcion = copy.Descripcion;
        tpl.UnidadBase = copy.UnidadBase;
        tpl.Keywords = copy.Keywords;
        tpl.Area = copy.Area;

        foreach (var parent in Plantillas)
        {
            foreach (var item in parent.Items.Where(IsTemplateReference))
            {
                if (!string.Equals(TemplateReferenceName(item), originalName, StringComparison.OrdinalIgnoreCase)) continue;
                item.Codigo = tpl.Nombre;
                item.SubPlantilla = tpl.Nombre;
            }
        }

        currentTemplate = tpl.Nombre;
        _deps.OnTemplateChanged(currentTemplate);
        LoadPlantillasGrid();
        SelectTemplateRowByName(tpl.Nombre);
        _deps.Host.SetStatus($"Plantilla actualizada: {tpl.Nombre}");
    }

    private void DeleteSelectedTemplate()
    {
        var tpl = CurrentTemplateRow();
        if (tpl == null) return;

        var usedBy = Plantillas
            .Where(p => !ReferenceEquals(p, tpl))
            .Where(p => p.Items.Any(i => IsTemplateReference(i) && string.Equals(TemplateReferenceName(i), tpl.Nombre, StringComparison.OrdinalIgnoreCase)))
            .Select(p => p.Nombre)
            .ToList();

        if (usedBy.Count > 0)
        {
            MessageBox.Show($"No se puede eliminar esta plantilla porque está usada como sub-plantilla en:\n\n{string.Join("\n", usedBy.Take(10))}",
                "Plantillas jerárquicas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (MessageBox.Show($"¿Eliminar plantilla?\n\n{tpl.Nombre}", "Eliminar plantilla", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        Plantillas.Remove(tpl);
        currentTemplate = Plantillas.FirstOrDefault()?.Nombre ?? "";
        _deps.OnTemplateChanged(currentTemplate);
        LoadPlantillasGrid();
        SelectTemplateRowByName(currentTemplate);
        LoadPlantillaItemsByName(currentTemplate);
        _deps.Host.SetStatus("Plantilla eliminada.");
    }

    private void AddTemplateItem()
    {
        var tpl = CurrentTemplateRow();
        if (tpl == null)
        {
            _deps.Host.ShowToast("Plantillas", "Primero crea o selecciona una plantilla.", ToastKind.Info);
            return;
        }

        var item = new TemplateItemRow { Clase = "MATERIAL", Codigo = "", SubPlantilla = "", Tipo = "MAT", Factor = 1m, Minimo = 0m };
        if (!EditTemplateItemDialog(item, "Agregar insumo a plantilla")) return;

        tpl.Items.Add(item);
        LoadPlantillaItemsByName(tpl.Nombre);
        _deps.Host.SetStatus($"Insumo agregado a plantilla: {item.Codigo}");
    }

    private void EditSelectedTemplateItem()
    {
        var tpl = CurrentTemplateRow();
        if (tpl == null || gridPlantillaItems?.CurrentRow == null) return;

        int index = gridPlantillaItems.CurrentRow.Index;
        if (index < 0 || index >= tpl.Items.Count) return;

        var item = tpl.Items[index];
        var copy = CloneTemplateItem(item);

        bool ok = IsTemplateReference(item)
            ? EditTemplateReferenceDialog(copy, "Editar sub-plantilla", tpl.Nombre)
            : EditTemplateItemDialog(copy, "Editar insumo de plantilla");

        if (!ok) return;

        item.Clase = copy.Clase;
        item.Codigo = copy.Codigo;
        item.SubPlantilla = copy.SubPlantilla;
        item.Tipo = copy.Tipo;
        item.Factor = copy.Factor;
        item.Minimo = copy.Minimo;
        LoadPlantillaItemsByName(tpl.Nombre);
        if (index >= 0 && index < gridPlantillaItems.Rows.Count)
            gridPlantillaItems.CurrentCell = gridPlantillaItems.Rows[index].Cells["Codigo"];
        _deps.Host.SetStatus($"Insumo actualizado: {item.Codigo}");
    }

    private void DeleteSelectedTemplateItem()
    {
        var tpl = CurrentTemplateRow();
        if (tpl == null || gridPlantillaItems?.CurrentRow == null) return;

        int index = gridPlantillaItems.CurrentRow.Index;
        if (index < 0 || index >= tpl.Items.Count) return;

        var item = tpl.Items[index];
        if (MessageBox.Show($"¿Eliminar insumo de la plantilla?\n\n{item.Codigo}", "Eliminar insumo", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        tpl.Items.RemoveAt(index);
        LoadPlantillaItemsByName(tpl.Nombre);
        _deps.Host.SetStatus("Insumo eliminado de la plantilla.");
    }

    private void AddTemplateSubTemplate()
    {
        var tpl = CurrentTemplateRow();
        if (tpl == null)
        {
            _deps.Host.ShowToast("Plantillas", "Primero crea o selecciona una plantilla.", ToastKind.Info);
            return;
        }

        var item = new TemplateItemRow { Clase = "PLANTILLA", Codigo = "", SubPlantilla = "", Tipo = "TPL", Factor = 1m, Minimo = 0m };
        if (!EditTemplateReferenceDialog(item, "Agregar sub-plantilla", tpl.Nombre)) return;

        tpl.Items.Add(item);
        LoadPlantillasGrid();
        SelectTemplateRowByName(tpl.Nombre);
        LoadPlantillaItemsByName(tpl.Nombre);
        _deps.Host.SetStatus($"Sub-plantilla agregada: {TemplateReferenceName(item)}");
    }

    private bool EditTemplateReferenceDialog(TemplateItemRow item, string title, string parentTemplateName)
    {
        string parent = (parentTemplateName ?? "").Trim();
        string currentChild = TemplateReferenceName(item);

        var options = Plantillas
            .Where(p => !string.Equals(p.Nombre.Trim(), parent, StringComparison.OrdinalIgnoreCase))
            .Where(p => !WouldCreateTemplateCycle(parent, p.Nombre))
            .Select(p => p.Nombre)
            .OrderBy(x => x)
            .ToList();

        if (!string.IsNullOrWhiteSpace(currentChild) &&
            !options.Any(x => string.Equals(x, currentChild, StringComparison.OrdinalIgnoreCase)) &&
            !string.Equals(currentChild, parent, StringComparison.OrdinalIgnoreCase))
            options.Insert(0, currentChild);

        if (options.Count == 0)
        {
            MessageBox.Show("No hay sub-plantillas disponibles.\n\nCrea otra plantilla primero o revisa que no se forme un ciclo.",
                "Plantillas jerárquicas", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        using var form = new Form
        {
            Text = title, StartPosition = FormStartPosition.CenterParent, Size = new Size(590, 310),
            MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog, BackColor = AppTheme.Panel
        };

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        form.Controls.Add(table);

        TextBox Txt(string value) => new MaterialTextBox { Dock = DockStyle.Fill, Text = value, BorderStyle = BorderStyle.None };
        Label Lbl(string text) => new Label { Dock = DockStyle.Fill, Text = text, TextAlign = ContentAlignment.MiddleLeft, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold) };

        var cboTemplate = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboTemplate.Items.AddRange(options.Cast<object>().ToArray());
        if (!string.IsNullOrWhiteSpace(currentChild)) cboTemplate.SelectedItem = options.FirstOrDefault(x => string.Equals(x, currentChild, StringComparison.OrdinalIgnoreCase));
        if (cboTemplate.SelectedIndex < 0) cboTemplate.SelectedIndex = 0;

        var txtFactor = Txt(item.Factor.ToString("N3"));
        var txtMinimo = Txt(item.Minimo.ToString("N2"));

        table.Controls.Add(Lbl("Sub-plantilla"), 0, 0);
        table.Controls.Add(cboTemplate, 1, 0);
        table.Controls.Add(Lbl("Factor"), 0, 1);
        table.Controls.Add(txtFactor, 1, 1);
        table.Controls.Add(Lbl("Mínimo"), 0, 2);
        table.Controls.Add(txtMinimo, 1, 2);

        table.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Usa una sub-plantilla para armar recetas compuestas. Ejemplo: Canalización completa = PVC + cableado + cajas + montaje.", ForeColor = AppTheme.Muted, BackColor = AppTheme.Panel, Font = AppTheme.Fonts.BodySmall() }, 0, 3);
        table.SetColumnSpan(table.GetControlFromPosition(0, 3)!, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.AddRange(new Control[] { ok, cancel });
        table.Controls.Add(buttons, 0, 5);
        table.SetColumnSpan(buttons, 2);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return false;

        string childName = Convert.ToString(cboTemplate.SelectedItem) ?? "";
        if (string.IsNullOrWhiteSpace(childName))
        {
            _deps.Host.ShowToast("Plantillas", "Debes seleccionar una sub-plantilla.", ToastKind.Warning);
            return false;
        }

        if (WouldCreateTemplateCycle(parent, childName))
        {
            MessageBox.Show("No se puede agregar esa sub-plantilla porque produciría un ciclo.\n\nEjemplo inválido: A contiene B y B contiene A.",
                "Plantillas jerárquicas", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        item.Clase = "PLANTILLA";
        item.Codigo = childName.Trim();
        item.SubPlantilla = childName.Trim();
        item.Tipo = "TPL";
        item.Factor = ParseDecimal(txtFactor.Text);
        item.Minimo = ParseDecimal(txtMinimo.Text);
        if (item.Factor <= 0) item.Factor = 1m;
        if (item.Minimo < 0) item.Minimo = 0m;
        return true;
    }

    private static bool IsTemplateReference(TemplateItemRow item)
    {
        if (item == null) return false;
        return string.Equals((item.Clase ?? "").Trim(), "PLANTILLA", StringComparison.OrdinalIgnoreCase)
            || string.Equals((item.Tipo ?? "").Trim(), "TPL", StringComparison.OrdinalIgnoreCase);
    }

    private static string TemplateReferenceName(TemplateItemRow item)
    {
        if (item == null) return "";
        string name = (item.SubPlantilla ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name)) name = (item.Codigo ?? "").Trim();
        return name;
    }

    private TemplateRow? FindTemplateByName(string name)
        => Plantillas.FirstOrDefault(p => string.Equals(p.Nombre.Trim(), (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

    private static TemplateItemRow CloneTemplateItem(TemplateItemRow item)
        => new TemplateItemRow
        {
            Clase = string.IsNullOrWhiteSpace(item.Clase) ? "MATERIAL" : item.Clase,
            Codigo = item.Codigo,
            SubPlantilla = item.SubPlantilla,
            Tipo = item.Tipo,
            Factor = item.Factor,
            Minimo = item.Minimo
        };

    private bool WouldCreateTemplateCycle(string parentTemplateName, string childTemplateName)
    {
        string parent = (parentTemplateName ?? "").Trim();
        string child = (childTemplateName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(parent) || string.IsNullOrWhiteSpace(child)) return false;
        if (string.Equals(parent, child, StringComparison.OrdinalIgnoreCase)) return true;

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool Visit(string name)
        {
            if (string.Equals(name, parent, StringComparison.OrdinalIgnoreCase)) return true;
            if (!visited.Add(name)) return false;

            var tpl = FindTemplateByName(name);
            if (tpl == null) return false;

            foreach (var item in tpl.Items.Where(IsTemplateReference))
            {
                string next = TemplateReferenceName(item);
                if (!string.IsNullOrWhiteSpace(next) && Visit(next)) return true;
            }
            return false;
        }

        return Visit(child);
    }

    private bool EditTemplateDialog(TemplateRow tpl, string title, string? originalName)
    {
        using var form = new Form
        {
            Text = title, StartPosition = FormStartPosition.CenterParent, Size = new Size(650, 380),
            MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog, BackColor = AppTheme.Panel
        };

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 6; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        form.Controls.Add(table);

        TextBox Txt(string value) => new MaterialTextBox { Dock = DockStyle.Fill, Text = value, BorderStyle = BorderStyle.None };
        Label Lbl(string text) => new Label { Dock = DockStyle.Fill, Text = text, TextAlign = ContentAlignment.MiddleLeft, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold) };

        var txtNombre = Txt(tpl.Nombre);
        var txtDesc = Txt(tpl.Descripcion);
        var txtUnidad = Txt(tpl.UnidadBase);
        var txtArea = Txt(tpl.Area);
        var txtKeywords = Txt(tpl.Keywords);

        (string label, TextBox box)[] rows =
        {
            ("Nombre", txtNombre), ("Descripción", txtDesc), ("Unidad base", txtUnidad), ("Área", txtArea), ("Keywords", txtKeywords)
        };

        for (int i = 0; i < rows.Length; i++)
        {
            table.Controls.Add(Lbl(rows[i].label), 0, i);
            table.Controls.Add(rows[i].box, 1, i);
        }

        table.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Keywords: palabras para sugerir esta plantilla automáticamente. Ejemplo: pvc, canalización, enchufe.",
            ForeColor = AppTheme.Muted, BackColor = AppTheme.Panel, Font = AppTheme.Fonts.BodySmall()
        }, 0, 5);
        table.SetColumnSpan(table.GetControlFromPosition(0, 5)!, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.AddRange(new Control[] { ok, cancel });
        table.Controls.Add(buttons, 0, 6);
        table.SetColumnSpan(buttons, 2);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return false;

        string name = txtNombre.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            _deps.Host.ShowToast("Plantillas", "La plantilla necesita un nombre.", ToastKind.Warning);
            return false;
        }

        bool duplicated = Plantillas.Any(p =>
            !string.Equals(p.Nombre.Trim(), originalName ?? "", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(p.Nombre.Trim(), name, StringComparison.OrdinalIgnoreCase));

        if (duplicated)
        {
            _deps.Host.ShowToast("Plantillas", "Ya existe una plantilla con ese nombre.", ToastKind.Warning);
            return false;
        }

        tpl.Nombre = name;
        tpl.Descripcion = string.IsNullOrWhiteSpace(txtDesc.Text) ? name : txtDesc.Text.Trim();
        tpl.UnidadBase = string.IsNullOrWhiteSpace(txtUnidad.Text) ? "ML" : txtUnidad.Text.Trim().ToUpperInvariant();
        tpl.Area = string.IsNullOrWhiteSpace(txtArea.Text) ? "General" : txtArea.Text.Trim();
        tpl.Keywords = txtKeywords.Text.Trim();
        return true;
    }

    private bool EditTemplateItemDialog(TemplateItemRow item, string title)
    {
        using var form = new Form
        {
            Text = title, StartPosition = FormStartPosition.CenterParent, Size = new Size(560, 310),
            MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog, BackColor = AppTheme.Panel
        };

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = AppTheme.Pad(AppTheme.SpaceMD), BackColor = AppTheme.Panel };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        form.Controls.Add(table);

        TextBox Txt(string value) => new MaterialTextBox { Dock = DockStyle.Fill, Text = value, BorderStyle = BorderStyle.None };
        Label Lbl(string text) => new Label { Dock = DockStyle.Fill, Text = text, TextAlign = ContentAlignment.MiddleLeft, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold) };

        var txtCodigo = Txt(item.Codigo);
        var cboTipo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboTipo.Items.AddRange(new object[] { "MAT", "MO", "OTRO" });
        cboTipo.SelectedItem = string.IsNullOrWhiteSpace(item.Tipo) ? "MAT" : item.Tipo;
        if (cboTipo.SelectedIndex < 0) cboTipo.SelectedIndex = 0;
        var txtFactor = Txt(item.Factor.ToString("N3"));
        var txtMinimo = Txt(item.Minimo.ToString("N2"));

        table.Controls.Add(Lbl("Código"), 0, 0);
        table.Controls.Add(txtCodigo, 1, 0);
        table.Controls.Add(Lbl("Tipo"), 0, 1);
        table.Controls.Add(cboTipo, 1, 1);
        table.Controls.Add(Lbl("Factor"), 0, 2);
        table.Controls.Add(txtFactor, 1, 2);
        table.Controls.Add(Lbl("Mínimo"), 0, 3);
        table.Controls.Add(txtMinimo, 1, 3);

        table.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "El código debe existir en la lista de precios para traer descripción y unidad automáticamente.",
            ForeColor = AppTheme.Muted, BackColor = AppTheme.Panel, Font = AppTheme.Fonts.BodySmall()
        }, 0, 4);
        table.SetColumnSpan(table.GetControlFromPosition(0, 4)!, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, BackColor = AppTheme.Panel };
        var ok = ActionButton("Guardar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        var cancel = ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        ok.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.AddRange(new Control[] { ok, cancel });
        table.Controls.Add(buttons, 0, 5);
        table.SetColumnSpan(buttons, 2);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return false;

        string code = txtCodigo.Text.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            _deps.Host.ShowToast("Plantillas", "Debes ingresar un código de material.", ToastKind.Warning);
            return false;
        }

        item.Clase = "MATERIAL";
        item.Codigo = code;
        item.SubPlantilla = "";
        item.Tipo = Convert.ToString(cboTipo.SelectedItem) ?? "MAT";
        item.Factor = ParseDecimal(txtFactor.Text);
        item.Minimo = ParseDecimal(txtMinimo.Text);
        if (item.Factor <= 0) item.Factor = 1m;
        if (item.Minimo < 0) item.Minimo = 0m;
        return true;
    }

    private List<CubicacionRow> BuildCubicacionRowsFromTemplate(TemplateRow tpl, ItemizadoRow partida, out List<string> warnings)
    {
        var result = _deps.Services.Template.BuildCubicacionRowsFromTemplate(tpl, partida, Plantillas, Materiales);
        warnings = result.Warnings;
        return result.Rows;
    }

    private void ExpandTemplateToCubicacionRows(TemplateRow tpl, decimal baseQuantity, string itemId, List<CubicacionRow> rows, List<string> warnings, HashSet<string> stack)
    {
        if (tpl == null) return;
        if (!stack.Add(tpl.Nombre))
        {
            warnings.Add($"Ciclo detectado en plantilla: {tpl.Nombre}");
            return;
        }

        foreach (var item in tpl.Items)
        {
            decimal factor = item.Factor <= 0 ? 1m : item.Factor;
            decimal qty = baseQuantity * factor;
            if (qty < item.Minimo) qty = item.Minimo;

            if (IsTemplateReference(item))
            {
                string childName = TemplateReferenceName(item);
                var child = FindTemplateByName(childName);
                if (child == null)
                {
                    warnings.Add($"Sub-plantilla no encontrada: {childName}");
                    continue;
                }
                ExpandTemplateToCubicacionRows(child, qty, itemId, rows, warnings, stack);
                continue;
            }

            var mat = Materiales.FirstOrDefault(m => string.Equals(m.Codigo.Trim(), item.Codigo.Trim(), StringComparison.OrdinalIgnoreCase));
            if (mat == null)
            {
                warnings.Add($"Material no encontrado: {item.Codigo}");
                continue;
            }

            rows.Add(new CubicacionRow
            {
                ItemId = itemId,
                Tipo = string.IsNullOrWhiteSpace(item.Tipo) ? "MAT" : item.Tipo,
                Codigo = mat.Codigo,
                Descripcion = mat.Descripcion,
                Unidad = mat.Unidad,
                Cantidad = qty,
                MatUf = mat.MatUf,
                MoUf = mat.MoUf,
                Area = string.IsNullOrWhiteSpace(tpl.Area) ? "General" : tpl.Area
            });
        }

        stack.Remove(tpl.Nombre);
    }

    private static List<CubicacionRow> MergeTemplateRows(List<CubicacionRow> rows)
    {
        return rows
            .GroupBy(x => new
            {
                Codigo = (x.Codigo ?? "").Trim().ToUpperInvariant(),
                Tipo = (x.Tipo ?? "").Trim().ToUpperInvariant(),
                Unidad = (x.Unidad ?? "").Trim().ToUpperInvariant(),
                Area = (x.Area ?? "").Trim().ToUpperInvariant(),
                x.MatUf,
                x.MoUf
            })
            .Select(g =>
            {
                var first = g.First();
                return new CubicacionRow
                {
                    ItemId = first.ItemId,
                    Tipo = first.Tipo,
                    Codigo = first.Codigo,
                    Descripcion = first.Descripcion,
                    Unidad = first.Unidad,
                    Cantidad = g.Sum(x => x.Cantidad),
                    MatUf = first.MatUf,
                    MoUf = first.MoUf,
                    Area = first.Area
                };
            })
            .OrderBy(x => x.Tipo)
            .ThenBy(x => x.Codigo)
            .ToList();
    }

    private string UniqueTemplateName(string baseName)
    {
        string name = baseName;
        int i = 2;
        while (Plantillas.Any(p => string.Equals(p.Nombre.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            name = $"{baseName} {i}";
            i++;
        }
        return name;
    }

    private void SelectTemplateRowByName(string name)
    {
        if (gridPlantillas == null || string.IsNullOrWhiteSpace(name)) return;

        foreach (DataGridViewRow row in gridPlantillas.Rows)
        {
            if (row.IsNewRow) continue;
            string rowName = Convert.ToString(row.Cells["Nombre"].Value) ?? "";
            if (!string.Equals(rowName.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) continue;

            gridPlantillas.CurrentCell = row.Cells["Nombre"];
            row.Selected = true;
            currentTemplate = rowName.Trim();
            _deps.OnTemplateChanged(currentTemplate);
            LoadPlantillaItemsByName(currentTemplate);
            return;
        }
    }

    // ── UI factory helpers ────────────────────────────────────────────────

    private Panel CleanCard(string title, string subtitle = "")
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Padding = new Padding(0) };
        var titleLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 36,
            Text = title,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            ForeColor = AppTheme.TextDark,
            Padding = AppTheme.Pad(AppTheme.SpaceMD, 6, 0, 0),
            BackColor = AppTheme.Panel
        };
        card.Controls.Add(titleLabel);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var subLabel = new Label
            {
                Dock = DockStyle.Top, Height = 24, Text = subtitle,
                Font = AppTheme.Fonts.BodySmall(), ForeColor = AppTheme.Muted,
                Padding = AppTheme.Pad(AppTheme.SpaceMD, 0, 0, 2), BackColor = AppTheme.Panel
            };
            card.Controls.Add(subLabel);
        }
        return card;
    }

    private DataGridView MakeGrid()
    {
        return new DataGridView
        {
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToOrderColumns = false,
            AllowUserToResizeColumns = true,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.None,
            GridColor = AppTheme.Border,
            Font = AppTheme.Fonts.Body(),
            RowTemplate = new DataGridViewRow { Height = 26, MinimumHeight = 24 },
            AutoGenerateColumns = false,
            VirtualMode = false
        };
    }

    private static Button ActionButton(string text, Color bg, Color fg, int width)
    {
        return new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = fg,
            Width = width,
            Height = 30,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            FlatAppearance = { BorderColor = AppTheme.Navy, BorderSize = fg == AppTheme.Navy && bg == AppTheme.Panel ? 2 : 0 },
            Cursor = Cursors.Hand,
            Margin = AppTheme.Pad(0, 0, 4, 0)
        };
    }

    private static decimal ParseDecimal(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0m;
        value = value.Trim().Replace("$", "").Replace(",", "").Replace(" ", "");
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal result)) return result;
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.GetCultureInfo("es-CL"), out result)) return result;
        return 0m;
    }

    private void UpdateGridEmptyState(DataGridView grid, string key, string title, string subtitle, string actionLabel, Action? action, bool forceVisible = false)
    {
        if (grid == null || grid.IsDisposed) return;
        if (grid.Rows.Count > 0 && !forceVisible) return;
    }
}

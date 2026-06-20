using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed class ConjuntosWorkspacePage : WorkspacePageBase
{
    private readonly ConjuntosPageDeps _deps;
    private readonly ConjuntoElectricoService _service = new();
    private readonly DataGridView _gridConjuntos = new();
    private readonly DataGridView _gridRecursos = new();
    private string _currentId = "";

    private List<ConjuntoElectricoRow> Conjuntos => _deps.Session.ConjuntosElectricos;
    private List<MaterialRow> Materiales => _deps.Session.Materiales;

    public override NavigationPage Page => NavigationPage.ConjuntosElectricos;

    public ConjuntosWorkspacePage(ConjuntosPageDeps deps)
    {
        _deps = deps ?? throw new ArgumentNullException(nameof(deps));
        Dock = DockStyle.Fill;
        BackColor = AppTheme.Bg;
        BuildUi();
        ConfigureConjuntosColumns();
        ConfigureRecursosColumns();
        RefreshGrids();
    }

    public override void OnNavigatedTo() => RefreshGrids();

    private void BuildUi()
    {
        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = AppTheme.Bg };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
        Controls.Add(main);

        var left = Card("BIBLIOTECA DE CONJUNTOS", "Assemblies eléctricos con recursos, MO, merma y herramientas");
        var right = Card("RECURSOS DEL CONJUNTO", "Materiales y mano de obra por unidad de partida");
        main.Controls.Add(left, 0, 0);
        main.Controls.Add(right, 1, 0);

        var leftBar = Toolbar(
            ("+ Nuevo", AddConjunto, true, false),
            ("Duplicar", DuplicateConjunto, false, false),
            ("Eliminar", DeleteConjunto, false, true),
            ("Aplicar masivo…", ShowBulkApply, false, false),
            ("Importar", ImportJson, false, false),
            ("Exportar", ExportJson, false, false));
        left.Controls.Add(leftBar);
        leftBar.BringToFront();

        _gridConjuntos.Dock = DockStyle.Fill;
        _gridConjuntos.ReadOnly = true;
        _gridConjuntos.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _gridConjuntos.SelectionChanged += (_, _) => SelectConjunto();
        _gridConjuntos.CellDoubleClick += (_, _) => EditConjunto();
        left.Controls.Add(_gridConjuntos);
        _gridConjuntos.BringToFront();

        var rightBar = Toolbar(
            ("+ Recurso", AddRecurso, true, false),
            ("Editar", EditRecurso, false, false),
            ("Quitar", RemoveRecurso, false, true));
        right.Controls.Add(rightBar);
        rightBar.BringToFront();

        _gridRecursos.Dock = DockStyle.Fill;
        _gridRecursos.ReadOnly = true;
        _gridRecursos.CellDoubleClick += (_, _) => EditRecurso();
        right.Controls.Add(_gridRecursos);
        _gridRecursos.BringToFront();
    }

    private static Panel Card(string title, string subtitle)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Panel, Padding = AppTheme.Pad(12, 48, 12, 12), Margin = AppTheme.Pad(6) };
        panel.Controls.Add(new Label { Dock = DockStyle.Top, Height = 22, Text = title, Font = AppTheme.Fonts.Table(FontStyle.Bold), ForeColor = AppTheme.Navy });
        panel.Controls.Add(new Label { Dock = DockStyle.Top, Height = 18, Text = subtitle, Font = AppTheme.Fonts.Caption(), ForeColor = AppTheme.Muted });
        return panel;
    }

    private static FlowLayoutPanel Toolbar(params (string Text, Action Action, bool primary, bool danger)[] buttons)
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false, Padding = AppTheme.Pad(0, 4, 0, 6) };
        foreach (var (text, action, primary, danger) in buttons)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                Height = AppTheme.Metrics.ButtonHeight,
                Margin = AppTheme.Pad(0, 0, 6, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = danger ? AppTheme.Red : primary ? AppTheme.Navy : AppTheme.Panel,
                ForeColor = danger || primary ? AppTheme.OnPrimary : AppTheme.TextDark
            };
            btn.FlatAppearance.BorderColor = AppTheme.Border;
            btn.Click += (_, _) => action();
            bar.Controls.Add(btn);
        }
        return bar;
    }

    private void ConfigureConjuntosColumns()
    {
        _gridConjuntos.Columns.Add("Codigo", "CÓDIGO");
        _gridConjuntos.Columns.Add("Nombre", "NOMBRE");
        _gridConjuntos.Columns.Add("Tipo", "TIPO");
        _gridConjuntos.Columns.Add("Version", "VER.");
        _gridConjuntos.Columns.Add("Recursos", "REC.");
        _gridConjuntos.Columns.Add("Unidad", "UNI");
    }

    private void RefreshGrids()
    {
        _gridConjuntos.Rows.Clear();
        foreach (var c in Conjuntos.OrderBy(x => x.Codigo, StringComparer.OrdinalIgnoreCase))
        {
            int idx = _gridConjuntos.Rows.Add(c.Codigo, c.Nombre, c.TipoConjunto, c.Version, c.Recursos.Count, c.Unidad);
            _gridConjuntos.Rows[idx].Tag = c.Id;
        }

        if (!string.IsNullOrWhiteSpace(_currentId))
            SelectRowById(_currentId);
        else if (_gridConjuntos.Rows.Count > 0)
        {
            _gridConjuntos.Rows[0].Selected = true;
            _currentId = Convert.ToString(_gridConjuntos.Rows[0].Tag) ?? "";
        }

        LoadRecursosGrid();
    }

    private void SelectConjunto()
    {
        if (_gridConjuntos.CurrentRow?.Tag is string id)
            _currentId = id;
        LoadRecursosGrid();
    }

    private void SelectRowById(string id)
    {
        foreach (DataGridViewRow row in _gridConjuntos.Rows)
        {
            if (string.Equals(Convert.ToString(row.Tag), id, StringComparison.OrdinalIgnoreCase))
            {
                row.Selected = true;
                _gridConjuntos.CurrentCell = row.Cells[0];
                _currentId = id;
                return;
            }
        }
    }

    private ConjuntoElectricoRow? CurrentConjunto()
        => Conjuntos.FirstOrDefault(c => string.Equals(c.Id, _currentId, StringComparison.OrdinalIgnoreCase));

    private void ConfigureRecursosColumns()
    {
        _gridRecursos.Columns.Add("Tipo", "TIPO");
        _gridRecursos.Columns.Add("Codigo", "CÓDIGO");
        _gridRecursos.Columns.Add("Descripcion", "DESCRIPCIÓN");
        _gridRecursos.Columns.Add("Rend", "REND.");
        _gridRecursos.Columns.Add("Factor", "FACTOR");
        _gridRecursos.Columns.Add("Merma", "MERMA %");
    }

    private void LoadRecursosGrid()
    {
        _gridRecursos.Rows.Clear();

        var conjunto = CurrentConjunto();
        if (conjunto == null) return;

        foreach (var r in conjunto.Recursos)
        {
            var mat = Materiales.FirstOrDefault(m => string.Equals(m.Codigo, r.Codigo, StringComparison.OrdinalIgnoreCase));
            int idx = _gridRecursos.Rows.Add(r.Tipo, r.Codigo, mat?.Descripcion ?? r.Descripcion, r.Rendimiento, r.Factor, r.MermaPct);
            _gridRecursos.Rows[idx].Tag = r.Id;
        }
    }

    private void AddConjunto()
    {
        var row = new ConjuntoElectricoRow
        {
            Codigo = UniqueCode("CONJ"),
            Nombre = "Nuevo conjunto",
            TipoConjunto = ConjuntoTipo.General,
            Unidad = Unidades.UN
        };
        if (!EditConjuntoDialog(row, "Nuevo conjunto")) return;
        _deps.Host.PushUndoPoint("Crear conjunto eléctrico");
        Conjuntos.Add(row);
        _currentId = row.Id;
        MarkDirty();
        RefreshGrids();
    }

    private void EditConjunto()
    {
        var row = CurrentConjunto();
        if (row == null) return;
        if (!EditConjuntoDialog(row, "Editar conjunto")) return;
        _deps.Host.PushUndoPoint("Editar conjunto eléctrico");
        _service.TouchVersion(row);
        MarkDirty();
        RefreshGrids();
    }

    private void DuplicateConjunto()
    {
        var source = CurrentConjunto();
        if (source == null) return;
        var copy = JsonSerializer.Deserialize<ConjuntoElectricoRow>(JsonSerializer.Serialize(source)) ?? new ConjuntoElectricoRow();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Codigo = UniqueCode(source.Codigo + "_COPIA");
        copy.Nombre = source.Nombre + " (copia)";
        copy.Version = 1;
        _deps.Host.PushUndoPoint("Duplicar conjunto eléctrico");
        Conjuntos.Add(copy);
        _currentId = copy.Id;
        MarkDirty();
        RefreshGrids();
    }

    private void DeleteConjunto()
    {
        var row = CurrentConjunto();
        if (row == null) return;
        if (MessageBox.Show(_deps.Host.OwnerForm, $"¿Eliminar conjunto «{row.Nombre}»?", "Eliminar conjunto", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        _deps.Host.PushUndoPoint("Eliminar conjunto eléctrico");
        Conjuntos.RemoveAll(c => string.Equals(c.Id, row.Id, StringComparison.OrdinalIgnoreCase));
        _currentId = "";
        MarkDirty();
        RefreshGrids();
    }

    private void AddRecurso()
    {
        var conjunto = CurrentConjunto();
        if (conjunto == null) return;
        var recurso = new ConjuntoRecursoRow { Tipo = ApuTipoRecurso.MAT, Factor = 1m, Rendimiento = 1m };
        if (!EditRecursoDialog(recurso)) return;
        _deps.Host.PushUndoPoint("Agregar recurso a conjunto");
        conjunto.Recursos.Add(recurso);
        _service.TouchVersion(conjunto);
        MarkDirty();
        LoadRecursosGrid();
    }

    private void EditRecurso()
    {
        var conjunto = CurrentConjunto();
        if (conjunto == null || _gridRecursos.CurrentRow?.Tag is not string id) return;
        var recurso = conjunto.Recursos.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
        if (recurso == null) return;
        if (!EditRecursoDialog(recurso)) return;
        _deps.Host.PushUndoPoint("Editar recurso de conjunto");
        _service.TouchVersion(conjunto);
        MarkDirty();
        LoadRecursosGrid();
    }

    private void RemoveRecurso()
    {
        var conjunto = CurrentConjunto();
        if (conjunto == null || _gridRecursos.CurrentRow?.Tag is not string id) return;
        _deps.Host.PushUndoPoint("Quitar recurso de conjunto");
        conjunto.Recursos.RemoveAll(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
        _service.TouchVersion(conjunto);
        MarkDirty();
        LoadRecursosGrid();
    }

    private void ShowBulkApply()
    {
        var conjunto = CurrentConjunto();
        if (Conjuntos.Count == 0)
        {
            _deps.Host.ShowToast("Sin conjuntos", "Crea o importa un conjunto antes de aplicar.", ToastKind.Info);
            return;
        }

        using var dialog = new ConjuntoBulkApplyForm(Conjuntos, _deps.Session.Itemizado, conjunto?.Id);
        if (dialog.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK || dialog.SelectedConjunto == null) return;

        _deps.Host.PushUndoPoint("Aplicar conjunto masivo");
        var result = _service.ApplyBulk(
            dialog.SelectedConjunto,
            dialog.SelectedPartidas,
            _deps.Session.Cubicacion,
            _deps.Session.Apus,
            Materiales,
            dialog.ApplyMode,
            dialog.ReplaceCubicacion);

        MarkDirty("cubicacion", "apu", "conjuntos_electricos");
        string warn = result.Warnings.Count > 0 ? $" · {result.Warnings.Count} advertencias" : "";
        _deps.Host.ShowToast(
            "Conjunto aplicado",
            $"{result.PartidasProcesadas:N0} partidas · {result.FilasCubicacion:N0} filas · {result.ApusActualizados:N0} APU{warn}",
            ToastKind.Success);
        if (result.Warnings.Count > 0)
            _deps.Host.ShowToast("Advertencias", result.Warnings[0] + (result.Warnings.Count > 1 ? $" (+{result.Warnings.Count - 1} más)" : ""), ToastKind.Warning);
    }

    private void ImportJson()
    {
        using var dlg = new OpenFileDialog { Filter = "Biblioteca conjuntos (*.json)|*.json", Title = "Importar conjuntos eléctricos" };
        if (dlg.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return;
        var file = JsonSerializer.Deserialize<ConjuntoLibraryFile>(File.ReadAllText(dlg.FileName));
        if (file?.Conjuntos == null || file.Conjuntos.Count == 0)
        {
            _deps.Host.ShowToast("Importar conjuntos", "No hay conjuntos válidos en el archivo.", ToastKind.Warning);
            return;
        }
        _deps.Host.PushUndoPoint("Importar conjuntos eléctricos");
        foreach (var c in file.Conjuntos)
        {
            c.Id = Guid.NewGuid().ToString("N");
            Conjuntos.Add(c);
        }
        MarkDirty();
        RefreshGrids();
    }

    private void ExportJson()
    {
        if (Conjuntos.Count == 0) return;
        using var dlg = new SaveFileDialog { Filter = "Biblioteca conjuntos (*.json)|*.json", FileName = "ConjuntosElectricos.json" };
        if (dlg.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return;
        var file = new ConjuntoLibraryFile
        {
            ExportedAt = AppClock.Now,
            SourceProject = _deps.Session.ProjectInfo.Nombre,
            Conjuntos = Conjuntos.Select(c => JsonSerializer.Deserialize<ConjuntoElectricoRow>(JsonSerializer.Serialize(c))!).ToList()
        };
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(file, new JsonSerializerOptions { WriteIndented = true }));
        _deps.Host.ShowToast("Conjuntos exportados", $"{Conjuntos.Count:N0} conjuntos guardados.", ToastKind.Success);
    }

    private bool EditConjuntoDialog(ConjuntoElectricoRow row, string title)
    {
        using var form = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(520, 360), BackColor = AppTheme.Panel };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = AppTheme.Pad(12), RowCount = 8 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 8; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        var txtCodigo = new TextBox { Text = row.Codigo, Dock = DockStyle.Fill };
        var txtNombre = new TextBox { Text = row.Nombre, Dock = DockStyle.Fill };
        var cboTipo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboTipo.Items.AddRange(ConjuntoTipo.All);
        cboTipo.SelectedItem = ConjuntoTipo.All.FirstOrDefault(t => string.Equals(t, row.TipoConjunto, StringComparison.OrdinalIgnoreCase)) ?? ConjuntoTipo.General;
        var txtUnidad = new TextBox { Text = row.Unidad, Dock = DockStyle.Fill };
        var txtKeywords = new TextBox { Text = row.Keywords, Dock = DockStyle.Fill };
        var numHerr = new NumericUpDown { DecimalPlaces = 2, Maximum = 100, Value = row.HerramientasPct, Dock = DockStyle.Left, Width = 90 };
        var numMerma = new NumericUpDown { DecimalPlaces = 2, Maximum = 100, Value = row.MermaPct, Dock = DockStyle.Left, Width = 90 };
        var txtDesc = new TextBox { Text = row.Descripcion, Dock = DockStyle.Fill, Multiline = true, Height = 60 };

        AddRow(layout, 0, "Código", txtCodigo);
        AddRow(layout, 1, "Nombre", txtNombre);
        AddRow(layout, 2, "Tipo", cboTipo);
        AddRow(layout, 3, "Unidad", txtUnidad);
        AddRow(layout, 4, "Keywords", txtKeywords);
        AddRow(layout, 5, "Herramientas %", numHerr);
        AddRow(layout, 6, "Merma %", numMerma);
        AddRow(layout, 7, "Descripción", txtDesc);
        form.Controls.Add(layout);

        var ok = new Button { Text = "Guardar", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 36 };
        form.Controls.Add(ok);
        form.AcceptButton = ok;
        if (form.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return false;

        row.Codigo = txtCodigo.Text.Trim();
        row.Nombre = txtNombre.Text.Trim();
        row.TipoConjunto = cboTipo.SelectedItem?.ToString() ?? ConjuntoTipo.General;
        row.Unidad = txtUnidad.Text.Trim();
        row.Keywords = txtKeywords.Text.Trim();
        row.HerramientasPct = numHerr.Value;
        row.MermaPct = numMerma.Value;
        row.Descripcion = txtDesc.Text.Trim();
        return !string.IsNullOrWhiteSpace(row.Codigo) && !string.IsNullOrWhiteSpace(row.Nombre);
    }

    private bool EditRecursoDialog(ConjuntoRecursoRow recurso)
    {
        using var form = new Form { Text = "Recurso del conjunto", StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(480, 300), BackColor = AppTheme.Panel };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = AppTheme.Pad(12), RowCount = 7 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 7; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        var cboTipo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboTipo.Items.AddRange(Enum.GetNames(typeof(ApuTipoRecurso)));
        cboTipo.SelectedItem = recurso.Tipo.ToString();
        var txtCodigo = new TextBox { Text = recurso.Codigo, Dock = DockStyle.Fill };
        var txtDesc = new TextBox { Text = recurso.Descripcion, Dock = DockStyle.Fill };
        var numRend = new NumericUpDown { DecimalPlaces = 4, Maximum = 100000, Value = Math.Max(0, recurso.Rendimiento), Width = 100 };
        var numFactor = new NumericUpDown { DecimalPlaces = 4, Maximum = 100000, Value = Math.Max(0, recurso.Factor), Width = 100 };
        var numMerma = new NumericUpDown { DecimalPlaces = 2, Maximum = 100, Value = Math.Max(0, recurso.MermaPct), Width = 100 };
        var numHh = new NumericUpDown { DecimalPlaces = 4, Maximum = 100000, Value = Math.Max(0, recurso.ValorHHUf), Width = 100 };

        AddRow(layout, 0, "Tipo", cboTipo);
        AddRow(layout, 1, "Código", txtCodigo);
        AddRow(layout, 2, "Descripción", txtDesc);
        AddRow(layout, 3, "Rendimiento", numRend);
        AddRow(layout, 4, "Factor", numFactor);
        AddRow(layout, 5, "Merma %", numMerma);
        AddRow(layout, 6, "Valor HH UF", numHh);
        form.Controls.Add(layout);
        var ok = new Button { Text = "Guardar", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = 36 };
        form.Controls.Add(ok);
        if (form.ShowDialog(_deps.Host.OwnerForm) != DialogResult.OK) return false;

        if (Enum.TryParse<ApuTipoRecurso>(cboTipo.SelectedItem?.ToString(), out var tipo))
            recurso.Tipo = tipo;
        recurso.Codigo = txtCodigo.Text.Trim();
        recurso.Descripcion = txtDesc.Text.Trim();
        recurso.Rendimiento = numRend.Value;
        recurso.Factor = numFactor.Value;
        recurso.MermaPct = numMerma.Value;
        recurso.ValorHHUf = numHh.Value;
        return true;
    }

    private static void AddRow(TableLayoutPanel layout, int row, string label, Control control)
    {
        layout.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private string UniqueCode(string seed)
    {
        string code = seed.Trim();
        int n = 1;
        while (Conjuntos.Any(c => string.Equals(c.Codigo, code, StringComparison.OrdinalIgnoreCase)))
            code = $"{seed.Trim()}_{++n}";
        return code;
    }

    private void MarkDirty() => _deps.Host.MarkProjectDirty("conjuntos_electricos");
    private void MarkDirty(params string[] scopes) => _deps.Host.MarkProjectDirty(scopes);

    private sealed class ConjuntoLibraryFile
    {
        public string Format { get; set; } = "PresupuestoElectrico.ConjuntoLibrary";
        public int Version { get; set; } = 1;
        public DateTime ExportedAt { get; set; } = AppClock.Now;
        public string SourceProject { get; set; } = "";
        public List<ConjuntoElectricoRow> Conjuntos { get; set; } = new();
    }
}

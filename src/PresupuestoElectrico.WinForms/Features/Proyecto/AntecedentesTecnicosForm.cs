using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class AntecedentesTecnicosForm : Form
{
    private readonly ProjectInfoRow _proyecto;
    private readonly List<AntecedenteTecnicoRow> _rows;
    private readonly AntecedentesTecnicosService _service = new();
    private readonly DataGridView _grid;
    private readonly DateTimePicker _fechaCorte;
    private readonly CheckBox _chkSinFecha;

    public AntecedentesTecnicosForm(ProjectInfoRow proyecto, string usuario)
    {
        _proyecto = proyecto ?? throw new ArgumentNullException(nameof(proyecto));
        _rows = (proyecto.AntecedentesTecnicos ?? new List<AntecedenteTecnicoRow>())
            .Select(CloneRow)
            .ToList();

        Text = "Antecedentes técnicos del presupuesto";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(1040, 520);
        ClientSize = new Size(1120, 620);
        BackColor = AppTheme.Panel;
        Font = AppTheme.Fonts.Body();

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            ColumnCount = 4,
            RowCount = 1,
            Padding = AppTheme.Pad(16, 10, 16, 4),
            BackColor = AppTheme.PanelSoft
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));

        _fechaCorte = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Dock = DockStyle.Fill,
            Enabled = proyecto.FechaCorteAntecedentes != null && proyecto.FechaCorteAntecedentes != DateTime.MinValue
        };
        if (_fechaCorte.Enabled)
            _fechaCorte.Value = proyecto.FechaCorteAntecedentes!.Value;

        _chkSinFecha = new CheckBox
        {
            Text = "Sin fecha de corte",
            AutoSize = true,
            Checked = !_fechaCorte.Enabled,
            Margin = AppTheme.Pad(0, 4, 0, 0)
        };
        _chkSinFecha.CheckedChanged += (_, _) => _fechaCorte.Enabled = !_chkSinFecha.Checked;

        header.Controls.Add(new Label
        {
            Text = "Fecha de corte",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(FontStyle.Bold)
        }, 0, 0);
        header.Controls.Add(_fechaCorte, 1, 0);
        header.Controls.Add(_chkSinFecha, 2, 0);
        header.Controls.Add(new Label
        {
            Text = $"Responsable por defecto: {usuario}",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption()
        }, 3, 0);
        Controls.Add(header);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = AppTheme.Pad(12, 4, 12, 4),
            BackColor = AppTheme.Panel
        };
        toolbar.Controls.Add(MakeButton("Agregar", () => AddNewRow()));
        toolbar.Controls.Add(MakeButton("Duplicar", () => DuplicateRow()));
        toolbar.Controls.Add(MakeButton("Quitar", RemoveSelectedRow, warning: true));
        toolbar.Controls.Add(MakeButton("Marcar vigente", () => MarkVigente()));
        Controls.Add(toolbar);

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            MultiSelect = false
        };
        _grid.CellValueChanged += (_, e) => OnCellChanged(e.RowIndex, e.ColumnIndex);
        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.IsCurrentCellDirty)
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        BuildColumns(usuario);
        LoadGrid();
        Controls.Add(_grid);
        _grid.BringToFront();

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = AppTheme.Pad(12, 8, 16, 12),
            BackColor = AppTheme.Panel
        };
        var btnOk = MakeButton("Guardar", SaveAndClose, primary: true);
        btnOk.DialogResult = DialogResult.None;
        footer.Controls.Add(btnOk);
        footer.Controls.Add(MakeButton("Cancelar", () => Close(), cancel: true));
        Controls.Add(footer);

        AcceptButton = btnOk;
        CancelButton = footer.Controls[1] as Button;
    }

    private void BuildColumns(string usuario)
    {
        var tipo = new DataGridViewComboBoxColumn
        {
            Name = "Tipo",
            HeaderText = "TIPO",
            DataSource = AntecedenteTecnicoTipo.All.ToList(),
            FillWeight = 90
        };
        _grid.Columns.Add(tipo);
        AddText("Codigo", "CÓDIGO", 80);
        AddText("Revision", "REV.", 45);
        AddText("Descripcion", "DESCRIPCIÓN", 140);
        AddText("Disciplina", "DISCIPLINA", 70);
        AddDate("FechaDocumento", "FECHA DOC.", 70);
        AddCheck("EsVigente", "VIGENTE", 45);
        AddCheck("IncluidoEnAlcance", "INCLUSIÓN", 55);
        AddCheck("EsExclusion", "EXCLUSIÓN", 55);
        AddCheck("EsSupuesto", "SUPUESTO", 55);
        AddCheck("EsPendienteMandante", "PENDIENTE", 60);
        AddText("ResponsableRevision", "RESPONSABLE", 80);
        AddText("Notas", "NOTAS", 100);

        void AddText(string name, string header, float weight)
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = weight });
        }

        void AddCheck(string name, string header, float weight)
        {
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = name, HeaderText = header, FillWeight = weight });
        }

        void AddDate(string name, string header, float weight)
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                ToolTipText = "Formato dd/MM/yyyy"
            });
        }

        if (_rows.Count == 0)
            AddNewRow(defaultUsuario: usuario);
    }

    private void LoadGrid()
    {
        _grid.Rows.Clear();
        foreach (var row in _rows)
        {
            int idx = _grid.Rows.Add(
                row.Tipo,
                row.Codigo,
                row.Revision,
                row.Descripcion,
                row.Disciplina,
                row.FechaDocumento.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture),
                row.EsVigente,
                row.IncluidoEnAlcance,
                row.EsExclusion,
                row.EsSupuesto,
                row.EsPendienteMandante,
                row.ResponsableRevision,
                row.Notas);
            _grid.Rows[idx].Tag = row;
        }
    }

    private void AddNewRow(string? defaultUsuario = null)
    {
        var row = new AntecedenteTecnicoRow
        {
            ResponsableRevision = defaultUsuario ?? "",
            RegistradoEn = DateTime.Now
        };
        _rows.Add(row);
        int idx = _grid.Rows.Add(
            row.Tipo, row.Codigo, row.Revision, row.Descripcion, row.Disciplina,
            row.FechaDocumento.ToString("dd/MM/yyyy", CultureInfo.CurrentCulture),
            row.EsVigente, row.IncluidoEnAlcance, row.EsExclusion, row.EsSupuesto,
            row.EsPendienteMandante, row.ResponsableRevision, row.Notas);
        _grid.Rows[idx].Tag = row;
        _grid.CurrentCell = _grid.Rows[idx].Cells["Codigo"];
    }

    private void DuplicateRow()
    {
        if (_grid.CurrentRow?.Tag is not AntecedenteTecnicoRow source) return;
        var copy = CloneRow(source);
        copy.Id = Guid.NewGuid().ToString("N");
        copy.RegistradoEn = DateTime.Now;
        _rows.Add(copy);
        LoadGrid();
    }

    private void RemoveSelectedRow()
    {
        if (_grid.CurrentRow?.Tag is not AntecedenteTecnicoRow row) return;
        _rows.Remove(row);
        _grid.Rows.Remove(_grid.CurrentRow);
    }

    private void MarkVigente()
    {
        if (_grid.CurrentRow?.Tag is not AntecedenteTecnicoRow row) return;
        row.EsVigente = true;
        _service.EnsureSingleVigenteRevision(_rows, row);
        LoadGrid();
    }

    private void OnCellChanged(int rowIndex, int columnIndex)
    {
        if (rowIndex < 0 || columnIndex < 0) return;
        if (_grid.Rows[rowIndex].Tag is not AntecedenteTecnicoRow row) return;

        string col = _grid.Columns[columnIndex].Name;
        object value = _grid.Rows[rowIndex].Cells[columnIndex].Value ?? "";

        switch (col)
        {
            case "Tipo": row.Tipo = Convert.ToString(value) ?? AntecedenteTecnicoTipo.Plano; break;
            case "Codigo": row.Codigo = Convert.ToString(value)?.Trim() ?? ""; break;
            case "Revision": row.Revision = Convert.ToString(value)?.Trim() ?? ""; break;
            case "Descripcion": row.Descripcion = Convert.ToString(value)?.Trim() ?? ""; break;
            case "Disciplina": row.Disciplina = Convert.ToString(value)?.Trim() ?? ""; break;
            case "FechaDocumento":
                if (DateTime.TryParseExact(Convert.ToString(value), "dd/MM/yyyy", CultureInfo.CurrentCulture, DateTimeStyles.None, out var fecha)
                    || DateTime.TryParse(Convert.ToString(value), out fecha))
                    row.FechaDocumento = fecha.Date;
                break;
            case "EsVigente":
                row.EsVigente = value is bool b && b;
                if (row.EsVigente) _service.EnsureSingleVigenteRevision(_rows, row);
                break;
            case "IncluidoEnAlcance": row.IncluidoEnAlcance = value is bool i && i; break;
            case "EsExclusion": row.EsExclusion = value is bool e && e; break;
            case "EsSupuesto": row.EsSupuesto = value is bool s && s; break;
            case "EsPendienteMandante": row.EsPendienteMandante = value is bool p && p; break;
            case "ResponsableRevision": row.ResponsableRevision = Convert.ToString(value)?.Trim() ?? ""; break;
            case "Notas": row.Notas = Convert.ToString(value)?.Trim() ?? ""; break;
        }
    }

    private void SaveAndClose()
    {
        _proyecto.FechaCorteAntecedentes = _chkSinFecha.Checked ? null : _fechaCorte.Value.Date;
        _proyecto.AntecedentesTecnicos = _rows
            .Where(r => !string.IsNullOrWhiteSpace(r.Codigo + r.Descripcion + r.Notas))
            .ToList();
        DialogResult = DialogResult.OK;
        Close();
    }

    private static AntecedenteTecnicoRow CloneRow(AntecedenteTecnicoRow source)
    {
        return new AntecedenteTecnicoRow
        {
            Id = source.Id,
            Tipo = source.Tipo,
            Codigo = source.Codigo,
            Revision = source.Revision,
            Descripcion = source.Descripcion,
            Disciplina = source.Disciplina,
            FechaDocumento = source.FechaDocumento,
            EsVigente = source.EsVigente,
            IncluidoEnAlcance = source.IncluidoEnAlcance,
            EsExclusion = source.EsExclusion,
            EsSupuesto = source.EsSupuesto,
            EsPendienteMandante = source.EsPendienteMandante,
            ResponsableRevision = source.ResponsableRevision,
            Notas = source.Notas,
            RutaArchivo = source.RutaArchivo,
            RegistradoEn = source.RegistradoEn
        };
    }

    private static Button MakeButton(string text, Action action, bool primary = false, bool warning = false, bool cancel = false)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Height = AppTheme.Metrics.ButtonHeight,
            Margin = AppTheme.Pad(4, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? AppTheme.Navy : warning ? AppTheme.State.Warning.Background : AppTheme.Panel,
            ForeColor = primary ? AppTheme.OnPrimary : warning ? AppTheme.State.Warning.Foreground : AppTheme.TextDark
        };
        btn.FlatAppearance.BorderColor = primary ? AppTheme.Navy : AppTheme.Border;
        if (cancel) btn.DialogResult = DialogResult.Cancel;
        btn.Click += (_, _) => action();
        return btn;
    }
}

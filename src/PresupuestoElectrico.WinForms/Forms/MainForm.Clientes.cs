using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private DataGridView gridClientesCrm = new();
    private DataGridView gridClienteProjectsCrm = new();
    private string crmFilter = "";

    private IReadOnlyList<string> GetCrmClientNames()
    {
        try
        {
            return ClientCrmStore.GetClientNames();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Cargar clientes CRM", showUser: false);
            return Array.Empty<string>();
        }
    }

    private AutoCompleteStringCollection BuildClientAutoCompleteSource()
    {
        var source = new AutoCompleteStringCollection();
        try
        {
            foreach (string name in GetCrmClientNames().Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
                source.Add(name);
        }
        catch
        {
            // El autocompletado nunca debe impedir editar el proyecto.
        }
        return source;
    }

    private void SyncCurrentProjectToCrm()
    {
        try
        {
            string client = string.IsNullOrWhiteSpace(currentClientName) ? "Cliente sin nombre" : currentClientName.Trim();
            if (client.Equals("Cliente sin nombre", StringComparison.OrdinalIgnoreCase)) return;

            var cost = GetCostBreakdown();
            ClientCrmStore.UpsertProjectSnapshot(
                client,
                currentProjectPath,
                ProjectTitle(),
                currentBudgetStatus,
                cost.Venta,
                projectModifiedAt == DateTime.MinValue ? DateTime.Now : projectModifiedAt);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Sincronizar CRM de clientes", showUser: false);
        }
    }

    private void ShowClientesCrm()
    {
        ClearWorkspaceControls();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = AppTheme.Bg,
            Padding = AppTheme.Pad(AppTheme.SpaceXS)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        workspace.Controls.Add(root);

        var headerCard = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = AppTheme.Pad(18, 12, 18, 12),
            Margin = AppTheme.Pad(0, 0, 0, 10)
        };
        root.Controls.Add(headerCard, 0, 0);

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.White
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        headerCard.Controls.Add(header);

        var title = new Label
        {
            Dock = DockStyle.Fill,
            Text = "CRM mínimo de clientes\nBase global fuera del .pepro · Autocompletado y estadísticas comerciales",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.Controls.Add(title, 0, 0);

        var searchPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(0, 12, 12, 12) };
        var search = new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            Text = crmFilter,
            PlaceholderText = "Buscar cliente, RUT, contacto o correo..."
        };
        search.TextChanged += (_, _) =>
        {
            crmFilter = search.Text.Trim();
            RefreshClientesCrmGrid();
        };
        searchPanel.Controls.Add(search);
        header.Controls.Add(searchPanel, 1, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.White,
            Padding = AppTheme.Pad(0, 12, 0, 0)
        };
        var add = ActionButton("+ Cliente", AppTheme.Navy, Color.White, 112);
        var edit = ActionButton("Editar", Color.White, AppTheme.Navy, 92);
        var sync = ActionButton("Sincronizar actual", Color.White, AppTheme.Navy, 158);
        add.Click += (_, _) =>
        {
            if (ShowClientEditorDialog(null, out var client))
            {
                ClientCrmStore.UpsertClient(client);
                RefreshClientesCrmGrid();
                status.Text = "Cliente guardado en CRM global.";
            }
        };
        edit.Click += (_, _) => EditSelectedClientCrm();
        sync.Click += (_, _) =>
        {
            SyncCurrentProjectToCrm();
            RefreshClientesCrmGrid();
            status.Text = "Proyecto actual sincronizado con CRM.";
        };
        actions.Controls.Add(sync);
        actions.Controls.Add(edit);
        actions.Controls.Add(add);
        header.Controls.Add(actions, 2, 0);

        var kpis = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = AppTheme.Bg, Margin = AppTheme.Pad(0, 0, 0, 10) };
        for (int i = 0; i < 4; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        root.Controls.Add(kpis, 0, 1);

        var stats = ClientCrmStore.GetClientStats();
        int clients = stats.Count;
        int projects = stats.Sum(x => x.Proyectos);
        decimal totalUf = stats.Sum(x => x.ValorTotalUf);
        decimal tasa = projects > 0 ? (decimal)stats.Sum(x => x.Aprobados) / projects * 100m : 0m;
        kpis.Controls.Add(ClientCrmKpi("Clientes", clients.ToString("N0"), "Empresas guardadas"), 0, 0);
        kpis.Controls.Add(ClientCrmKpi("Proyectos", projects.ToString("N0"), "Historial global"), 1, 0);
        kpis.Controls.Add(ClientCrmKpi("Tasa aprobación", tasa.ToString("N1") + "%", "Aprobados / total"), 2, 0);
        kpis.Controls.Add(ClientCrmKpi("Valor total", totalUf.ToString("N3") + " UF", "Venta acumulada"), 3, 0);

        gridClientesCrm = MakeGrid();
        gridClientesCrm.Dock = DockStyle.Fill;
        gridClientesCrm.ReadOnly = true;
        gridClientesCrm.Columns.Add("Id", "ID");
        gridClientesCrm.Columns.Add("Nombre", "CLIENTE");
        gridClientesCrm.Columns.Add("Rut", "RUT");
        gridClientesCrm.Columns.Add("Contacto", "CONTACTO");
        gridClientesCrm.Columns.Add("Email", "EMAIL");
        gridClientesCrm.Columns.Add("Proyectos", "PROY.");
        gridClientesCrm.Columns.Add("Tasa", "TASA APROB.");
        gridClientesCrm.Columns.Add("TotalUf", "TOTAL UF");
        gridClientesCrm.Columns.Add("Ultimo", "ÚLTIMO PROYECTO");
        gridClientesCrm.Columns["Id"].Visible = false;
        gridClientesCrm.Columns["Nombre"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        gridClientesCrm.Columns["Contacto"].Width = 170;
        gridClientesCrm.Columns["Email"].Width = 190;
        gridClientesCrm.Columns["Proyectos"].Width = 70;
        gridClientesCrm.Columns["Tasa"].Width = 105;
        gridClientesCrm.Columns["TotalUf"].Width = 115;
        gridClientesCrm.Columns["Ultimo"].Width = 125;
        foreach (string col in new[] { "Proyectos", "Tasa", "TotalUf" })
            gridClientesCrm.Columns[col].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        gridClientesCrm.SelectionChanged += (_, _) => RefreshClienteProjectsGrid();
        gridClientesCrm.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditSelectedClientCrm(); };
        root.Controls.Add(gridClientesCrm, 0, 2);

        var projectsHost = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = AppTheme.Pad(AppTheme.SpaceMD), Margin = AppTheme.Pad(0, 10, 0, 0) };
        var projectsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.White };
        projectsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        projectsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        projectsHost.Controls.Add(projectsLayout);
        var subtitle = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Proyectos asociados al cliente seleccionado",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        projectsLayout.Controls.Add(subtitle, 0, 0);
        gridClienteProjectsCrm = MakeGrid();
        gridClienteProjectsCrm.Dock = DockStyle.Fill;
        gridClienteProjectsCrm.ReadOnly = true;
        gridClienteProjectsCrm.Columns.Add("Proyecto", "PROYECTO");
        gridClienteProjectsCrm.Columns.Add("Estado", "ESTADO");
        gridClienteProjectsCrm.Columns.Add("Total", "TOTAL UF");
        gridClienteProjectsCrm.Columns.Add("Fecha", "MODIFICADO");
        gridClienteProjectsCrm.Columns.Add("Ruta", "RUTA");
        gridClienteProjectsCrm.Columns["Proyecto"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        gridClienteProjectsCrm.Columns["Total"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        gridClienteProjectsCrm.Columns["Ruta"].Width = 300;
        projectsLayout.Controls.Add(gridClienteProjectsCrm, 0, 1);
        root.Controls.Add(projectsHost, 0, 3);

        RefreshClientesCrmGrid();
    }

    private Control ClientCrmKpi(string label, string value, string sub)
    {
        var card = new SmoothPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = AppTheme.Pad(0, 0, 10, 0),
            Padding = AppTheme.Pad(14, 8, 14, 8)
        };
        var v = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            Text = value,
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.Title(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var l = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            Text = label,
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var s = new Label
        {
            Dock = DockStyle.Fill,
            Text = sub,
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Caption(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        card.Controls.Add(s);
        card.Controls.Add(l);
        card.Controls.Add(v);
        return card;
    }

    private void RefreshClientesCrmGrid()
    {
        if (gridClientesCrm == null || gridClientesCrm.IsDisposed || gridClientesCrm.Columns.Count == 0) return;

        var rows = ClientCrmStore.GetClientStats();
        if (!string.IsNullOrWhiteSpace(crmFilter))
        {
            string f = RemoveAccents(crmFilter).ToUpperInvariant();
            rows = rows.Where(x =>
                RemoveAccents(x.Nombre ?? "").ToUpperInvariant().Contains(f) ||
                RemoveAccents(x.Rut ?? "").ToUpperInvariant().Contains(f) ||
                RemoveAccents(x.Contacto ?? "").ToUpperInvariant().Contains(f) ||
                RemoveAccents(x.Email ?? "").ToUpperInvariant().Contains(f)).ToList();
        }

        gridClientesCrm.Rows.Clear();
        foreach (var row in rows)
        {
            int idx = gridClientesCrm.Rows.Add(
                row.ClientId,
                row.Nombre,
                row.Rut,
                row.Contacto,
                row.Email,
                row.Proyectos.ToString("N0"),
                row.TasaAprobacionPct.ToString("N1") + "%",
                row.ValorTotalUf.ToString("N3"),
                row.LastProjectAt == DateTime.MinValue ? "—" : row.LastProjectAt.ToString("dd-MM-yyyy"));

            if (row.TasaAprobacionPct >= 60)
                gridClientesCrm.Rows[idx].Cells["Tasa"].Style.ForeColor = AppTheme.Green;
            else if (row.Proyectos > 0 && row.TasaAprobacionPct == 0)
                gridClientesCrm.Rows[idx].Cells["Tasa"].Style.ForeColor = AppTheme.Orange;
        }

        if (gridClientesCrm.Rows.Count > 0 && gridClientesCrm.CurrentCell == null)
            gridClientesCrm.CurrentCell = gridClientesCrm.Rows[0].Cells["Nombre"];

        RefreshClienteProjectsGrid();
    }

    private void RefreshClienteProjectsGrid()
    {
        if (gridClienteProjectsCrm == null || gridClienteProjectsCrm.IsDisposed || gridClienteProjectsCrm.Columns.Count == 0) return;
        gridClienteProjectsCrm.Rows.Clear();

        string clientId = GetSelectedClientIdCrm();
        if (string.IsNullOrWhiteSpace(clientId)) return;

        foreach (var p in ClientCrmStore.GetProjectsForClient(clientId))
        {
            int idx = gridClienteProjectsCrm.Rows.Add(
                p.ProjectName,
                p.Status,
                p.TotalVentaUf.ToString("N3"),
                p.ModifiedAt == DateTime.MinValue ? "—" : p.ModifiedAt.ToString("dd-MM-yyyy HH:mm"),
                p.ProjectPath);
            if (p.Status.Contains("Aprob", StringComparison.OrdinalIgnoreCase))
                gridClienteProjectsCrm.Rows[idx].Cells["Estado"].Style.ForeColor = AppTheme.Green;
            else if (p.Status.Contains("Rechaz", StringComparison.OrdinalIgnoreCase))
                gridClienteProjectsCrm.Rows[idx].Cells["Estado"].Style.ForeColor = AppTheme.Red;
        }
    }

    private string GetSelectedClientIdCrm()
    {
        if (gridClientesCrm == null || gridClientesCrm.IsDisposed || gridClientesCrm.CurrentRow == null) return "";
        return Convert.ToString(gridClientesCrm.CurrentRow.Cells["Id"].Value) ?? "";
    }

    private void EditSelectedClientCrm()
    {
        string clientId = GetSelectedClientIdCrm();
        if (string.IsNullOrWhiteSpace(clientId)) return;

        var current = ClientCrmStore.GetClients().FirstOrDefault(x => x.Id == clientId);
        if (current == null) return;

        if (ShowClientEditorDialog(current, out var edited))
        {
            edited.Id = current.Id;
            ClientCrmStore.UpsertClient(edited);
            RefreshClientesCrmGrid();
            status.Text = "Cliente actualizado.";
        }
    }

    private bool ShowClientEditorDialog(ClientCrmRow? current, out ClientCrmRow client)
    {
        client = current == null ? new ClientCrmRow() : new ClientCrmRow
        {
            Id = current.Id,
            Nombre = current.Nombre,
            Rut = current.Rut,
            Contacto = current.Contacto,
            Telefono = current.Telefono,
            Email = current.Email,
            Direccion = current.Direccion,
            Notas = current.Notas
        };

        using var form = new Form
        {
            Text = current == null ? "Nuevo cliente" : "Editar cliente",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(620, 520),
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = Color.White
        };

        TextBox T(string value, int max = 120) => new MaterialTextBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Text = value, MaxLength = max };

        var txtNombre = T(client.Nombre, 120);
        var txtRut = T(client.Rut, 20);
        var txtContacto = T(client.Contacto, 80);
        var txtTelefono = T(client.Telefono, 40);
        var txtEmail = T(client.Email, 100);
        var txtDireccion = T(client.Direccion, 160);
        var txtNotas = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle, Text = client.Notas, Font = AppTheme.Fonts.Body() };

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 42, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        var ok = ActionButton("Guardar", AppTheme.Navy, Color.White, 105);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 105);
        cancel.DialogResult = DialogResult.Cancel;
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtNombre.Text))
            {
                MessageBox.Show("Debes ingresar el nombre del cliente.", "CRM clientes", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNombre.Focus();
                return;
            }
            form.DialogResult = DialogResult.OK;
            form.Close();
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        var layout = new FormRowBuilder(labelColumnWidth: 120)
            .Row("Nombre cliente", txtNombre)
            .Row("RUT", txtRut)
            .Row("Contacto", txtContacto)
            .Row("Teléfono", txtTelefono)
            .Row("Correo", txtEmail)
            .Row("Dirección", txtDireccion)
            .Multiline("Notas", txtNotas, height: 96)
            .FullWidthFill(new Panel { Dock = DockStyle.Fill })
            .FullWidth(buttons, height: 48)
            .Build();
        layout.BackColor = Color.White;
        form.Controls.Add(layout);

        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(this) != DialogResult.OK)
            return false;

        client.Nombre = txtNombre.Text.Trim();
        client.Rut = txtRut.Text.Trim();
        client.Contacto = txtContacto.Text.Trim();
        client.Telefono = txtTelefono.Text.Trim();
        client.Email = txtEmail.Text.Trim();
        client.Direccion = txtDireccion.Text.Trim();
        client.Notas = txtNotas.Text.Trim();
        return true;
    }
}

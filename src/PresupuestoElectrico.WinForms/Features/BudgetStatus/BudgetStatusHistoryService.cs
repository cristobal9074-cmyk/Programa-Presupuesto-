using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class BudgetStatusHistoryService
{
    private readonly MainForm _shell;

    internal BudgetStatusHistoryService(MainForm shell) => _shell = shell;

    internal void EnsureBudgetStatusHistoryInitialized()
    {
        _shell.ShellState.CurrentBudgetStatus = _shell.ShellOps.NormalizeBudgetStatus(_shell.ShellState.CurrentBudgetStatus);

        var history = _shell.ShellState.Session.BudgetStatusHistory;
        foreach (var row in history)
        {
            row.EstadoAnterior = string.IsNullOrWhiteSpace(row.EstadoAnterior) ? "" : _shell.ShellOps.NormalizeBudgetStatus(row.EstadoAnterior);
            row.EstadoNuevo = _shell.ShellOps.NormalizeBudgetStatus(row.EstadoNuevo);
            if (row.Fecha == default) row.Fecha = _shell.ShellState.ProjectCreatedAt == default ? DateTime.Now : _shell.ShellState.ProjectCreatedAt;
            if (string.IsNullOrWhiteSpace(row.Usuario)) row.Usuario = _shell.ShellOps.UserDisplayName();
            if (row.Nota == null) row.Nota = "";
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
        }

        if (history.Count == 0)
        {
            history.Add(new BudgetStatusHistoryRow
            {
                EstadoAnterior = "",
                EstadoNuevo = _shell.ShellState.CurrentBudgetStatus,
                Fecha = _shell.ShellState.ProjectCreatedAt == default ? DateTime.Now : _shell.ShellState.ProjectCreatedAt,
                Usuario = _shell.ShellOps.UserDisplayName(),
                Nota = "Estado inicial del presupuesto."
            });
        }
        else
        {
            var last = LatestBudgetStatusHistory();
            if (last != null && !string.IsNullOrWhiteSpace(last.EstadoNuevo))
                _shell.ShellState.CurrentBudgetStatus = _shell.ShellOps.NormalizeBudgetStatus(last.EstadoNuevo);
        }
    }

    internal BudgetStatusHistoryRow? LatestBudgetStatusHistory()
    {
        return _shell.ShellState.Session.BudgetStatusHistory
            .OrderByDescending(x => x.Fecha == default ? DateTime.MinValue : x.Fecha)
            .FirstOrDefault();
    }

    internal string BudgetStatusLastChangeText()
    {
        var last = LatestBudgetStatusHistory();
        if (last == null) return "Sin historial";
        return $"{last.Fecha:dd/MM/yyyy HH:mm} · {last.Usuario}";
    }

    internal string BudgetStatusLastNote()
    {
        var last = LatestBudgetStatusHistory();
        if (last == null || string.IsNullOrWhiteSpace(last.Nota)) return "Sin nota registrada";
        return last.Nota.Trim();
    }

    internal void AddBudgetStatusHistory(string previousStatus, string nextStatus, string note)
    {
        _shell.ShellState.Session.BudgetStatusHistory.Add(new BudgetStatusHistoryRow
        {
            EstadoAnterior = string.IsNullOrWhiteSpace(previousStatus) ? "" : _shell.ShellOps.NormalizeBudgetStatus(previousStatus),
            EstadoNuevo = _shell.ShellOps.NormalizeBudgetStatus(nextStatus),
            Fecha = DateTime.Now,
            Usuario = _shell.ShellOps.UserDisplayName(),
            Nota = string.IsNullOrWhiteSpace(note) ? "Sin nota registrada." : note.Trim()
        });
    }

    internal void ChangeBudgetStatusWithDialog(string requestedStatus)
    {
        string next = _shell.ShellOps.NormalizeBudgetStatus(requestedStatus);
        string previous = _shell.ShellOps.NormalizeBudgetStatus(_shell.ShellState.CurrentBudgetStatus);

        if (string.Equals(previous, next, StringComparison.OrdinalIgnoreCase))
        {
            ShowBudgetStatusHistoryDialog();
            return;
        }

        using var form = new Form
        {
            Text = "Cambiar estado del presupuesto",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(620, 380),
            MinimumSize = new Size(560, 330),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = AppTheme.Panel
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        form.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Cambio formal de estado",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = $"{previous}  →  {next}\nFecha: {DateTime.Now:dd/MM/yyyy HH:mm} · Usuario: {_shell.ShellOps.UserDisplayName()}",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Nota del cambio de estado",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Body(FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft
        }, 0, 2);

        var txtNota = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle,
            Font = AppTheme.Fonts.Body(),
            Text = $"Cambio de estado desde {previous} a {next}."
        };
        layout.Controls.Add(txtNota, 0, 3);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Este registro queda guardado en el proyecto, aparece en el dashboard ejecutivo y sale en la portada PDF.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 4);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 8, 0, 0),
            WrapContents = false
        };
        var ok = _shell.ShellPresentation.ActionButton("Guardar estado", AppTheme.Navy, AppTheme.OnPrimary, 140);
        var cancel = _shell.ShellPresentation.ActionButton("Cancelar", AppTheme.Panel, AppTheme.Navy, 110);
        ok.Click += (_, _) =>
        {
            form.DialogResult = DialogResult.OK;
            form.Close();
        };
        cancel.Click += (_, _) =>
        {
            form.DialogResult = DialogResult.Cancel;
            form.Close();
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 5);
        form.AcceptButton = ok;
        form.CancelButton = cancel;

        if (form.ShowDialog(_shell) != DialogResult.OK) return;

        if (next is "Aprobado" or "Adjudicado" or "Ejecutado")
        {
            var technicalIssues = new TechnicalRuleValidationService()
                .Validate(_shell.ShellOps.CreateProjectSnapshot())
                .Take(10)
                .ToList();

            if (technicalIssues.Count > 0)
            {
                string preview = string.Join(Environment.NewLine, technicalIssues.Select(x => $"• {x.Severity}: {x.Message}"));
                var continueApproval = MessageBox.Show(
                    $"Antes de aprobar se detectaron reglas técnicas por revisar:{Environment.NewLine}{Environment.NewLine}{preview}{Environment.NewLine}{Environment.NewLine}¿Quieres continuar con el cambio de estado de todos modos?",
                    "Validación técnica antes de aprobación",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (continueApproval != DialogResult.Yes) return;
            }
        }

        _shell.ShellOps.PushUndoPoint("Cambiar estado del presupuesto");
        _shell.ShellOps.SetBudgetWorkflowStatus(next, markDirty: true, addHistory: true, note: txtNota.Text);
        _shell.ShellPresentation.RefreshChrome();
        if (string.Equals(_shell.ShellState.CurrentPage, "Proyecto", StringComparison.OrdinalIgnoreCase))
        {
            _shell.ShellNavigation.ClearWorkspaceControls();
            _shell.ShellNavigation.RenderPage(NavigationPage.Proyecto);
        }
    }

    internal void ShowBudgetStatusHistoryDialog()
    {
        EnsureBudgetStatusHistoryInitialized();

        using var form = new Form
        {
            Text = "Historial de estados",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(880, 520),
            MinimumSize = new Size(760, 420),
            BackColor = AppTheme.Panel
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        form.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = $"{_shell.ShellOps.ProjectTitle()}\nEstado actual: {_shell.ShellState.CurrentBudgetStatus} · Último cambio: {BudgetStatusLastChangeText()}",
            ForeColor = AppTheme.TextDark,
            Font = AppTheme.Fonts.Subtitle(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var grid = _shell.ShellPresentation.MakeGrid();
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.Columns.Add("Fecha", "FECHA");
        grid.Columns.Add("Anterior", "ANTERIOR");
        grid.Columns.Add("Nuevo", "NUEVO");
        grid.Columns.Add("Usuario", "USUARIO");
        grid.Columns.Add("Nota", "NOTA");
        grid.Columns[0].Width = 145;
        grid.Columns[1].Width = 120;
        grid.Columns[2].Width = 120;
        grid.Columns[3].Width = 145;
        grid.Columns[4].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

        foreach (var row in _shell.ShellState.Session.BudgetStatusHistory.OrderByDescending(x => x.Fecha))
        {
            int idx = grid.Rows.Add(
                row.Fecha == default ? "Sin fecha" : row.Fecha.ToString("dd/MM/yyyy HH:mm"),
                string.IsNullOrWhiteSpace(row.EstadoAnterior) ? "—" : row.EstadoAnterior,
                row.EstadoNuevo,
                row.Usuario,
                row.Nota);
            grid.Rows[idx].Cells[2].Style.ForeColor = BudgetStatusColor(row.EstadoNuevo);
            grid.Rows[idx].Cells[2].Style.Font = AppTheme.Fonts.BodySmall(FontStyle.Bold);
        }
        layout.Controls.Add(grid, 0, 1);

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 8, 0, 0)
        };
        var close = _shell.ShellPresentation.ActionButton("Cerrar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        close.Click += (_, _) => form.Close();
        bottom.Controls.Add(close);
        layout.Controls.Add(bottom, 0, 2);

        form.ShowDialog(_shell);
    }

    internal Color BudgetStatusColor(string status)
    {
        string key = _shell.ShellOps.RemoveAccents(_shell.ShellOps.NormalizeBudgetStatus(status)).ToUpperInvariant();
        return key switch
        {
            "APROBADO" => AppTheme.Green,
            "RECHAZADO" => AppTheme.Red,
            "ENVIADO" => AppTheme.Blue,
            "EN REVISION" => AppTheme.Orange,
            _ => AppTheme.Muted
        };
    }
}

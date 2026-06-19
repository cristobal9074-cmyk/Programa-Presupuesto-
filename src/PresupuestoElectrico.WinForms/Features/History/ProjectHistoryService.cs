using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectHistoryService
{
    private readonly MainForm _shell;
    private readonly Stack<ProjectFileData> _undoStack = new();
    private readonly Stack<ProjectFileData> _redoStack = new();
    private bool _applyingHistory;
    private bool _isCreatingUndoPoint;
    private const int MaxHistorySteps = 60;

    internal ProjectHistoryService(MainForm shell) => _shell = shell;

    internal void PushUndoPoint(string reason, bool captureUiState = true, bool markDirty = true)
    {
        if (_applyingHistory || _isCreatingUndoPoint) return;

        try
        {
            _isCreatingUndoPoint = true;
            if (captureUiState)
                _shell.ShellLayout.SaveCurrentUiStateSafe();

            _undoStack.Push(CaptureHistorySnapshot());
            while (_undoStack.Count > MaxHistorySteps)
                TrimOldestUndoStep();

            _redoStack.Clear();
            if (markDirty)
                _shell.ShellPersistence.MarkProjectDirty();
            _shell.ShellLayout.Status.Text = $"Punto de deshacer creado: {reason}";
            UpdateHistoryButtons();
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, $"Crear punto de deshacer: {reason}", showUser: false);
        }
        finally
        {
            _isCreatingUndoPoint = false;
        }
    }

    internal void UndoLastAction()
    {
        if (_undoStack.Count == 0)
        {
            _shell.ShellLayout.Status.Text = "No hay acciones para deshacer.";
            return;
        }

        try
        {
            _shell.ShellLayout.SaveCurrentUiStateSafe();
            _redoStack.Push(CaptureHistorySnapshot());

            var previous = _undoStack.Pop();
            ApplyHistorySnapshot(previous);
            _shell.ShellPersistence.MarkProjectDirty();
            _shell.ShellLayout.Status.Text = "Acción deshecha. Usa Ctrl+Y para rehacer.";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Deshacer acción", showUser: true);
        }
        finally
        {
            UpdateHistoryButtons();
        }
    }

    internal void RedoLastAction()
    {
        if (_redoStack.Count == 0)
        {
            _shell.ShellLayout.Status.Text = "No hay acciones para rehacer.";
            return;
        }

        try
        {
            _shell.ShellLayout.SaveCurrentUiStateSafe();
            _undoStack.Push(CaptureHistorySnapshot());

            var next = _redoStack.Pop();
            ApplyHistorySnapshot(next);
            _shell.ShellPersistence.MarkProjectDirty();
            _shell.ShellLayout.Status.Text = "Acción rehecha. Usa Ctrl+Z para deshacer.";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Rehacer acción", showUser: true);
        }
        finally
        {
            UpdateHistoryButtons();
        }
    }

    internal void RebuildCurrentPageAfterHistory()
    {
        try
        {
            _shell.ShellNavigation.EnsureProjectWorkspaceShell();
            _shell.ShellNavigation.ClearWorkspaceControls();
            _shell.ShellLayout.UpdateCustomTitleBarState();
            _shell.ShellNavigation.BuildPageHeader();
            _shell.ShellNavigation.BuildSidebar();

            string current = _shell.ShellState.CurrentPage ?? string.Empty;

            if (string.Equals(current, "Preferencias", StringComparison.OrdinalIgnoreCase))
            {
                _shell.ShellNavigation.RenderPage(NavigationPage.Preferencias);
            }
            else if (string.Equals(current, "ListaCompra", StringComparison.OrdinalIgnoreCase))
            {
                _shell.ShellState.Session.PendingBuscadorTab = "Compra";
                _shell.ShellNavigation.RenderPage(NavigationPage.Buscador);
            }
            else if (string.Equals(current, "AuditoriaPrecios", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(current, "AuditoríaPrecios", StringComparison.OrdinalIgnoreCase))
            {
                _shell.ShellState.Session.PendingBuscadorTab = "Auditoria";
                _shell.ShellNavigation.RenderPage(NavigationPage.Buscador);
            }
            else if (NavigationService.TryFromKey(current, out NavigationPage target))
            {
                _shell.ShellNavigation.RenderPage(target);
            }
            else
            {
                _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);
            }

            _shell.ShellPresentation.ApplyReadableTextLayout();
            _shell.ShellPresentation.ApplyCurrentVisualTheme(_shell.ShellLayout.Main);
            _shell.ShellPresentation.UpdateAlertIndicators();
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Reconstruir pantalla luego de deshacer/rehacer", showUser: true);
        }
    }

    internal void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        try
        {
            if (_shell.ShellNavigation.HandleCubicacionItemNavigationShortcut(e))
                return;

            if (_shell.ShellNavigation.HandleProfessionalGlobalShortcuts(e))
                return;

            if (e.Control && e.KeyCode == Keys.Z && !e.Shift)
            {
                UndoLastAction();
                e.SuppressKeyPress = true;
                return;
            }

            if ((e.Control && e.KeyCode == Keys.Y) || (e.Control && e.Shift && e.KeyCode == Keys.Z))
            {
                RedoLastAction();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.S && !e.Shift)
            {
                _shell.ShellOps.SaveProjectWithDialog(false);
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Shift && e.KeyCode == Keys.S)
            {
                _shell.ShellOps.SaveProjectWithDialog(true);
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.O)
            {
                _ = _shell.ShellOps.LoadProjectWithProgressAsync();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.N)
            {
                NewProjectWithConfirmation();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.K)
            {
                _shell.ShellNavigation.ShowGlobalCommandPalette();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Shift && e.KeyCode == Keys.T)
            {
                try
                {
                    var runtimeIssues = ThemeColorAudit.AuditControlTree(_shell);
                    string report = ThemeColorAudit.BuildMarkdownReport(runtimeIssues);
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PresupuestoElectricoPRO", "Diagnostics");
                    Directory.CreateDirectory(dir);
                    string path = Path.Combine(dir, $"theme-audit-{DateTime.Now:yyyyMMdd-HHmmss}.md");
                    File.WriteAllText(path, report);
                    int errors = runtimeIssues.Count(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
                    int warnings = runtimeIssues.Count(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
                    _shell.ShellLayout.Status.Text = $"Auditoría de tema generada: {errors:N0} errores WCAG, {warnings:N0} advertencias. {path}";
                    MessageBox.Show($"Auditoría de tema generada.\n\nErrores WCAG: {errors:N0}\nAdvertencias: {warnings:N0}\n\nArchivo:\n{path}",
                        "Auditoría de diseño", MessageBoxButtons.OK, errors > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                }
                catch (Exception ex) { _shell.ShellPresentation.ReportHandledException(ex, "Auditoría de tema", showUser: true); }
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.B)
            {
                _shell.ShellPresentation.ToggleSidebarCompactMode();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Shift && e.KeyCode == Keys.D && string.Equals(_shell.ShellState.CurrentPage, "Cubicacion", StringComparison.OrdinalIgnoreCase))
            {
                _shell.ShellNavigation.CubicacionPage.ShowCloneCubicacionDialog();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Alt && e.KeyCode == Keys.M && !e.Shift)
            {
                _shell.ShellOps.ExportCubicacionReportPdfWithDialog();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Alt && e.Shift && e.KeyCode == Keys.M)
            {
                _shell.ShellOps.ExportCubicacionReportExcelWithDialog();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.F)
            {
                _shell.ShellNavigation.Navigate(NavigationPage.Buscador);
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && (e.KeyCode == Keys.Add || e.KeyCode == Keys.Oemplus))
            {
                _shell.ShellPresentation.ZoomIn();
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.Control && (e.KeyCode == Keys.Subtract || e.KeyCode == Keys.OemMinus))
            {
                _shell.ShellPresentation.ZoomOut();
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.D0)
            {
                _shell.ShellPresentation.ZoomReset();
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.F5)
            {
                _shell.ShellLayout.SaveCurrentUiStateSafe();
                RebuildCurrentPageAfterHistory();
                _shell.ShellLayout.Status.Text = "Pantalla recalculada.";
                e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyCode == Keys.F1 || (e.Shift && e.KeyCode == Keys.OemQuestion && _shell.ActiveControl is not TextBoxBase))
            {
                ShowKeyboardShortcutsHelp();
                e.SuppressKeyPress = true;
            }
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Atajo de teclado", showUser: true);
        }
    }

    internal void NewProjectWithConfirmation()
    {
        var resp = MessageBox.Show(
            "¿Crear un proyecto nuevo?\n\nEsto limpiará itemizado, materiales, cubicación, calculadora y plantillas de la pantalla actual. Guarda antes si necesitas conservarlo.",
            "Nuevo proyecto",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (resp != DialogResult.Yes) return;

        PushUndoPoint("Nuevo proyecto");
        _shell.ShellState.CurrentProjectPath = "";
        _shell.ShellPersistence.SetCurrentSQLiteDatabasePath("");
        _shell.ShellState.CurrentProjectName = "Proyecto sin nombre";
        _shell.ShellState.CurrentClientName = "Cliente sin nombre";
        _shell.ShellState.CurrentLocation = "Sin ubicación";
        _shell.ShellState.CurrentUserName = Environment.UserName;
        _shell.ShellState.CurrentUserRole = "Usuario";
        _shell.ShellState.ProjectCreatedAt = DateTime.Now;
        _shell.ShellState.ProjectModifiedAt = DateTime.Now;
        _shell.ShellState.ValorUfClp = 0m;
        _shell.ShellState.ProjectCurrency = "UF";
        _shell.ShellState.TipoCambioUsdClp = 0m;
        _shell.ShellState.FechaTipoCambio = DateTime.MinValue;
        _shell.ShellState.AutoActualizarIndicadores = true;
        _shell.ShellState.GastosGeneralesPct = 14m;
        _shell.ShellState.UtilidadPct = 18m;
        _shell.ShellState.HerramientasPct = 0m;
        _shell.ShellState.MermasPct = 0m;
        _shell.ShellState.RiesgoPct = 0m;
        _shell.ShellState.DescuentoPct = 0m;
        _shell.ShellState.IvaPct = 19m;
        _shell.ShellState.IncluirIvaEnTotal = false;
        _shell.ShellState.MetrosCuadrados = 0m;
        _shell.ShellState.ClearProjectVariables();
        _shell.ShellOps.SeedData();
        _shell.ShellNavigation.NavigationNavigateTo(NavigationPage.Dashboard);
        RebuildCurrentPageAfterHistory();
        _shell.ShellLayout.Status.Text = "Proyecto nuevo creado. Resumen preparado.";
    }

    internal void ShowKeyboardShortcutsHelp()
    {
        using var form = new Form
        {
            Text = "Atajos de teclado",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(840, 580),
            MinimumSize = new Size(680, 460),
            BackColor = AppTheme.Panel,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowIcon = false,
            ShowInTaskbar = false,
            KeyPreview = true
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = AppTheme.Panel
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        form.Controls.Add(root);

        var title = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Atajos de teclado · F1 / ? · productividad del presupuestista",
            ForeColor = AppTheme.Navy,
            Font = AppTheme.Fonts.DisplaySmall(FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(title, 0, 0);

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            EnableHeadersVisualStyles = false,
            BackgroundColor = AppTheme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = AppTheme.Border,
            Font = AppTheme.Fonts.Body()
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = AppTheme.GridHeaderSoft;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = AppTheme.TextDark;
        grid.ColumnHeadersDefaultCellStyle.Font = AppTheme.Fonts.Body(FontStyle.Bold);
        grid.ColumnHeadersHeight = AppTheme.Metrics.GridHeaderHeight;
        grid.RowTemplate.Height = AppTheme.Metrics.GridRowHeight;
        grid.DefaultCellStyle.ForeColor = AppTheme.TextDark;
        grid.DefaultCellStyle.SelectionBackColor = AppTheme.LightBlue;
        grid.DefaultCellStyle.SelectionForeColor = AppTheme.Navy;

        grid.Columns.Add("Accion", "ACCIÓN");
        grid.Columns.Add("Atajo", "ATAJO");
        grid.Columns.Add("Uso", "USO RECOMENDADO");
        AppTheme.ApplyGridHeaderTypography(grid);
        grid.Columns[0].FillWeight = 34;
        grid.Columns[1].FillWeight = 26;
        grid.Columns[2].FillWeight = 40;

        AddShortcutRow(grid, "Guardar proyecto", "Ctrl + S", "Guarda el presupuesto actual.");
        AddShortcutRow(grid, "Guardar como", "Ctrl + Shift + S", "Crea una copia del proyecto.");
        AddShortcutRow(grid, "Abrir proyecto", "Ctrl + O", "Carga un archivo .pepro/.db.");
        AddShortcutRow(grid, "Nuevo proyecto", "Ctrl + N", "Limpia datos y crea un proyecto nuevo.");
        AddShortcutRow(grid, "Deshacer", "Ctrl + Z", "Revierte la última acción importante.");
        AddShortcutRow(grid, "Rehacer", "Ctrl + Y / Ctrl + Shift + Z", "Restaura una acción deshecha.");
        AddShortcutRow(grid, "Buscador materiales", "Ctrl + F", "Abre lista de precios y búsqueda.");
        AddShortcutRow(grid, "Cálculos Excel", "Ctrl + E", "Abre la calculadora tipo Excel.");
        AddShortcutRow(grid, "Zoom +", "Ctrl + +", "Aumenta el tamaño base de fuente.");
        AddShortcutRow(grid, "Zoom -", "Ctrl + -", "Reduce el tamaño base de fuente.");
        AddShortcutRow(grid, "Zoom reset", "Ctrl + 0", "Restablece el tamaño base de fuente.");
        AddShortcutRow(grid, "Partida anterior", "Ctrl + ↑", "En Cubicación, cambia a la partida anterior sin salir de la grilla de cantidades.");
        AddShortcutRow(grid, "Partida siguiente", "Ctrl + ↓", "En Cubicación, cambia a la partida siguiente sin salir de la grilla de cantidades.");
        AddShortcutRow(grid, "Copiar cubicación a otra partida", "Ctrl + Shift + D", "Clona la cubicación completa desde una partida origen hacia otra partida similar.");
        AddShortcutRow(grid, "Acarreo de zona", "Toolbar Cubicación", "Copia una zona/piso de cantidades desde la partida actual hacia otra partida.");
        AddShortcutRow(grid, "Reglas profesionales por fila", "Toolbar Cubicación", "Configura fórmula total, merma/herramientas por fila y redondeo por rollos/cortes.");
        AddShortcutRow(grid, "Base eléctrica inicial", "Precios > Base eléctrica", "Carga códigos eléctricos base editables para empezar cuando el catálogo está vacío.");
        AddShortcutRow(grid, "Memoria cubicación PDF", "Ctrl + Alt + M", "Exporta reporte imprimible por partida y área.");
        AddShortcutRow(grid, "Memoria cubicación Excel", "Ctrl + Alt + Shift + M", "Exporta memoria editable con expresiones de cantidad.");
        AddShortcutRow(grid, "Recalcular pantalla", "F5", "Guarda la UI actual y reconstruye el módulo.");
        AddShortcutRow(grid, "Ayuda de atajos", "F1 / ?", "Muestra este overlay de ayuda.");
        AddShortcutRow(grid, "Command Palette", "Ctrl + K", "Abre acciones, historial de comandos y búsqueda global.");
        AddShortcutRow(grid, "Compactar sidebar", "Ctrl + B", "Alterna sidebar de 56 px a 220 px para ganar espacio de cubicación.");
        AddShortcutRow(grid, "Navegar módulos", "Alt + 1..9", "Abre Proyecto, Itemizado, Cubicación, APU, Revisión, Exportar, Materiales, Plantillas o Resumen.");
        AddShortcutRow(grid, "Grilla completa", "F11", "Maximiza la grilla activa sin cambiar de módulo; Esc o F11 vuelve.");
        AddShortcutRow(grid, "Cambiar grilla de cubicación", "Ctrl + Tab", "Alterna foco entre Material, Cantidades, Encabezados y Costos.");
        AddShortcutRow(grid, "Notificaciones", "Click en Alertas", "Abre panel slide-in con historial y acciones directas.");

        root.Controls.Add(grid, 0, 1);

        var note = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Tip: en Cubicación usa Alt+↑ / Alt+↓ para cambiar de partida; Ctrl+D duplica fila, Ctrl+Shift+D copia partida y F2 edita código.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.Table(),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(note, 0, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel,
            Padding = AppTheme.Pad(0, 6, 0, 0)
        };
        var close = _shell.ShellPresentation.ActionButton("Cerrar", AppTheme.Navy, AppTheme.OnPrimary, 110);
        close.Click += (_, _) => form.Close();
        buttons.Controls.Add(close);
        root.Controls.Add(buttons, 0, 3);

        form.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.F1 || (e.Shift && e.KeyCode == Keys.OemQuestion))
            {
                e.SuppressKeyPress = true;
                form.Close();
            }
        };

        form.ShowDialog(_shell);
    }

    private ProjectFileData CaptureHistorySnapshot()
    {
        var json = JsonSerializer.Serialize(_shell.ShellOps.CreateProjectSnapshot(), _shell.ShellOps.ProjectJsonOptions());
        return JsonSerializer.Deserialize<ProjectFileData>(json, _shell.ShellOps.ProjectJsonOptions()) ?? new ProjectFileData();
    }

    private void TrimOldestUndoStep()
    {
        if (_undoStack.Count <= MaxHistorySteps) return;
        var keep = _undoStack.ToArray();
        _undoStack.Clear();
        for (int i = MaxHistorySteps - 1; i >= 0; i--)
            _undoStack.Push(keep[i]);
    }

    private void ApplyHistorySnapshot(ProjectFileData data)
    {
        _applyingHistory = true;
        try
        {
            _shell.ShellNavigation.CubicacionPage.HideInlineMaterialSuggest();
            _shell.ShellOps.ApplyProjectSnapshot(data);
            RebuildCurrentPageAfterHistory();
        }
        finally
        {
            _applyingHistory = false;
        }
    }

    private void UpdateHistoryButtons()
    {
        try
        {
            if (_shell.ShellLayout.BtnUndo != null && !_shell.ShellLayout.BtnUndo.IsDisposed)
            {
                _shell.ShellLayout.BtnUndo.Enabled = _undoStack.Count > 0;
                _shell.ShellLayout.BtnUndo.Text = _undoStack.Count > 0 ? "↶" : "↶";
            }

            if (_shell.ShellLayout.BtnRedo != null && !_shell.ShellLayout.BtnRedo.IsDisposed)
            {
                _shell.ShellLayout.BtnRedo.Enabled = _redoStack.Count > 0;
                _shell.ShellLayout.BtnRedo.Text = _redoStack.Count > 0 ? "↷" : "↷";
            }
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Actualizar botones de deshacer/rehacer", showUser: false);
        }
    }

    private static void AddShortcutRow(DataGridView grid, string action, string shortcut, string use)
    {
        grid.Rows.Add(action, shortcut, use);
    }
}

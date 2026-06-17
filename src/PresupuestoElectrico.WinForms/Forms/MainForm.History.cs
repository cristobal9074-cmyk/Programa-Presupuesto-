using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly Stack<ProjectFileData> undoStack = new();
    private readonly Stack<ProjectFileData> redoStack = new();
    private bool applyingHistory = false;
    private bool isCreatingUndoPoint = false;
    private const int MaxHistorySteps = 60;

    private ProjectFileData CaptureHistorySnapshot()
    {
        var json = JsonSerializer.Serialize(CreateProjectSnapshot(), ProjectJsonOptions());
        return JsonSerializer.Deserialize<ProjectFileData>(json, ProjectJsonOptions()) ?? new ProjectFileData();
    }

    // Hist.: markDirty=false permite crear puntos de deshacer "preventivos"
    // (ej. al entrar a editar una celda) sin marcar el proyecto como sucio.
    // Antes, entrar a una celda disparaba el guardado incremental SQLite (debounce 650ms),
    // que terminaba la edición en curso y dejaba el cursor en espera en un ciclo infinito.
    private void PushUndoPoint(string reason, bool captureUiState = true, bool markDirty = true)
    {
        if (applyingHistory || isCreatingUndoPoint) return;

        try
        {
            isCreatingUndoPoint = true;
            if (captureUiState)
                SaveCurrentUiStateSafe();

            undoStack.Push(CaptureHistorySnapshot());
            while (undoStack.Count > MaxHistorySteps)
                TrimOldestUndoStep();

            redoStack.Clear();
            if (markDirty)
                MarkProjectDirty();
            status.Text = $"Punto de deshacer creado: {reason}";
            UpdateHistoryButtons();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, $"Crear punto de deshacer: {reason}", showUser: false);
        }
        finally
        {
            isCreatingUndoPoint = false;
        }
    }

    private void TrimOldestUndoStep()
    {
        if (undoStack.Count <= MaxHistorySteps) return;
        var keep = undoStack.ToArray(); // newest to oldest
        undoStack.Clear();
        for (int i = MaxHistorySteps - 1; i >= 0; i--)
            undoStack.Push(keep[i]);
    }

    private void UndoLastAction()
    {
        if (undoStack.Count == 0)
        {
            status.Text = "No hay acciones para deshacer.";
            return;
        }

        try
        {
            SaveCurrentUiStateSafe();
            redoStack.Push(CaptureHistorySnapshot());

            var previous = undoStack.Pop();
            ApplyHistorySnapshot(previous);
            MarkProjectDirty();
            status.Text = "Acción deshecha. Usa Ctrl+Y para rehacer.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Deshacer acción", showUser: true);
        }
        finally
        {
            UpdateHistoryButtons();
        }
    }

    private void RedoLastAction()
    {
        if (redoStack.Count == 0)
        {
            status.Text = "No hay acciones para rehacer.";
            return;
        }

        try
        {
            SaveCurrentUiStateSafe();
            undoStack.Push(CaptureHistorySnapshot());

            var next = redoStack.Pop();
            ApplyHistorySnapshot(next);
            MarkProjectDirty();
            status.Text = "Acción rehecha. Usa Ctrl+Z para deshacer.";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Rehacer acción", showUser: true);
        }
        finally
        {
            UpdateHistoryButtons();
        }
    }

    private void ApplyHistorySnapshot(ProjectFileData data)
    {
        applyingHistory = true;
        try
        {
            HideInlineMaterialSuggest();
            ApplyProjectSnapshot(data);
            RebuildCurrentPageAfterHistory();
        }
        finally
        {
            applyingHistory = false;
        }
    }

    private void RebuildCurrentPageAfterHistory()
    {
        try
        {
            EnsureProjectWorkspaceShell();
            ClearWorkspaceControls();
            BuildCustomTitleBar();
            BuildPageHeader();
            BuildSidebar();

            switch (currentPage)
            {
                case "Itemizado": ShowItemizado(); break;
                case "Cubicacion": pageRenderers.RenderOrDefault(NavigationPage.Cubicacion); break;
                case "Calculadora": ShowCalculadora(); break;
                case "Versiones": ShowVersiones(); break;
                case "Comparador": ShowComparador(); break;
                case "Buscador": ShowBuscador(); break;
                case "ListaCompra": materialesActiveTab = "Compra"; ShowBuscador(); break;
                case "AuditoriaPrecios": materialesActiveTab = "Auditoria"; ShowBuscador(); break;
                case "Plantillas": ShowPlantillas(); break;
                case "HojaCosto": ShowHojaCosto(); break;
                case "AnalisisPro": dashboardActivePanel = "Resumen"; ShowDashboard(); break;
                case "AnalisisLive": dashboardActivePanel = "Resumen"; ShowDashboard(); break;
                case "Sensibilidad": dashboardActivePanel = "Sensibilidad"; ShowDashboard(); break;
                case "Proyecto": pageRenderers.RenderOrDefault(NavigationPage.Proyecto); break;
                case "Monedas": pageRenderers.RenderOrDefault(NavigationPage.Proyecto); break;
                case "Preferencias": ShowPreferences(); break;
                case "Exportar": pageRenderers.RenderOrDefault(NavigationPage.Exportar); break;
                default: ShowDashboard(); break;
            }

            ApplyReadableTextLayout();
            ApplyCurrentVisualTheme(main);
            UpdateAlertIndicators();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Reconstruir pantalla luego de deshacer/rehacer", showUser: true);
        }
    }

    private void UpdateHistoryButtons()
    {
        try
        {
            if (btnUndo != null && !btnUndo.IsDisposed)
            {
                btnUndo.Enabled = undoStack.Count > 0;
                btnUndo.Text = undoStack.Count > 0 ? "↶" : "↶";
            }

            if (btnRedo != null && !btnRedo.IsDisposed)
            {
                btnRedo.Enabled = redoStack.Count > 0;
                btnRedo.Text = redoStack.Count > 0 ? "↷" : "↷";
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Actualizar botones de deshacer/rehacer", showUser: false);
        }
    }

    private void MainForm_KeyDown(object? sender, KeyEventArgs e)
    {
        try
        {
            if (HandleCubicacionItemNavigationShortcut(e))
                return;

            if (HandleProfessionalGlobalShortcuts(e))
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
                SaveProjectWithDialog(false);
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Shift && e.KeyCode == Keys.S)
            {
                SaveProjectWithDialog(true);
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.O)
            {
                _ = LoadProjectWithProgressAsync();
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
                ShowGlobalCommandPalette();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Shift && e.KeyCode == Keys.T)
            {
                try
                {
                    var runtimeIssues = ThemeColorAudit.AuditControlTree(this);
                    string report = ThemeColorAudit.BuildMarkdownReport(runtimeIssues);
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PresupuestoElectricoPRO", "Diagnostics");
                    Directory.CreateDirectory(dir);
                    string path = Path.Combine(dir, $"theme-audit-{DateTime.Now:yyyyMMdd-HHmmss}.md");
                    File.WriteAllText(path, report);
                    int errors = runtimeIssues.Count(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
                    int warnings = runtimeIssues.Count(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
                    status.Text = $"Auditoría de tema generada: {errors:N0} errores WCAG, {warnings:N0} advertencias. {path}";
                    MessageBox.Show($"Auditoría de tema generada.\n\nErrores WCAG: {errors:N0}\nAdvertencias: {warnings:N0}\n\nArchivo:\n{path}",
                        "Auditoría de diseño", MessageBoxButtons.OK, errors > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                }
                catch (Exception ex) { ReportHandledException(ex, "Auditoría de tema", showUser: true); }
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.B)
            {
                ToggleSidebarCompactMode();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Shift && e.KeyCode == Keys.D && string.Equals(currentPage, "Cubicacion", StringComparison.OrdinalIgnoreCase))
            {
                ShowCloneCubicacionDialog();
                e.SuppressKeyPress = true;
                return;
            }


            if (e.Control && e.Alt && e.KeyCode == Keys.M && !e.Shift)
            {
                ExportCubicacionReportPdfWithDialog();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.Alt && e.Shift && e.KeyCode == Keys.M)
            {
                ExportCubicacionReportExcelWithDialog();
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.F)
            {
                Navigate("Buscador");
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.E)
            {
                Navigate("Calculadora");
                e.SuppressKeyPress = true;
                return;
            }

            if (e.Control && (e.KeyCode == Keys.Add || e.KeyCode == Keys.Oemplus))
            {
                ZoomIn();
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.Control && (e.KeyCode == Keys.Subtract || e.KeyCode == Keys.OemMinus))
            {
                ZoomOut();
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.Control && e.KeyCode == Keys.D0)
            {
                ZoomReset();
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.F5)
            {
                SaveCurrentUiStateSafe();
                RebuildCurrentPageAfterHistory();
                status.Text = "Pantalla recalculada.";
                e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyCode == Keys.F1 || (e.Shift && e.KeyCode == Keys.OemQuestion && ActiveControl is not TextBoxBase))
            {
                ShowKeyboardShortcutsHelp();
                e.SuppressKeyPress = true;
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Atajo de teclado", showUser: true);
        }
    }

    private void NewProjectWithConfirmation()
    {
        var resp = MessageBox.Show(
            "¿Crear un proyecto nuevo?\n\nEsto limpiará itemizado, materiales, cubicación, calculadora y plantillas de la pantalla actual. Guarda antes si necesitas conservarlo.",
            "Nuevo proyecto",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (resp != DialogResult.Yes) return;

        PushUndoPoint("Nuevo proyecto");
        currentProjectPath = "";
        currentSQLiteDatabasePath = "";
        currentProjectName = "Proyecto sin nombre";
        currentClientName = "Cliente sin nombre";
        currentLocation = "Sin ubicación";
        currentUserName = Environment.UserName;
        currentUserRole = "Usuario";
        projectCreatedAt = DateTime.Now;
        projectModifiedAt = DateTime.Now;
        valorUfClp = 0m;
        projectCurrency = "UF";
        tipoCambioUsdClp = 0m;
        fechaTipoCambio = DateTime.MinValue;
        autoActualizarIndicadores = true;
        gastosGeneralesPct = 14m;
        utilidadPct = 18m;
        herramientasPct = 0m;
        mermasPct = 0m;
        riesgoPct = 0m;
        descuentoPct = 0m;
        ivaPct = 19m;
        incluirIvaEnTotal = false;
        metrosCuadrados = 0m;
        projectVariables.Clear();
        SeedData();
        navigationPresenter.NavigateTo("Dashboard");
        RebuildCurrentPageAfterHistory();
        status.Text = "Proyecto nuevo creado. Resumen preparado.";
    }

    private void ShowKeyboardShortcutsHelp()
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
        AddShortcutRow(grid, "Base eléctrica inicial", "Materiales > Base eléctrica", "Carga códigos eléctricos base editables para empezar cuando el catálogo está vacío.");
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
        var close = ActionButton("Cerrar", AppTheme.Navy, Color.White, 110);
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

        form.ShowDialog(this);
    }

    private static void AddShortcutRow(DataGridView grid, string action, string shortcut, string use)
    {
        grid.Rows.Add(action, shortcut, use);
    }

    private void ReportHandledException(Exception ex, string context, bool showUser)
    {
        try
        {
            string log = ErrorReporter.Write(ex, context);
            status.Text = $"Aviso: {context}. Log: {log}";

            if (showUser)
            {
                ShowToast("No se pudo completar la acción", $"{context}: {ex.Message}", ToastKind.Warning);
            }
        }
        catch (Exception logEx)
        {
            if (showUser)
            {
                ShowToast("No se pudo completar la acción", $"{context}: {ex.Message}. Además no se pudo crear el log: {logEx.Message}", ToastKind.Warning);
            }
        }
    }
}

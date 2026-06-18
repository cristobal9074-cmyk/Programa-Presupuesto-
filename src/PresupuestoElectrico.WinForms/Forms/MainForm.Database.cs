using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly System.Windows.Forms.Timer sqliteSaveTimer = new();
    private const int SQLiteSaveDebounceMs = AutoSaveIntervalMs;
    private bool sqliteSaveInProgress = false;
    private DateTime lastSQLiteSaveAt = DateTime.MinValue;
    private DateTime lastSQLiteBackupAt = DateTime.MinValue;
    private string currentSQLiteDatabasePath = "";
    private const int SQLiteBackupSlots = 10;
    private static readonly TimeSpan SQLiteBackupMinInterval = TimeSpan.FromMinutes(5);
    private readonly HashSet<string> sqliteDirtyScopes = new(StringComparer.OrdinalIgnoreCase);

    private void InitializeSQLitePersistence()
    {
        // Hist.:
        // Este timer NO es autoguardado periódico fijo.
        // Solo funciona como debounce: se activa después de cambios reales y se detiene al guardar.
        // Hist.: intervalo efectivo de 30 minutos; no se reinicia en cada celda editada.
        sqliteSaveTimer.Interval = SQLiteSaveDebounceMs;
        sqliteSaveTimer.Tick += async (_, _) =>
        {
            sqliteSaveTimer.Stop();
            await PersistProjectToSQLiteAsync("incremental", force: false);
        };

        FormClosing += (_, _) =>
        {
            sqliteSaveTimer.Stop();
            PersistProjectToSQLite("cierre incremental", force: true);
        };
    }

    private void ScheduleSQLiteIncrementalSave()
    {
        if (!HasUsefulProjectContent()) return;

        QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());

        StartSQLiteAutoSaveTimer();
    }

    private void StartSQLiteAutoSaveTimer()
    {
        if (sqliteSaveInProgress || sqliteSaveTimer.Enabled) return;
        sqliteSaveTimer.Start();
    }

    private void QueueSQLiteDirtyScope(string scope)
    {
        if (string.IsNullOrWhiteSpace(scope)) return;

        if (scope.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            QueueAllSQLiteScopes();
            return;
        }

        sqliteDirtyScopes.Add(scope.Trim());
        sqliteDirtyScopes.Add("meta");
    }

    private void QueueAllSQLiteScopes()
    {
        sqliteDirtyScopes.Add("project_info");
        sqliteDirtyScopes.Add("itemizado");
        sqliteDirtyScopes.Add("materiales");
        sqliteDirtyScopes.Add("cubicacion");
        sqliteDirtyScopes.Add("qty_headers");
        sqliteDirtyScopes.Add("plantillas");
        sqliteDirtyScopes.Add("calculadora");
        sqliteDirtyScopes.Add("versiones");
        sqliteDirtyScopes.Add("apu");
        sqliteDirtyScopes.Add("ordenes_cambio");
        sqliteDirtyScopes.Add("meta");
    }

    private string ResolveSQLiteScopeFromCurrentPage()
    {
        return currentPage switch
        {
            "Itemizado" => "itemizado",
            "Cubicacion" => "cubicacion",
            "Buscador" => "materiales",
            "Plantillas" => "plantillas",
            "Calculadora" => "calculadora",
            "Versiones" => "versiones",
            "APU" => "apu",
            "HojaCosto" => "apu",
            "OrdenesCambio" => "ordenes_cambio",
            "CubicacionSC" => "cubicacion_sc",
            "Proyecto" => "project_info",
            "Monedas" => "project_info",
            _ => "project_info"
        };
    }

    private void PersistProjectToSQLite(string reason, bool force)
    {
        if (sqliteSaveInProgress) return;
        if (!force && !HasUsefulProjectContent()) return;
        if (!force && sqliteDirtyScopes.Count == 0) return;

        try
        {
            sqliteSaveInProgress = true;
            SaveCurrentUiStateSafe();

            string dbPath = GetCurrentSQLiteDatabasePath();
            bool firstDatabaseSync = !File.Exists(dbPath);
            var snapshot = CreateProjectSnapshot();

            string savedScopes;
            if (firstDatabaseSync)
            {
                services.ProjectRepository.SaveSQLiteSnapshot(dbPath, snapshot);
                sqliteDirtyScopes.Clear();
                projectSession.ClearDirtyScopes();
                savedScopes = "sync inicial";
            }
            else
            {
                if (force && sqliteDirtyScopes.Count == 0 && hasUnsavedChanges)
                    QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());

                string[] scopesToSave = sqliteDirtyScopes.OrderBy(x => x).ToArray();
                sqliteDirtyScopes.Clear();

                if (scopesToSave.Length > 0)
                {
                    services.ProjectRepository.SaveSQLiteIncremental(dbPath, snapshot, scopesToSave);
                    projectSession.ClearDirtyScopes(scopesToSave);
                }

                savedScopes = scopesToSave.Length == 0 ? "sin cambios pendientes" : string.Join(", ", scopesToSave);
            }

            SetSQLiteSavedAt(DateTime.Now);
            SyncCurrentProjectToCrm();
            string backupInfo = RotateSQLiteBackupIfNeeded(dbPath, reason, force || firstDatabaseSync);
            UpdateSQLiteStatusBar($"{reason}: {savedScopes}{backupInfo}", dbPath);
            MarkProjectSaved();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "SQLite incremental por cambios", showUser: false);
        }
        finally
        {
            sqliteSaveInProgress = false;
            if (sqliteDirtyScopes.Count > 0)
            {
                StartSQLiteAutoSaveTimer();
            }
        }
    }

    private async Task PersistProjectToSQLiteAsync(string reason, bool force, ProjectFileData? snapshotOverride = null)
    {
        if (sqliteSaveInProgress) return;
        if (!force && !HasUsefulProjectContent()) return;
        if (!force && sqliteDirtyScopes.Count == 0) return;

        try
        {
            sqliteSaveInProgress = true;
            SaveCurrentUiStateSafe();

            string dbPath = GetCurrentSQLiteDatabasePath();
            bool firstDatabaseSync = !File.Exists(dbPath);
            var snapshot = snapshotOverride ?? CreateProjectSnapshot();
            string savedScopes;

            // Hist.: el guardado incremental de rutina (debounce tras editar celdas) NO debe
            // mostrar overlay ni deshabilitar el workspace. BeginBusyOperation hacía
            // workspace.Enabled = false, lo que expulsaba al usuario de la celda en plena
            // edición ("Cargando" + perder el foco + tener que volver al mouse). Ahora solo el
            // sync inicial y los guardados forzados/manuales muestran el indicador ocupado.
            bool showBusy = force || firstDatabaseSync;
            IDisposable? busyScope = showBusy ? BeginBusyOperation($"Guardando SQLite incremental: {reason}...") : null;
            try
            {
                if (firstDatabaseSync)
                {
                    await services.ProjectRepository.SaveSQLiteSnapshotAsync(dbPath, snapshot);
                    sqliteDirtyScopes.Clear();
                    projectSession.ClearDirtyScopes();
                    savedScopes = "sync inicial";
                }
                else
                {
                    if (force && sqliteDirtyScopes.Count == 0 && hasUnsavedChanges)
                        QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());

                    string[] scopesToSave = sqliteDirtyScopes.OrderBy(x => x).ToArray();
                    sqliteDirtyScopes.Clear();

                    if (scopesToSave.Length > 0)
                    {
                        await services.ProjectRepository.SaveSQLiteIncrementalAsync(dbPath, snapshot, scopesToSave);
                        projectSession.ClearDirtyScopes(scopesToSave);
                    }

                    savedScopes = scopesToSave.Length == 0 ? "sin cambios pendientes" : string.Join(", ", scopesToSave);
                }
            }
            finally
            {
                busyScope?.Dispose();
            }

            SetSQLiteSavedAt(DateTime.Now);
            string backupInfo = await RotateSQLiteBackupIfNeededAsync(dbPath, reason, force || firstDatabaseSync);
            UpdateSQLiteStatusBar($"{reason}: {savedScopes}{backupInfo}", dbPath);
            ErrorReporter.Info("SQLite", $"{reason}: {savedScopes}{backupInfo}");
            MarkProjectSaved();
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "SQLite incremental por cambios", showUser: false);
        }
        finally
        {
            sqliteSaveInProgress = false;
            if (sqliteDirtyScopes.Count > 0)
            {
                StartSQLiteAutoSaveTimer();
            }
        }
    }

    private async Task<string> RotateSQLiteBackupIfNeededAsync(string dbPath, string reason, bool force)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
                return "";

            bool dueByTime = lastSQLiteBackupAt == DateTime.MinValue || DateTime.Now - lastSQLiteBackupAt >= SQLiteBackupMinInterval;
            if (!force && !dueByTime)
                return "";

            string backupPath;
            using (BeginBusyOperation("Creando backup SQLite..."))
            {
                backupPath = await services.ProjectRepository.CreateNumberedSQLiteBackupAsync(dbPath, SQLiteBackupSlots, reason);
            }

            if (string.IsNullOrWhiteSpace(backupPath))
                return "";

            lastSQLiteBackupAt = DateTime.Now;
            return $" · backup {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Rotación de backups SQLite", showUser: false);
            return " · backup pendiente";
        }
    }

    private string RotateSQLiteBackupIfNeeded(string dbPath, string reason, bool force)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
                return "";

            bool dueByTime = lastSQLiteBackupAt == DateTime.MinValue || DateTime.Now - lastSQLiteBackupAt >= SQLiteBackupMinInterval;
            if (!force && !dueByTime)
                return "";

            string backupPath = services.ProjectRepository.CreateNumberedSQLiteBackup(dbPath, SQLiteBackupSlots, reason);
            if (string.IsNullOrWhiteSpace(backupPath))
                return "";

            lastSQLiteBackupAt = DateTime.Now;
            return $" · backup {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Rotación de backups SQLite", showUser: false);
            return " · backup pendiente";
        }
    }

    private ProjectFileData LoadSQLiteSnapshotWithBackupFallback(string databasePath)
    {
        try
        {
            return services.ProjectRepository.LoadSQLiteSnapshot(databasePath);
        }
        catch (Exception ex)
        {
            string backupPath = services.ProjectRepository.GetLatestUsableSQLiteBackup(databasePath);
            if (string.IsNullOrWhiteSpace(backupPath))
                throw;

            var resp = MessageBox.Show(
                $"La base SQLite principal no se pudo abrir o parece estar dañada.\n\nBase: {Path.GetFileName(databasePath)}\nError: {ex.Message}\n\nSe encontró un backup usable:\n{Path.GetFileName(backupPath)}\nFecha: {File.GetLastWriteTime(backupPath):dd/MM/yyyy HH:mm}\n\n¿Quieres restaurar este backup y continuar?",
                "Recuperar backup SQLite",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (resp != DialogResult.Yes)
                throw;

            if (!services.ProjectRepository.RestoreSQLiteBackup(backupPath, databasePath))
                throw new InvalidDataException("No se pudo restaurar el backup SQLite seleccionado.");

            return services.ProjectRepository.LoadSQLiteSnapshot(databasePath);
        }
    }

    private string SQLiteDirectory()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "PresupuestoElectricoPRO", "Database");
    }

    private string GetCurrentSQLiteDatabasePath()
    {
        if (!string.IsNullOrWhiteSpace(currentProjectPath))
        {
            // Si el proyecto ya ES un archivo .db, usarlo directamente como fuente de verdad.
            if (currentProjectPath.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
            {
                currentSQLiteDatabasePath = currentProjectPath;
                return currentSQLiteDatabasePath;
            }
            currentSQLiteDatabasePath = GetSQLiteDatabasePathForProject(currentProjectPath);
            return currentSQLiteDatabasePath;
        }

        if (!string.IsNullOrWhiteSpace(currentSQLiteDatabasePath))
            return currentSQLiteDatabasePath;

        string file = $"{SafeFileName(ProjectTitle())}_{autoSaveSessionId}.db";
        currentSQLiteDatabasePath = Path.Combine(SQLiteDirectory(), file);
        return currentSQLiteDatabasePath;
    }

    private string GetSQLiteDatabasePathForProject(string projectPath)
    {
        return services.ProjectRepository.GetSQLiteDatabasePathForProject(
            projectPath,
            SQLiteDirectory(),
            SafeFileName(ProjectTitle()));
    }

    private void SetSQLiteSavedAt(DateTime savedAt)
    {
        lastSQLiteSaveAt = savedAt == default ? DateTime.Now : savedAt;
        projectSession.SetSQLiteSavedAt(lastSQLiteSaveAt);
    }

    private DateTime GetCachedSQLiteLastSavedAt(string databasePath)
    {
        if (!string.IsNullOrWhiteSpace(currentSQLiteDatabasePath)
            && string.Equals(Path.GetFullPath(currentSQLiteDatabasePath), Path.GetFullPath(databasePath), StringComparison.OrdinalIgnoreCase)
            && lastSQLiteSaveAt != DateTime.MinValue)
            return lastSQLiteSaveAt;

        if (projectSession.LastSQLiteSavedAt != DateTime.MinValue)
        {
            lastSQLiteSaveAt = projectSession.LastSQLiteSavedAt;
            return lastSQLiteSaveAt;
        }

        DateTime savedAt = services.ProjectRepository.GetSQLiteLastSavedAt(databasePath);
        SetSQLiteSavedAt(savedAt);
        return savedAt;
    }

    private void UpdateSQLiteStatusBar(string reason, string dbPath)
    {
        try
        {
            string file = Path.GetFileName(dbPath);
            if (lblStatusAutosave != null && !lblStatusAutosave.IsDisposed)
                lblStatusAutosave.SetState(
                    $"SQLite {lastSQLiteSaveAt:HH:mm}",
                    Color.FromArgb(229, 241, 255),
                    AppTheme.Blue,
                    AppTheme.Blue);

            if (status != null && !status.IsDisposed)
                status.Text = $"SQLite incremental · {file} · {ProjectTitle()}";

            UpdateSidebarFooterStatus();
        }
        catch
        {
            // La persistencia no debe depender de la barra de estado.
        }
    }

    private void OfferRestoreLatestSQLiteOnStartup()
    {
        try
        {
            // Si ya se recuperó un autoguardado JSON u otro proyecto, no molestar.
            if (HasUsefulProjectContent()) return;

            string dir = SQLiteDirectory();
            if (!Directory.Exists(dir)) return;

            var latest = Directory.GetFiles(dir, "*.pepro.db")
                .Select(path => new FileInfo(path))
                .Where(file => file.Exists && file.Length > 0)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latest == null) return;
            if (latest.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-30)) return;

            var resp = MessageBox.Show(
                $"Se encontró una base SQLite incremental no recuperada:\n\n{latest.Name}\nFecha: {latest.LastWriteTime:dd/MM/yyyy HH:mm}\n\n¿Quieres recuperar este trabajo?",
                "Recuperar SQLite incremental",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (resp != DialogResult.Yes) return;

            LoadProjectFromSQLite(latest.FullName, keepProjectPath: "");
            MarkProjectDirty();
            NavigateAfterProjectLoad();
            status.Text = $"SQLite recuperado: {latest.Name}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Buscar recuperación SQLite al iniciar", showUser: false);
        }
    }

    private async Task<bool> OfferRestoreSQLiteForProjectAsync(string projectPath)
    {
        try
        {
            string dbPath = GetSQLiteDatabasePathForProject(projectPath);
            if (!File.Exists(dbPath)) return false;

            var projectFile = new FileInfo(projectPath);
            var dbFile = new FileInfo(dbPath);
            if (!dbFile.Exists || dbFile.Length == 0) return false;
            if (projectFile.Exists && dbFile.LastWriteTimeUtc <= projectFile.LastWriteTimeUtc) return false;

            DateTime savedAt;
            try
            {
                savedAt = GetCachedSQLiteLastSavedAt(dbPath);
            }
            catch
            {
                savedAt = dbFile.LastWriteTime;
            }

            var resp = MessageBox.Show(
                $"Este proyecto tiene una base SQLite incremental más reciente:\n\n{dbFile.Name}\nFecha: {savedAt:dd/MM/yyyy HH:mm:ss}\n\n¿Quieres recuperar la versión SQLite?",
                "Recuperar SQLite incremental",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (resp != DialogResult.Yes) return false;

            await LoadProjectFromSQLiteAsync(dbPath, keepProjectPath: projectPath);
            MarkProjectDirty();
            return true;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Recuperar SQLite del proyecto", showUser: false);
            return false;
        }
    }

    private void LoadProjectFromSQLite(string databasePath, string? keepProjectPath)
    {
        var data = LoadSQLiteSnapshotWithBackupFallback(databasePath);
        ApplyProjectSnapshot(data);
        currentProjectPath = keepProjectPath ?? "";
        currentSQLiteDatabasePath = databasePath;
        try
        {
            lastSQLiteSaveAt = GetCachedSQLiteLastSavedAt(databasePath);
        }
        catch
        {
            lastSQLiteSaveAt = File.Exists(databasePath) ? File.GetLastWriteTime(databasePath) : DateTime.MinValue;
        }
        sqliteDirtyScopes.Clear();
        UpdateSQLiteStatusBar("recuperado", databasePath);
    }

    private async Task LoadProjectFromSQLiteAsync(string databasePath, string? keepProjectPath)
    {
        ProjectFileData data;
        using (BeginBusyOperation("Cargando SQLite sin bloquear la interfaz..."))
        {
            data = await services.ProjectRepository.LoadSQLiteSnapshotAsync(databasePath);
        }

        ApplyProjectSnapshot(data);
        currentProjectPath = keepProjectPath ?? "";
        currentSQLiteDatabasePath = databasePath;
        try
        {
            lastSQLiteSaveAt = GetCachedSQLiteLastSavedAt(databasePath);
        }
        catch
        {
            lastSQLiteSaveAt = File.Exists(databasePath) ? File.GetLastWriteTime(databasePath) : DateTime.MinValue;
        }
        sqliteDirtyScopes.Clear();
        UpdateSQLiteStatusBar("recuperado", databasePath);
    }
}

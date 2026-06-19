using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectPersistenceService
{
    private readonly MainForm _shell;

    private readonly System.Windows.Forms.Timer sqliteSaveTimer = new();
    private readonly System.Windows.Forms.Timer autoSaveTimer = new();
    private readonly System.Windows.Forms.Timer statusClockTimer = new();
    private readonly string autoSaveSessionId = DateTime.Now.ToString("yyyyMMdd_HHmmss");
    private readonly HashSet<string> sqliteDirtyScopes = new(StringComparer.OrdinalIgnoreCase);

    private const int SQLiteSaveDebounceMs = AutoSaveIntervalMs;
    internal const int AutoSaveIntervalMs = 8 * 1000;
    private const int SQLiteBackupSlots = 10;
    private static readonly TimeSpan SQLiteBackupMinInterval = TimeSpan.FromMinutes(5);

    private bool sqliteSaveInProgress;
    private bool autoSaveInProgress;
    private bool hasUnsavedChanges;
    private DateTime lastAutoSaveAt = DateTime.MinValue;
    private DateTime lastSQLiteSaveAt = DateTime.MinValue;
    private DateTime lastSQLiteBackupAt = DateTime.MinValue;
    private string currentSQLiteDatabasePath = "";

    internal bool HasUnsavedChanges => hasUnsavedChanges;
    internal DateTime LastSQLiteSaveAt => lastSQLiteSaveAt;
    internal DateTime LastAutoSaveAt => lastAutoSaveAt;
    internal string CurrentSQLiteDatabasePath => currentSQLiteDatabasePath;

    internal ProjectPersistenceService(MainForm shell) => _shell = shell;

    internal void Initialize()
    {
        autoSaveTimer.Interval = AutoSaveIntervalMs;

        sqliteSaveTimer.Interval = SQLiteSaveDebounceMs;
        sqliteSaveTimer.Tick += async (_, _) =>
        {
            sqliteSaveTimer.Stop();
            await PersistProjectToSQLiteAsync("incremental", force: false);
        };

        statusClockTimer.Interval = 10_000;
        statusClockTimer.Tick += (_, _) => _shell.ShellPresentation.UpdateAutoSaveStatusBar();
        statusClockTimer.Start();

        _shell.FormClosing += (_, _) =>
        {
            autoSaveTimer.Stop();
            statusClockTimer.Stop();
            sqliteSaveTimer.Stop();
            PersistProjectToSQLite("cierre incremental", force: true);
        };
    }

    internal void MarkProjectDirty()
    {
        _shell.ShellOps.InvalidateFinalReviewCache(ResolveSQLiteScopeFromCurrentPage());
        hasUnsavedChanges = true;
        _shell.ShellState.Session.MarkDirty(ResolveSQLiteScopeFromCurrentPage());
        _shell.ShellPresentation.UpdateBudgetStatusBar();
        _shell.ShellPresentation.UpdateAlertIndicators();

        ScheduleSQLiteIncrementalSave();
    }

    internal void MarkProjectDirty(params string[] scopes)
    {
        _shell.ShellOps.InvalidateFinalReviewCache(scopes == null || scopes.Length == 0
            ? ResolveSQLiteScopeFromCurrentPage()
            : string.Join(", ", scopes));
        hasUnsavedChanges = true;
        _shell.ShellState.Session.MarkDirty(scopes ?? Array.Empty<string>());
        _shell.ShellPresentation.UpdateBudgetStatusBar();
        _shell.ShellPresentation.UpdateAlertIndicators();

        if (scopes != null && scopes.Length > 0)
        {
            foreach (var scope in scopes)
                QueueSQLiteDirtyScope(scope);
        }
        else
        {
            QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());
        }

        StartSQLiteAutoSaveTimer();

        if (!_shell.ShellOps.SyncingAutoApus && scopes != null)
        {
            bool frozen = _shell.ShellState.Session.ProjectInfo.PreciosCongelados;
            if (!frozen && scopes.Contains("cubicacion", StringComparer.OrdinalIgnoreCase))
                _shell.ShellOps.SyncAutoApusFromCubicacion();
            else if (!frozen && scopes.Contains("materiales", StringComparer.OrdinalIgnoreCase))
                _shell.ShellOps.RefreshApuPricesFromCatalog(notify: false);
        }
    }

    internal void MarkProjectSaved()
    {
        hasUnsavedChanges = false;
        _shell.ShellState.Session.MarkSaved();
        _shell.ShellPresentation.UpdateBudgetStatusBar();
        _shell.ShellPresentation.UpdateAlertIndicators();
    }

    internal void ClearSQLiteDirtyScopes() => sqliteDirtyScopes.Clear();

    internal void SetCurrentSQLiteDatabasePath(string path) => currentSQLiteDatabasePath = path ?? "";

    internal void SetLastSQLiteSaveAt(DateTime savedAt) => SetSQLiteSavedAt(savedAt);

    internal void QueueAllSQLiteScopes()
    {
        sqliteDirtyScopes.Add("project_info");
        sqliteDirtyScopes.Add("itemizado");
        sqliteDirtyScopes.Add("materiales");
        sqliteDirtyScopes.Add("cubicacion");
        sqliteDirtyScopes.Add("qty_headers");
        sqliteDirtyScopes.Add("plantillas");
        sqliteDirtyScopes.Add("conjuntos_electricos");
        sqliteDirtyScopes.Add("calculadora");
        sqliteDirtyScopes.Add("versiones");
        sqliteDirtyScopes.Add("apu");
        sqliteDirtyScopes.Add("ordenes_cambio");
        sqliteDirtyScopes.Add("meta");
    }

    internal string GetCurrentAutoSavePath()
    {
        if (!string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectPath))
            return GetAutoSavePathForProject(_shell.ShellState.CurrentProjectPath);

        string file = $"{_shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle())}_{autoSaveSessionId}.pepro.autosave";
        return Path.Combine(AutoSaveDirectory(), file);
    }

    internal void DeleteAutoSaveFile(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (File.Exists(path)) File.Delete(path);
            string tmp = path + ".tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Eliminar autoguardado temporal", showUser: false);
        }
    }

    internal async Task PersistProjectToSQLiteAsync(string reason, bool force, ProjectFileData? snapshotOverride = null)
    {
        if (sqliteSaveInProgress) return;
        if (!force && !_shell.ShellOps.HasUsefulProjectContent()) return;
        if (!force && sqliteDirtyScopes.Count == 0) return;

        try
        {
            sqliteSaveInProgress = true;
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string dbPath = GetCurrentSQLiteDatabasePath();
            bool firstDatabaseSync = !File.Exists(dbPath);
            var savedAt = DateTime.Now;
            SetSQLiteSavedAt(savedAt);
            var snapshot = snapshotOverride ?? _shell.ShellOps.CreateProjectSnapshot();
            string savedScopes;

            bool showBusy = force || firstDatabaseSync;
            IDisposable? busyScope = showBusy ? _shell.ShellOps.BeginBusyOperation($"Guardando SQLite incremental: {reason}...") : null;
            try
            {
                if (firstDatabaseSync)
                {
                    await _shell.ShellState.Services.ProjectRepository.SaveSQLiteSnapshotAsync(dbPath, snapshot);
                    sqliteDirtyScopes.Clear();
                    _shell.ShellState.Session.ClearDirtyScopes();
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
                        await _shell.ShellState.Services.ProjectRepository.SaveSQLiteIncrementalAsync(dbPath, snapshot, scopesToSave);
                        _shell.ShellState.Session.ClearDirtyScopes(scopesToSave);
                    }

                    savedScopes = scopesToSave.Length == 0 ? "sin cambios pendientes" : string.Join(", ", scopesToSave);
                }
            }
            finally
            {
                busyScope?.Dispose();
            }

            string backupInfo = await RotateSQLiteBackupIfNeededAsync(dbPath, reason, force || firstDatabaseSync);
            UpdateSQLiteStatusBar($"{reason}: {savedScopes}{backupInfo}", dbPath);
            ErrorReporter.Info("SQLite", $"{reason}: {savedScopes}{backupInfo}");
            MarkProjectSaved();
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "SQLite incremental por cambios", showUser: false);
        }
        finally
        {
            sqliteSaveInProgress = false;
            if (sqliteDirtyScopes.Count > 0)
                StartSQLiteAutoSaveTimer();
        }
    }

    internal async Task ForceSaveFromStatusBarAsync()
    {
        try
        {
            _shell.ShellLayout.SaveCurrentUiStateSafe();
            if (!_shell.ShellOps.HasUsefulProjectContent())
            {
                _shell.ShellPresentation.UpdateAutoSaveStatusBar();
                _shell.ShellPresentation.ShowToast("Autoguardado", "No hay contenido útil para guardar todavía.", ToastKind.Info, 1600);
                return;
            }

            if (sqliteDirtyScopes.Count == 0 && hasUnsavedChanges)
                QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());

            await PersistProjectToSQLiteAsync("guardado manual desde status bar", force: true);
            lastAutoSaveAt = DateTime.Now;
            MarkProjectSaved();
            _shell.ShellPresentation.UpdateAutoSaveStatusBar();
            _shell.ShellPresentation.ShowToast("Guardado", "Proyecto guardado desde la barra de estado.", ToastKind.Success, 1800);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Guardar desde indicador de autoguardado", showUser: true);
            _shell.ShellPresentation.UpdateAutoSaveStatusBar();
        }
    }

    internal void AutoSaveProject(bool force)
    {
        if (autoSaveInProgress) return;
        if (!force && !hasUnsavedChanges) return;
        if (force && !hasUnsavedChanges) return;
        if (!_shell.ShellOps.HasUsefulProjectContent()) return;

        try
        {
            autoSaveInProgress = true;
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string path = GetCurrentAutoSavePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? AutoSaveDirectory());

            var json = JsonSerializer.Serialize(_shell.ShellOps.CreateProjectSnapshot(), _shell.ShellOps.ProjectJsonOptions());
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            File.Copy(tmp, path, overwrite: true);
            File.Delete(tmp);

            lastAutoSaveAt = DateTime.Now;
            _shell.ShellPresentation.UpdateAutoSaveStatusBar();
            _shell.ShellPresentation.UpdateModernStatusBar("Autoguardado", Path.GetFileName(path), AppTheme.Green);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Autoguardado temporal", showUser: false);
        }
        finally
        {
            autoSaveInProgress = false;
        }
    }

    internal void OfferRestoreLatestAutosaveOnStartup()
    {
        try
        {
            string dir = AutoSaveDirectory();
            if (!Directory.Exists(dir)) return;

            var latest = Directory.GetFiles(dir, "*.pepro.autosave")
                .Select(path => new FileInfo(path))
                .Where(file => file.Exists && file.Length > 0)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latest == null) return;
            if (latest.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-30)) return;

            var resp = MessageBox.Show(
                $"Se encontró un autoguardado no recuperado:\n\n{latest.Name}\nFecha: {latest.LastWriteTime:dd/MM/yyyy HH:mm}\n\n¿Quieres recuperar este trabajo?",
                "Recuperar autoguardado",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (resp == DialogResult.Yes)
            {
                LoadProjectFromAutoSave(latest.FullName, keepProjectPath: "");
                _shell.ShellNavigation.NavigationNavigateTo(NavigationPage.Dashboard);
                _shell.ShellNavigation.RebuildCurrentPageAfterHistory();
                MarkProjectDirty();
                _shell.ShellLayout.Status.Text = $"Autoguardado recuperado: {latest.Name}";
            }
            else
            {
                DeleteAutoSaveFile(latest.FullName);
            }
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Buscar autoguardado al iniciar", showUser: false);
        }
    }

    internal bool OfferRestoreAutosaveForProject(string projectPath)
    {
        try
        {
            string autosavePath = GetAutoSavePathForProject(projectPath);
            if (!File.Exists(autosavePath)) return false;

            var projectFile = new FileInfo(projectPath);
            var autosaveFile = new FileInfo(autosavePath);
            if (!autosaveFile.Exists || autosaveFile.Length == 0) return false;
            if (projectFile.Exists && autosaveFile.LastWriteTimeUtc <= projectFile.LastWriteTimeUtc) return false;

            var resp = MessageBox.Show(
                $"Este proyecto tiene un autoguardado más reciente:\n\n{autosaveFile.Name}\nFecha: {autosaveFile.LastWriteTime:dd/MM/yyyy HH:mm}\n\n¿Quieres recuperar la versión autoguardada?",
                "Recuperar autoguardado",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (resp != DialogResult.Yes)
            {
                DeleteAutoSaveFile(autosavePath);
                return false;
            }

            LoadProjectFromAutoSave(autosavePath, keepProjectPath: projectPath);
            MarkProjectDirty();
            return true;
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Recuperar autoguardado del proyecto", showUser: false);
            return false;
        }
    }

    internal void OfferRestoreLatestSQLiteOnStartup()
    {
        try
        {
            if (_shell.ShellOps.HasUsefulProjectContent()) return;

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
            _shell.ShellNavigation.NavigateAfterProjectLoad();
            _shell.ShellLayout.Status.Text = $"SQLite recuperado: {latest.Name}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Buscar recuperación SQLite al iniciar", showUser: false);
        }
    }

    internal async Task<bool> OfferRestoreSQLiteForProjectAsync(string projectPath)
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
            _shell.ShellPresentation.ReportHandledException(ex, "Recuperar SQLite del proyecto", showUser: false);
            return false;
        }
    }

    internal ProjectFileData LoadSQLiteSnapshotWithBackupFallback(string databasePath)
    {
        try
        {
            return _shell.ShellState.Services.ProjectRepository.LoadSQLiteSnapshot(databasePath);
        }
        catch (Exception ex)
        {
            string backupPath = _shell.ShellState.Services.ProjectRepository.GetLatestUsableSQLiteBackup(databasePath);
            if (string.IsNullOrWhiteSpace(backupPath))
                throw;

            var resp = MessageBox.Show(
                $"La base SQLite principal no se pudo abrir o parece estar dañada.\n\nBase: {Path.GetFileName(databasePath)}\nError: {ex.Message}\n\nSe encontró un backup usable:\n{Path.GetFileName(backupPath)}\nFecha: {File.GetLastWriteTime(backupPath):dd/MM/yyyy HH:mm}\n\n¿Quieres restaurar este backup y continuar?",
                "Recuperar backup SQLite",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (resp != DialogResult.Yes)
                throw;

            if (!_shell.ShellState.Services.ProjectRepository.RestoreSQLiteBackup(backupPath, databasePath))
                throw new InvalidDataException("No se pudo restaurar el backup SQLite seleccionado.");

            return _shell.ShellState.Services.ProjectRepository.LoadSQLiteSnapshot(databasePath);
        }
    }

    internal void LoadProjectFromSQLite(string databasePath, string? keepProjectPath)
    {
        var data = LoadSQLiteSnapshotWithBackupFallback(databasePath);
        _shell.ShellOps.ApplyProjectSnapshot(data);
        _shell.ShellState.CurrentProjectPath = keepProjectPath ?? "";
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

    internal async Task LoadProjectFromSQLiteAsync(string databasePath, string? keepProjectPath)
    {
        ProjectFileData data;
        using (_shell.ShellOps.BeginBusyOperation("Cargando SQLite sin bloquear la interfaz..."))
        {
            data = await _shell.ShellState.Services.ProjectRepository.LoadSQLiteSnapshotAsync(databasePath);
        }

        _shell.ShellOps.ApplyProjectSnapshot(data);
        _shell.ShellState.CurrentProjectPath = keepProjectPath ?? "";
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

    internal DateTime GetCachedSQLiteLastSavedAt(string databasePath)
    {
        if (!string.IsNullOrWhiteSpace(currentSQLiteDatabasePath)
            && string.Equals(Path.GetFullPath(currentSQLiteDatabasePath), Path.GetFullPath(databasePath), StringComparison.OrdinalIgnoreCase)
            && lastSQLiteSaveAt != DateTime.MinValue)
            return lastSQLiteSaveAt;

        if (_shell.ShellState.Session.LastSQLiteSavedAt != DateTime.MinValue)
        {
            lastSQLiteSaveAt = _shell.ShellState.Session.LastSQLiteSavedAt;
            return lastSQLiteSaveAt;
        }

        DateTime savedAt = _shell.ShellState.Services.ProjectRepository.GetSQLiteLastSavedAt(databasePath);
        SetSQLiteSavedAt(savedAt);
        return savedAt;
    }

    internal void UpdateSQLiteStatusBar(string reason, string dbPath)
    {
        try
        {
            string file = Path.GetFileName(dbPath);

            if (_shell.ShellLayout.Status != null && !_shell.ShellLayout.Status.IsDisposed)
                _shell.ShellLayout.Status.Text = $"SQLite incremental · {file} · {_shell.ShellOps.ProjectTitle()}";
        }
        catch
        {
        }
    }

    private void ScheduleSQLiteIncrementalSave()
    {
        if (!_shell.ShellOps.HasUsefulProjectContent()) return;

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

    private string ResolveSQLiteScopeFromCurrentPage()
    {
        return _shell.ShellState.CurrentPage switch
        {
            "Itemizado" => "itemizado",
            "Cubicacion" => "cubicacion",
            "Buscador" => "materiales",
            "Plantillas" => "plantillas",
            "ConjuntosElectricos" => "conjuntos_electricos",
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
        if (!force && !_shell.ShellOps.HasUsefulProjectContent()) return;
        if (!force && sqliteDirtyScopes.Count == 0) return;

        try
        {
            sqliteSaveInProgress = true;
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string dbPath = GetCurrentSQLiteDatabasePath();
            bool firstDatabaseSync = !File.Exists(dbPath);
            var savedAt = DateTime.Now;
            SetSQLiteSavedAt(savedAt);
            var snapshot = _shell.ShellOps.CreateProjectSnapshot();

            string savedScopes;
            if (firstDatabaseSync)
            {
                _shell.ShellState.Services.ProjectRepository.SaveSQLiteSnapshot(dbPath, snapshot);
                sqliteDirtyScopes.Clear();
                _shell.ShellState.Session.ClearDirtyScopes();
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
                    _shell.ShellState.Services.ProjectRepository.SaveSQLiteIncremental(dbPath, snapshot, scopesToSave);
                    _shell.ShellState.Session.ClearDirtyScopes(scopesToSave);
                }

                savedScopes = scopesToSave.Length == 0 ? "sin cambios pendientes" : string.Join(", ", scopesToSave);
            }

            string backupInfo = RotateSQLiteBackupIfNeeded(dbPath, reason, force || firstDatabaseSync);
            UpdateSQLiteStatusBar($"{reason}: {savedScopes}{backupInfo}", dbPath);
            MarkProjectSaved();
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "SQLite incremental por cambios", showUser: false);
        }
        finally
        {
            sqliteSaveInProgress = false;
            if (sqliteDirtyScopes.Count > 0)
                StartSQLiteAutoSaveTimer();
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
            using (_shell.ShellOps.BeginBusyOperation("Creando backup SQLite..."))
            {
                backupPath = await _shell.ShellState.Services.ProjectRepository.CreateNumberedSQLiteBackupAsync(dbPath, SQLiteBackupSlots, reason);
            }

            if (string.IsNullOrWhiteSpace(backupPath))
                return "";

            lastSQLiteBackupAt = DateTime.Now;
            return $" · backup {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Rotación de backups SQLite", showUser: false);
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

            string backupPath = _shell.ShellState.Services.ProjectRepository.CreateNumberedSQLiteBackup(dbPath, SQLiteBackupSlots, reason);
            if (string.IsNullOrWhiteSpace(backupPath))
                return "";

            lastSQLiteBackupAt = DateTime.Now;
            return $" · backup {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Rotación de backups SQLite", showUser: false);
            return " · backup pendiente";
        }
    }

    private string GetCurrentSQLiteDatabasePath()
    {
        if (!string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectPath))
        {
            if (_shell.ShellState.CurrentProjectPath.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
            {
                currentSQLiteDatabasePath = _shell.ShellState.CurrentProjectPath;
                return currentSQLiteDatabasePath;
            }
            currentSQLiteDatabasePath = GetSQLiteDatabasePathForProject(_shell.ShellState.CurrentProjectPath);
            return currentSQLiteDatabasePath;
        }

        if (!string.IsNullOrWhiteSpace(currentSQLiteDatabasePath))
            return currentSQLiteDatabasePath;

        string file = $"{_shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle())}_{autoSaveSessionId}.db";
        currentSQLiteDatabasePath = Path.Combine(SQLiteDirectory(), file);
        return currentSQLiteDatabasePath;
    }

    private string GetSQLiteDatabasePathForProject(string projectPath)
    {
        return _shell.ShellState.Services.ProjectRepository.GetSQLiteDatabasePathForProject(
            projectPath,
            SQLiteDirectory(),
            _shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle()));
    }

    private void SetSQLiteSavedAt(DateTime savedAt)
    {
        lastSQLiteSaveAt = savedAt == default ? DateTime.Now : savedAt;
        _shell.ShellState.Session.SetSQLiteSavedAt(lastSQLiteSaveAt);
    }

    private static string SQLiteDirectory()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "PresupuestoElectricoPRO", "Database");
    }

    private static string AutoSaveDirectory()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "PresupuestoElectricoPRO", "Autosave");
    }

    private string GetAutoSavePathForProject(string projectPath)
    {
        string dir = Path.GetDirectoryName(projectPath) ?? AutoSaveDirectory();
        string name = Path.GetFileNameWithoutExtension(projectPath);
        if (string.IsNullOrWhiteSpace(name)) name = _shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle());
        return Path.Combine(dir, name + ".pepro.autosave");
    }

    private void LoadProjectFromAutoSave(string autosavePath, string? keepProjectPath)
    {
        string json = File.ReadAllText(autosavePath, Encoding.UTF8);
        var data = JsonSerializer.Deserialize<ProjectFileData>(json, _shell.ShellOps.ProjectJsonOptions());
        if (data == null)
            throw new InvalidOperationException("El archivo de autoguardado no contiene un proyecto válido.");

        _shell.ShellOps.ApplyProjectSnapshot(data);
        _shell.ShellState.CurrentProjectPath = keepProjectPath ?? "";
    }
}

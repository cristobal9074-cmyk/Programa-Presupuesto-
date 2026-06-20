using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectPersistenceService
{
    private readonly IProjectLifecycleShell _shell;
    private readonly ProjectAutoSaveService autoSave;
    private readonly ProjectBackupService backup;

    private readonly System.Windows.Forms.Timer sqliteSaveTimer = new();
    private readonly System.Windows.Forms.Timer autoSaveTimer = new();
    private readonly System.Windows.Forms.Timer statusClockTimer = new();
    private readonly string sessionId = AppClock.Now.ToString("yyyyMMdd_HHmmss");
    private readonly HashSet<string> sqliteDirtyScopes = new(StringComparer.OrdinalIgnoreCase);

    private const int SQLiteSaveDebounceMs = 8 * 1000;
    internal const int AutoSaveIntervalMs = 30 * 60 * 1000;

    private bool sqliteSaveInProgress;
    private bool hasUnsavedChanges;
    private bool autoSaveEnabled = true;
    private DateTime lastSQLiteSaveAt = DateTime.MinValue;
    private string currentSQLiteDatabasePath = "";

    internal bool HasUnsavedChanges => hasUnsavedChanges;
    internal bool AutoSaveEnabled => autoSaveEnabled;
    internal DateTime LastSQLiteSaveAt => lastSQLiteSaveAt;
    internal DateTime LastAutoSaveAt => autoSave.LastSavedAt;
    internal string CurrentSQLiteDatabasePath => currentSQLiteDatabasePath;

    internal ProjectPersistenceService(IProjectLifecycleShell shell)
    {
        _shell = shell;
        autoSave = new ProjectAutoSaveService(shell);
        backup = new ProjectBackupService(shell);
    }

    internal void Initialize()
    {
        autoSaveTimer.Interval = AutoSaveIntervalMs;
        autoSaveTimer.Tick += (_, _) =>
        {
            autoSaveTimer.Stop();
            AutoSaveProject(force: false);
            if (autoSaveEnabled && hasUnsavedChanges)
                autoSaveTimer.Start();
        };

        sqliteSaveTimer.Interval = SQLiteSaveDebounceMs;
        sqliteSaveTimer.Tick += async (_, _) =>
        {
            sqliteSaveTimer.Stop();
            await PersistProjectToSQLiteAsync("incremental", force: false);
        };

        statusClockTimer.Interval = 10_000;
        statusClockTimer.Tick += (_, _) => _shell.ShellPresentation.UpdateAutoSaveStatusBar();
        statusClockTimer.Start();

        _shell.ShellForm.FormClosing += (_, _) =>
        {
            autoSaveTimer.Stop();
            statusClockTimer.Stop();
            sqliteSaveTimer.Stop();
            AutoSaveProject(force: true);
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
        StartAutoSaveTimer();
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
        StartAutoSaveTimer();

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
        autoSaveTimer.Stop();
    }

    internal void ToggleAutoSaveEnabled()
    {
        autoSaveEnabled = !autoSaveEnabled;
        if (autoSaveEnabled)
        {
            StartAutoSaveTimer();
            _shell.ShellPresentation.ShowToast("Autoguardado", "Autoguardado activado cada 30 minutos.", ToastKind.Success, 1800);
        }
        else
        {
            autoSaveTimer.Stop();
            _shell.ShellPresentation.ShowToast("Autoguardado", "Autoguardado desactivado. Usa Guardar para conservar cambios.", ToastKind.Warning, 2200);
        }

        _shell.ShellPresentation.UpdateAutoSaveStatusBar();
        _shell.ShellPresentation.UpdateNavBarData();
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
        sqliteDirtyScopes.Add("cubicacion_sc");
        sqliteDirtyScopes.Add("zonas");
        sqliteDirtyScopes.Add("mediciones");
        sqliteDirtyScopes.Add("meta");
    }

    internal string GetCurrentAutoSavePath() => autoSave.GetCurrentAutoSavePath();

    internal void DeleteAutoSaveFile(string? path) => autoSave.DeleteAutoSaveFile(path);

    internal async Task PersistProjectToSQLiteAsync(string reason, bool force, ProjectFileData? snapshotOverride = null)
    {
        if (sqliteSaveInProgress) return;
        if (!force && !_shell.ShellOps.HasUsefulProjectContent()) return;
        if (!force && sqliteDirtyScopes.Count == 0) return;

        string[]? scopesAttempted = null;
        try
        {
            sqliteSaveInProgress = true;
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string dbPath = GetCurrentSQLiteDatabasePath();
            bool firstDatabaseSync = !File.Exists(dbPath);
            var snapshot = snapshotOverride ?? _shell.ShellOps.CreateProjectSnapshot();
            string savedScopes;

            bool showBusy = force || firstDatabaseSync;
            IDisposable? busyScope = showBusy ? _shell.ShellOps.BeginBusyOperation($"Guardando SQLite incremental: {reason}...") : null;
            try
            {
                if (firstDatabaseSync)
                {
                    await _shell.ShellState.Shell.Project.Repository.SaveSQLiteSnapshotAsync(dbPath, snapshot);
                    sqliteDirtyScopes.Clear();
                    _shell.ShellState.Session.ClearDirtyScopes();
                    savedScopes = "sync inicial";
                }
                else
                {
                    if (force && sqliteDirtyScopes.Count == 0 && hasUnsavedChanges)
                        QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());

                    scopesAttempted = sqliteDirtyScopes.OrderBy(x => x).ToArray();

                    if (scopesAttempted.Length > 0)
                    {
                        await _shell.ShellState.Shell.Project.Repository.SaveSQLiteIncrementalAsync(dbPath, snapshot, scopesAttempted);
                        sqliteDirtyScopes.Clear();
                        _shell.ShellState.Session.ClearDirtyScopes(scopesAttempted);
                    }

                    savedScopes = scopesAttempted.Length == 0 ? "sin cambios pendientes" : string.Join(", ", scopesAttempted);
                }
            }
            finally
            {
                busyScope?.Dispose();
            }

            SetSQLiteSavedAt(AppClock.Now);
            string backupInfo = await backup.RotateIfNeededAsync(dbPath, reason, force || firstDatabaseSync);
            UpdateSQLiteStatusBar($"{reason}: {savedScopes}{backupInfo}", dbPath);
            ErrorReporter.Info("SQLite", $"{reason}: {savedScopes}{backupInfo}");
            MarkProjectSaved();
        }
        catch (Exception ex)
        {
            hasUnsavedChanges = true;
            if (scopesAttempted is { Length: > 0 })
            {
                foreach (string scope in scopesAttempted)
                    sqliteDirtyScopes.Add(scope);
            }

            string context = SqliteStorageMessages.IsDatabaseLocked(ex)
                ? "Guardado SQLite bloqueado"
                : "Guardado SQLite";
            _shell.ShellPresentation.ReportHandledException(ex, context, showUser: true);
            _shell.ShellPresentation.UpdateAutoSaveStatusBar();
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
        if (!autoSaveEnabled && !force)
            return;

        autoSave.Save(force, hasUnsavedChanges);
    }

    internal void OfferRestoreLatestAutosaveOnStartup()
    {
        autoSave.OfferRestoreLatestOnStartup(path =>
        {
            autoSave.LoadFromAutoSave(path, keepProjectPath: "");
            _shell.ShellNavigation.NavigationNavigateTo(NavigationPage.Dashboard);
            _shell.ShellNavigation.RebuildCurrentPageAfterHistory();
            MarkProjectDirty();
        });
    }

    internal bool OfferRestoreAutosaveForProject(string projectPath)
    {
        bool restored = autoSave.OfferRestoreForProject(projectPath);
        if (restored)
            MarkProjectDirty();

        return restored;
    }

    internal void OfferRestoreLatestSQLiteOnStartup()
    {
        try
        {
            if (_shell.ShellOps.HasUsefulProjectContent()) return;

            string dir = ProjectStoragePaths.SQLiteDirectory();
            if (!Directory.Exists(dir)) return;

            var latest = Directory.GetFiles(dir, "*.pepro.db")
                .Select(path => new FileInfo(path))
                .Where(file => file.Exists && file.Length > 0)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latest == null) return;
            if (latest.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-30)) return;

            bool resp = _shell.ShellPresentation.Confirm(
                "Recuperar SQLite incremental",
                $"Se encontró una base SQLite incremental no recuperada:\n\n{latest.Name}\nFecha: {latest.LastWriteTime:dd/MM/yyyy HH:mm}\n\n¿Quieres recuperar este trabajo?");

            if (!resp) return;

            LoadProjectFromSQLite(latest.FullName, keepProjectPath: "");
            MarkProjectDirty();
            _shell.ShellNavigation.NavigateAfterProjectLoad();
            _shell.ShellLayout.Status.Text = $"SQLite recuperado: {latest.Name}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Buscar recuperación SQLite al iniciar", showUser: true);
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

            bool resp = _shell.ShellPresentation.Confirm(
                "Recuperar SQLite incremental",
                $"Este proyecto tiene una base SQLite incremental más reciente:\n\n{dbFile.Name}\nFecha: {savedAt:dd/MM/yyyy HH:mm:ss}\n\n¿Quieres recuperar la versión SQLite?");

            if (!resp) return false;

            await LoadProjectFromSQLiteAsync(dbPath, keepProjectPath: projectPath);
            MarkProjectDirty();
            return true;
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Recuperar SQLite del proyecto", showUser: true);
            return false;
        }
    }

    internal ProjectFileData LoadSQLiteSnapshotWithBackupFallback(string databasePath)
        => backup.LoadSQLiteSnapshotWithBackupFallback(databasePath);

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
            data = await _shell.ShellState.Shell.Project.Repository.LoadSQLiteSnapshotAsync(databasePath);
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

        DateTime savedAt = _shell.ShellState.Shell.Project.Repository.GetSQLiteLastSavedAt(databasePath);
        SetSQLiteSavedAt(savedAt);
        return savedAt;
    }

    internal void UpdateSQLiteStatusBar(string reason, string dbPath)
    {
        try
        {
            string file = Path.GetFileName(dbPath);
            string savedLabel = LastSaveStatusFormatter.FormatSavedOkLabel(lastSQLiteSaveAt);

            if (_shell.ShellLayout.Status != null && !_shell.ShellLayout.Status.IsDisposed)
                _shell.ShellLayout.Status.Text = $"SQLite · {file} · {savedLabel} · {_shell.ShellOps.ProjectTitle()}";

            _shell.ShellPresentation.UpdateAutoSaveStatusBar();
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

    private void StartAutoSaveTimer()
    {
        if (!autoSaveEnabled || autoSaveTimer.Enabled || !hasUnsavedChanges) return;
        autoSaveTimer.Start();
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

        string[]? scopesAttempted = null;
        try
        {
            sqliteSaveInProgress = true;
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string dbPath = GetCurrentSQLiteDatabasePath();
            bool firstDatabaseSync = !File.Exists(dbPath);
            var snapshot = _shell.ShellOps.CreateProjectSnapshot();

            string savedScopes;
            if (firstDatabaseSync)
            {
                _shell.ShellState.Shell.Project.Repository.SaveSQLiteSnapshot(dbPath, snapshot);
                sqliteDirtyScopes.Clear();
                _shell.ShellState.Session.ClearDirtyScopes();
                savedScopes = "sync inicial";
            }
            else
            {
                if (force && sqliteDirtyScopes.Count == 0 && hasUnsavedChanges)
                    QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());

                scopesAttempted = sqliteDirtyScopes.OrderBy(x => x).ToArray();

                if (scopesAttempted.Length > 0)
                {
                    _shell.ShellState.Shell.Project.Repository.SaveSQLiteIncremental(dbPath, snapshot, scopesAttempted);
                    sqliteDirtyScopes.Clear();
                    _shell.ShellState.Session.ClearDirtyScopes(scopesAttempted);
                }

                savedScopes = scopesAttempted.Length == 0 ? "sin cambios pendientes" : string.Join(", ", scopesAttempted);
            }

            SetSQLiteSavedAt(AppClock.Now);
            string backupInfo = backup.RotateIfNeeded(dbPath, reason, force || firstDatabaseSync);
            UpdateSQLiteStatusBar($"{reason}: {savedScopes}{backupInfo}", dbPath);
            MarkProjectSaved();
        }
        catch (Exception ex)
        {
            hasUnsavedChanges = true;
            if (scopesAttempted is { Length: > 0 })
            {
                foreach (string scope in scopesAttempted)
                    sqliteDirtyScopes.Add(scope);
            }

            string context = SqliteStorageMessages.IsDatabaseLocked(ex)
                ? "Guardado SQLite bloqueado"
                : "Guardado SQLite";
            _shell.ShellPresentation.ReportHandledException(ex, context, showUser: true);
            _shell.ShellPresentation.UpdateAutoSaveStatusBar();
        }
        finally
        {
            sqliteSaveInProgress = false;
            if (sqliteDirtyScopes.Count > 0)
                StartSQLiteAutoSaveTimer();
        }
    }

    private string GetCurrentSQLiteDatabasePath()
    {
        if (!string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectPath))
        {
            if (ProjectStoragePaths.IsSqliteProjectFile(_shell.ShellState.CurrentProjectPath))
            {
                currentSQLiteDatabasePath = _shell.ShellState.CurrentProjectPath;
                return currentSQLiteDatabasePath;
            }

            currentSQLiteDatabasePath = GetSQLiteDatabasePathForProject(_shell.ShellState.CurrentProjectPath);
            return currentSQLiteDatabasePath;
        }

        if (!string.IsNullOrWhiteSpace(currentSQLiteDatabasePath))
            return currentSQLiteDatabasePath;

        string file = $"{_shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle())}_{sessionId}.db";
        currentSQLiteDatabasePath = Path.Combine(ProjectStoragePaths.SQLiteDirectory(), file);
        return currentSQLiteDatabasePath;
    }

    private string GetSQLiteDatabasePathForProject(string projectPath)
    {
        return ProjectStoragePaths.GetSqliteSidecarPath(
            _shell.ShellState.Shell.Project.Repository,
            projectPath,
            _shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle()));
    }

    private void SetSQLiteSavedAt(DateTime savedAt)
    {
        lastSQLiteSaveAt = savedAt == default ? AppClock.Now : savedAt;
        _shell.ShellState.Session.SetSQLiteSavedAt(lastSQLiteSaveAt);
    }
}

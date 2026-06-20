using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

internal sealed class ProjectOpenService
{
    private readonly IProjectLifecycleShell _shell;

    internal ProjectOpenService(IProjectLifecycleShell shell) => _shell = shell;

    internal async Task<ProjectOpenResult> OpenAsync(string path, ProjectOpenRequest request)
    {
        if (ProjectStoragePaths.IsSqliteProjectFile(path))
            return await OpenSqliteAsync(path, request);

        return await OpenJsonAsync(path, request);
    }

    private async Task<ProjectOpenResult> OpenSqliteAsync(string databasePath, ProjectOpenRequest request)
    {
        var progress = request.Progress;
        progress?.Report((10f, "Conectando base de datos…"));

        ProjectFileData data;
        if (progress == null)
        {
            using (_shell.ShellOps.BeginBusyOperation("Cargando SQLite sin bloquear la interfaz..."))
            {
                data = await _shell.ShellState.Shell.Project.Repository.LoadSQLiteSnapshotAsync(databasePath);
            }
        }
        else
        {
            data = await Task.Run(() => _shell.ShellPersistence.LoadSQLiteSnapshotWithBackupFallback(databasePath));
        }

        progress?.Report((55f, $"Cargando {data.Materiales?.Count ?? 0} materiales…"));
        await Task.Yield();
        _shell.ShellOps.ApplyProjectSnapshot(data);

        progress?.Report((70f, "Aplicando datos de cubicación…"));
        await Task.Yield();
        _shell.ShellState.CurrentProjectPath = request.KeepProjectPath ?? "";
        _shell.ShellPersistence.SetCurrentSQLiteDatabasePath(databasePath);
        _shell.ShellOps.AddRecentFile(databasePath);
        _shell.ShellOps.SaveUserPreferences();

        try
        {
            _shell.ShellPersistence.SetLastSQLiteSaveAt(
                _shell.ShellPersistence.GetCachedSQLiteLastSavedAt(databasePath));
        }
        catch
        {
            _shell.ShellPersistence.SetLastSQLiteSaveAt(File.Exists(databasePath)
                ? File.GetLastWriteTime(databasePath)
                : DateTime.MinValue);
        }

        _shell.ShellPersistence.ClearSQLiteDirtyScopes();

        progress?.Report((85f, "Construyendo vistas…"));
        await Task.Yield();

        if (request.MarkDirtyAfterSqliteLoad)
            _shell.ShellPersistence.MarkProjectDirty();

        ApplyNavigation(request);
        _shell.ShellPersistence.UpdateSQLiteStatusBar("recuperado", databasePath);

        progress?.Report((100f, "¡Listo!"));

        string fileName = Path.GetFileName(databasePath);
        return new ProjectOpenResult
        {
            StatusMessage = $"Proyecto SQLite cargado: {fileName}"
        };
    }

    private async Task<ProjectOpenResult> OpenJsonAsync(string path, ProjectOpenRequest request)
    {
        var progress = request.Progress;
        progress?.Report((5f, "Leyendo archivo…"));

        ProjectFileData data;
        if (progress == null)
        {
            using (_shell.ShellOps.BeginBusyOperation("Cargando proyecto sin bloquear la interfaz..."))
            {
                data = await _shell.ShellState.Shell.Project.Repository.LoadProjectFileAsync(
                    path,
                    _shell.ShellOps.ProjectJsonOptions());
            }
        }
        else
        {
            string json = await Task.Run(() => File.ReadAllText(path, System.Text.Encoding.UTF8));
            progress.Report((20f, "Deserializando proyecto…"));
            data = await Task.Run(() =>
            {
                var opts = _shell.ShellOps.ProjectJsonOptions();
                return JsonSerializer.Deserialize<ProjectFileData>(json, opts)
                       ?? throw new InvalidOperationException("El archivo no contiene un proyecto válido.");
            });
        }

        progress?.Report((55f, $"Cargando {data.Materiales?.Count ?? 0} materiales…"));
        await Task.Yield();
        _shell.ShellOps.ApplyProjectSnapshot(data);

        progress?.Report((75f, "Reconstruyendo interfaz…"));
        await Task.Yield();
        _shell.ShellState.CurrentProjectPath = path;
        _shell.ShellOps.AddRecentFile(path);
        _shell.ShellOps.SaveUserPreferences();
        _shell.ShellPersistence.MarkProjectSaved();

        progress?.Report((85f, "Verificando autoguardado…"));
        bool restoredAutoSave = _shell.ShellPersistence.OfferRestoreAutosaveForProject(path);
        bool restoredSQLite = !restoredAutoSave
            && await _shell.ShellPersistence.OfferRestoreSQLiteForProjectAsync(path);

        progress?.Report((92f, "Construyendo vistas…"));
        await Task.Yield();
        ApplyNavigation(request);

        if (request.SyncSqliteAfterJsonLoad)
        {
            progress?.Report((97f, "Sincronizando base de datos…"));
            await Task.Yield();
            _shell.ShellPersistence.QueueAllSQLiteScopes();
            await _shell.ShellPersistence.PersistProjectToSQLiteAsync("proyecto cargado", force: true);
        }

        progress?.Report((100f, "¡Listo!"));

        string fileName = Path.GetFileName(path);
        string status = restoredAutoSave
            ? $"Proyecto cargado con autoguardado recuperado: {fileName}"
            : restoredSQLite
                ? $"Proyecto cargado con SQLite recuperado: {fileName}"
                : $"Proyecto cargado: {fileName}";

        if (!request.HubNavigation)
            ErrorReporter.Info("Cargar proyecto", $"Proyecto cargado: {fileName}");

        return new ProjectOpenResult
        {
            RestoredAutosave = restoredAutoSave,
            RestoredSQLite = restoredSQLite,
            StatusMessage = status
        };
    }

    private void ApplyNavigation(ProjectOpenRequest request)
    {
        if (request.HubNavigation)
        {
            _shell.ShellNavigation.EnsureProjectWorkspaceShell();
            _shell.ShellNavigation.NavigationNavigateTo(NavigationPage.Dashboard);
            _shell.ShellNavigation.ClearWorkspaceControls();
            _shell.ShellLayout.UpdateCustomTitleBarState();
            _shell.ShellNavigation.BuildPageHeader();
            _shell.ShellNavigation.BuildSidebar();
            _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);
            return;
        }

        _shell.ShellNavigation.NavigateAfterProjectLoad();
    }
}

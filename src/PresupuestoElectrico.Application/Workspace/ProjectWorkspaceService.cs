using System.IO;

namespace PresupuestoElectrico;

public interface IProjectWorkspaceService
{
    BudgetProjectSession Session { get; }
    bool HasOpenProject { get; }
    Task OpenAsync(string path, CancellationToken cancellationToken = default);
    Task SaveAsync(CancellationToken cancellationToken = default);
    Task SaveAsAsync(string path, CancellationToken cancellationToken = default);
    BudgetValidationResult ValidateCurrent();
    void DiscardChanges();
}

public sealed class ProjectWorkspaceService : IProjectWorkspaceService
{
    private readonly IProjectRepository repository;
    private readonly IValidationService validation;

    public ProjectWorkspaceService(BudgetProjectSession session, IProjectRepository repository, IValidationService validation)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
        this.validation = validation ?? throw new ArgumentNullException(nameof(validation));
    }

    public BudgetProjectSession Session { get; }

    public bool HasOpenProject => !string.IsNullOrWhiteSpace(Session.CurrentProjectPath);

    public async Task OpenAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Ruta de proyecto requerida.", nameof(path));

        ProjectFileData data;
        if (ProjectStoragePaths.IsSqliteProjectFile(path))
        {
            data = await LoadSqliteWithBackupFallbackAsync(path, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            data = await LoadJsonWithBackupFallbackAsync(path, cancellationToken).ConfigureAwait(false);
        }

        Session.ApplySnapshot(data, path, markDirty: false);
        Session.MarkSaved();
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(Session.CurrentProjectPath))
            throw new InvalidOperationException("No hay proyecto abierto para guardar.");

        await SaveAsAsync(Session.CurrentProjectPath, cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Ruta de guardado requerida.", nameof(path));

        var snapshot = Session.CreateSnapshot();
        snapshot.Proyecto.FechaModificacion = AppClock.Now;

        if (ProjectStoragePaths.IsSqliteProjectFile(path))
        {
            await CreateSQLiteBackupIfNeededAsync(path, cancellationToken).ConfigureAwait(false);
            await repository.SaveSQLiteSnapshotAsync(path, snapshot, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            CreateJsonBackupIfNeeded(path);
            await repository.SaveProjectFileAsync(path, snapshot, ProjectJsonSerializer.Options, cancellationToken).ConfigureAwait(false);
        }

        Session.ApplySnapshot(snapshot, path, markDirty: false);
        Session.MarkSaved();
    }

    public BudgetValidationResult ValidateCurrent()
    {
        var snapshot = Session.CreateSnapshot();
        return validation.ValidateProject(snapshot);
    }

    public void DiscardChanges()
    {
        if (string.IsNullOrWhiteSpace(Session.CurrentProjectPath))
        {
            Session.NewProject(Environment.UserName);
            return;
        }

        string path = Session.CurrentProjectPath;
        ProjectFileData data = ProjectStoragePaths.IsSqliteProjectFile(path)
            ? repository.LoadSQLiteSnapshot(path)
            : repository.LoadProjectFile(path, ProjectJsonSerializer.Options);

        Session.ApplySnapshot(data, path, markDirty: false);
        Session.MarkSaved();
    }

    private async Task<ProjectFileData> LoadSqliteWithBackupFallbackAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await repository.LoadSQLiteSnapshotAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            string backup = repository.GetLatestUsableSQLiteBackup(path);
            if (string.IsNullOrWhiteSpace(backup))
                throw;

            AppLog.Warning("ProjectWorkspace", $"SQLite principal falló; usando respaldo '{Path.GetFileName(backup)}'.", ex);
            return await repository.LoadSQLiteSnapshotAsync(backup, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<ProjectFileData> LoadJsonWithBackupFallbackAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await repository.LoadProjectFileAsync(path, ProjectJsonSerializer.Options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            string backup = GetJsonBackupPath(path);
            if (!File.Exists(backup))
                throw;

            AppLog.Warning("ProjectWorkspace", $"Archivo principal falló; usando respaldo '{Path.GetFileName(backup)}'.", ex);
            return await repository.LoadProjectFileAsync(backup, ProjectJsonSerializer.Options, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task CreateSQLiteBackupIfNeededAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            return;

        try
        {
            await repository.CreateNumberedSQLiteBackupAsync(path, 6, "Backup previo a guardado", cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warning("ProjectWorkspace", $"No se pudo crear backup SQLite previo para '{path}'.", ex);
        }
    }

    private static void CreateJsonBackupIfNeeded(string path)
    {
        try
        {
            if (!File.Exists(path))
                return;

            string backup = GetJsonBackupPath(path);
            File.Copy(path, backup, overwrite: true);
        }
        catch (Exception ex)
        {
            AppLog.Warning("ProjectWorkspace", $"No se pudo crear backup JSON previo para '{path}'.", ex);
        }
    }

    private static string GetJsonBackupPath(string path) => path + ".bak";
}

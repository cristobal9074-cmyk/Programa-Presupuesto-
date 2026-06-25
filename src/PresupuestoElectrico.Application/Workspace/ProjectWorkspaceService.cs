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
    private readonly IProjectFileFormatDetector formatDetector;

    public ProjectWorkspaceService(BudgetProjectSession session, IProjectRepository repository, IValidationService validation)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
        this.validation = validation ?? throw new ArgumentNullException(nameof(validation));
        formatDetector = new ProjectFileFormatDetector();
    }

    public BudgetProjectSession Session { get; }

    public bool HasOpenProject => !string.IsNullOrWhiteSpace(Session.CurrentProjectPath);

    public async Task OpenAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Ruta de proyecto requerida.", nameof(path));

        var format = formatDetector.Detect(path);
        if (format == ProjectFileFormat.Unknown)
            throw new InvalidDataException("El archivo no contiene un proyecto compatible de Qubi Cost Electrical.");

        ProjectFileData data = format switch
        {
            ProjectFileFormat.Sqlite => await LoadSqliteWithBackupFallbackAsync(path, cancellationToken).ConfigureAwait(false),
            ProjectFileFormat.LegacyJson => await LoadJsonWithBackupFallbackAsync(path, cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidDataException("El archivo no contiene un proyecto compatible de Qubi Cost Electrical.")
        };

        if (format != ProjectFileFormat.Sqlite || ShouldMigrateToCurrentFormat(path))
        {
            await MigrateToCurrentFormatAsync(path, data, cancellationToken).ConfigureAwait(false);
            return;
        }

        Session.ApplySnapshot(data, path, markDirty: false);
        Session.MarkSaved();
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(Session.CurrentProjectPath))
            throw new InvalidOperationException("No hay proyecto abierto para guardar.");
        Session.EnsureWritable("guardar el proyecto");

        await SaveAsAsync(Session.CurrentProjectPath, cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Ruta de guardado requerida.", nameof(path));
        Session.EnsureWritable("guardar como");

        path = NormalizeCurrentProjectPath(path);
        var snapshot = Session.CreateSnapshot();
        snapshot.Proyecto.FechaModificacion = AppClock.Now;

        await CreateSQLiteBackupIfNeededAsync(path, cancellationToken).ConfigureAwait(false);
        await repository.SaveSQLiteSnapshotAsync(path, snapshot, cancellationToken).ConfigureAwait(false);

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
        ProjectFileData data = formatDetector.Detect(path) == ProjectFileFormat.Sqlite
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

    private async Task MigrateToCurrentFormatAsync(string sourcePath, ProjectFileData sourceData, CancellationToken cancellationToken)
    {
        string targetPath = NormalizeCurrentProjectPath(sourcePath);

        try
        {
            if (File.Exists(sourcePath))
                File.Copy(sourcePath, GetMigrationBackupPath(sourcePath), overwrite: true);
        }
        catch (Exception ex)
        {
            AppLog.Warning("ProjectWorkspace", $"No se pudo crear respaldo previo para '{sourcePath}'.", ex);
        }

        if (!PathsEqual(sourcePath, targetPath) && File.Exists(targetPath))
        {
            try
            {
                await repository.CreateNumberedSQLiteBackupAsync(targetPath, 6, "Backup previo a migración").ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppLog.Warning("ProjectWorkspace", $"No se pudo respaldar el destino previo '{targetPath}'.", ex);
            }
        }

        await repository.SaveSQLiteSnapshotAsync(targetPath, sourceData, cancellationToken).ConfigureAwait(false);
        var migrated = await repository.LoadSQLiteSnapshotAsync(targetPath, cancellationToken).ConfigureAwait(false);
        ValidateMigration(sourceData, migrated, sourcePath, targetPath);

        Session.ApplySnapshot(migrated, targetPath, markDirty: false);
        Session.MarkSaved();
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

    private static bool ShouldMigrateToCurrentFormat(string path)
    {
        return !PathsEqual(path, NormalizeCurrentProjectPath(path));
    }

    private static string NormalizeCurrentProjectPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return ProjectFileTypes.CurrentExtension;

        string normalized = path;
        if (Path.GetExtension(normalized).Equals(ProjectFileTypes.SqliteSuffix, StringComparison.OrdinalIgnoreCase))
            normalized = Path.ChangeExtension(normalized, null) ?? normalized;

        return Path.ChangeExtension(normalized, ProjectFileTypes.CurrentExtension) ?? normalized;
    }

    private static string GetMigrationBackupPath(string path) => path + ".bak";

    private static string GetJsonBackupPath(string path) => path + ".bak";

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateMigration(ProjectFileData source, ProjectFileData migrated, string sourcePath, string targetPath)
    {
        if (source.Proyecto.Nombre != migrated.Proyecto.Nombre ||
            source.Proyecto.Cliente != migrated.Proyecto.Cliente ||
            source.Proyecto.Ubicacion != migrated.Proyecto.Ubicacion ||
            source.Proyecto.UsuarioNombre != migrated.Proyecto.UsuarioNombre ||
            source.Proyecto.UsuarioRol != migrated.Proyecto.UsuarioRol ||
            source.Proyecto.MonedaPresupuesto != migrated.Proyecto.MonedaPresupuesto ||
            source.Proyecto.EstadoPresupuesto != migrated.Proyecto.EstadoPresupuesto ||
            source.Proyecto.ValorUfClp != migrated.Proyecto.ValorUfClp ||
            source.Proyecto.TipoCambioUsdClp != migrated.Proyecto.TipoCambioUsdClp ||
            source.Proyecto.GastosGeneralesPct != migrated.Proyecto.GastosGeneralesPct ||
            source.Proyecto.UtilidadPct != migrated.Proyecto.UtilidadPct ||
            source.Proyecto.MetrosCuadrados != migrated.Proyecto.MetrosCuadrados ||
            source.Itemizado.Count != migrated.Itemizado.Count ||
            source.Materiales.Count != migrated.Materiales.Count ||
            source.Cubicacion.Count != migrated.Cubicacion.Count ||
            source.Plantillas.Count != migrated.Plantillas.Count ||
            source.Apus.Count != migrated.Apus.Count ||
            source.Versiones.Count != migrated.Versiones.Count ||
            source.OrdenesCambio.Count != migrated.OrdenesCambio.Count)
        {
            throw new InvalidDataException(
                $"La migración del proyecto '{sourcePath}' a '{targetPath}' no conservó los datos principales.");
        }
    }
}

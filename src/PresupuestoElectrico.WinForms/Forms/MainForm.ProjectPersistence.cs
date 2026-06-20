using System;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectPersistenceService projectPersistence = null!;

    private string CurrentSQLiteDatabasePath => projectPersistence.CurrentSQLiteDatabasePath;

    private void InitializeProjectPersistence()
    {
        projectPersistence = new ProjectPersistenceService(this);
        projectPersistence.Initialize();
    }

    private void MarkProjectDirty() => projectPersistence.MarkProjectDirty();
    private void MarkProjectDirty(params string[] scopes) => projectPersistence.MarkProjectDirty(scopes);
    private void MarkProjectSaved() => projectPersistence.MarkProjectSaved();
    private void ClearSQLiteDirtyScopes() => projectPersistence.ClearSQLiteDirtyScopes();
    private void SetCurrentSQLiteDatabasePath(string path) => projectPersistence.SetCurrentSQLiteDatabasePath(path);
    private void SetLastSQLiteSaveAt(DateTime savedAt) => projectPersistence.SetLastSQLiteSaveAt(savedAt);
    private void QueueAllSQLiteScopes() => projectPersistence.QueueAllSQLiteScopes();
    private string GetCurrentAutoSavePath() => projectPersistence.GetCurrentAutoSavePath();
    private void DeleteAutoSaveFile(string? path) => projectPersistence.DeleteAutoSaveFile(path);
    private Task PersistProjectToSQLiteAsync(string reason, bool force, ProjectFileData? snapshotOverride = null)
        => projectPersistence.PersistProjectToSQLiteAsync(reason, force, snapshotOverride);
    private async Task ForceSaveFromStatusBarAsync() => await projectPersistence.ForceSaveFromStatusBarAsync();
    private void AutoSaveProject(bool force) => projectPersistence.AutoSaveProject(force);
    private void OfferRestoreLatestAutosaveOnStartup() => projectPersistence.OfferRestoreLatestAutosaveOnStartup();
    private bool OfferRestoreAutosaveForProject(string projectPath) => projectPersistence.OfferRestoreAutosaveForProject(projectPath);
    private void OfferRestoreLatestSQLiteOnStartup() => projectPersistence.OfferRestoreLatestSQLiteOnStartup();
    private Task<bool> OfferRestoreSQLiteForProjectAsync(string projectPath) => projectPersistence.OfferRestoreSQLiteForProjectAsync(projectPath);
    private ProjectFileData LoadSQLiteSnapshotWithBackupFallback(string databasePath)
        => projectPersistence.LoadSQLiteSnapshotWithBackupFallback(databasePath);
    private void LoadProjectFromSQLite(string databasePath, string? keepProjectPath)
        => projectPersistence.LoadProjectFromSQLite(databasePath, keepProjectPath);
    private Task LoadProjectFromSQLiteAsync(string databasePath, string? keepProjectPath)
        => projectPersistence.LoadProjectFromSQLiteAsync(databasePath, keepProjectPath);
    private DateTime GetCachedSQLiteLastSavedAt(string databasePath) => projectPersistence.GetCachedSQLiteLastSavedAt(databasePath);
    private void UpdateSQLiteStatusBar(string reason, string dbPath) => projectPersistence.UpdateSQLiteStatusBar(reason, dbPath);

    private bool HasUsefulProjectContent()
    {
        return Itemizado.Count > 0
            || Materiales.Count > 0
            || Cubicacion.Count > 0
            || Plantillas.Count > 0
            || Apus.Count > 0
            || OrdenesCambio.Count > 0
            || !string.Equals(ProjectTitle(), "Proyecto sin nombre", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(ProjectInfo.Cliente?.Trim(), "Cliente sin nombre", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(ProjectInfo.Ubicacion?.Trim(), "Sin ubicación", StringComparison.OrdinalIgnoreCase)
            || ProjectInfo.ValorUfClp > 0
            || ProjectInfo.MetrosCuadrados > 0;
    }
}

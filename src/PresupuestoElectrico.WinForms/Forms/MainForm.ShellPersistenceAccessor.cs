using System;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    internal ShellPersistenceAccessor ShellPersistence { get; }

    internal sealed class ShellPersistenceAccessor
    {
        private readonly MainForm _form;

        internal ShellPersistenceAccessor(MainForm form) => _form = form;

        internal bool HasUnsavedChanges => _form.projectPersistence.HasUnsavedChanges;
        internal bool AutoSaveEnabled => _form.projectPersistence.AutoSaveEnabled;
        internal DateTime LastSQLiteSaveAt => _form.projectPersistence.LastSQLiteSaveAt;
        internal DateTime LastAutoSaveAt => _form.projectPersistence.LastAutoSaveAt;
        internal string CurrentSQLiteDatabasePath => _form.projectPersistence.CurrentSQLiteDatabasePath;

        internal string GetCurrentAutoSavePath() => _form.projectPersistence.GetCurrentAutoSavePath();

        internal void MarkProjectSaved() => _form.projectPersistence.MarkProjectSaved();
        internal void MarkProjectDirty() => _form.projectPersistence.MarkProjectDirty();
        internal void MarkProjectDirty(string scope) => _form.projectPersistence.MarkProjectDirty(scope);
        internal void MarkProjectDirty(params string[] scopes) => _form.projectPersistence.MarkProjectDirty(scopes);
        internal void DeleteAutoSaveFile(string path) => _form.projectPersistence.DeleteAutoSaveFile(path);
        internal void QueueAllSQLiteScopes() => _form.projectPersistence.QueueAllSQLiteScopes();
        internal void SetCurrentSQLiteDatabasePath(string path) => _form.projectPersistence.SetCurrentSQLiteDatabasePath(path);
        internal void ClearSQLiteDirtyScopes() => _form.projectPersistence.ClearSQLiteDirtyScopes();
        internal void SetLastSQLiteSaveAt(DateTime savedAt) => _form.projectPersistence.SetLastSQLiteSaveAt(savedAt);
        internal void ToggleAutoSaveEnabled() => _form.projectPersistence.ToggleAutoSaveEnabled();

        internal Task PersistProjectToSQLiteAsync(string reason, bool force, ProjectFileData? snapshotOverride = null)
            => _form.projectPersistence.PersistProjectToSQLiteAsync(reason, force, snapshotOverride);

        internal Task LoadProjectFromSQLiteAsync(string databasePath, string? keepProjectPath)
            => _form.projectPersistence.LoadProjectFromSQLiteAsync(databasePath, keepProjectPath);

        internal bool OfferRestoreAutosaveForProject(string path) => _form.projectPersistence.OfferRestoreAutosaveForProject(path);

        internal Task<bool> OfferRestoreSQLiteForProjectAsync(string path)
            => _form.projectPersistence.OfferRestoreSQLiteForProjectAsync(path);

        internal DateTime GetCachedSQLiteLastSavedAt(string databasePath)
            => _form.projectPersistence.GetCachedSQLiteLastSavedAt(databasePath);

        internal void UpdateSQLiteStatusBar(string reason, string dbPath)
            => _form.projectPersistence.UpdateSQLiteStatusBar(reason, dbPath);

        internal ProjectFileData LoadSQLiteSnapshotWithBackupFallback(string databasePath)
            => _form.projectPersistence.LoadSQLiteSnapshotWithBackupFallback(databasePath);
    }
}

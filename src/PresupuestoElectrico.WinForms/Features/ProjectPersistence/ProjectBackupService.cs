using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectBackupService
{
    private const int BackupSlots = 10;
    private static readonly TimeSpan BackupMinInterval = TimeSpan.FromMinutes(5);

    private readonly MainForm _shell;
    private DateTime lastBackupAt = DateTime.MinValue;

    internal ProjectBackupService(MainForm shell) => _shell = shell;

    internal ProjectFileData LoadSQLiteSnapshotWithBackupFallback(string databasePath)
    {
        try
        {
            return _shell.ShellState.Shell.Project.Repository.LoadSQLiteSnapshot(databasePath);
        }
        catch (Exception ex)
        {
            if (SqliteStorageMessages.IsSchemaNewerThanApp(ex))
            {
                MessageBox.Show(
                    SqliteStorageMessages.ToUserMessage(ex),
                    "Base de datos más nueva que esta versión",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                throw;
            }

            if (SqliteStorageMessages.IsMigrationFailure(ex))
            {
                string schemaBackupHint = TryGetSchemaBackupDirectory(databasePath);
                string hint = string.IsNullOrWhiteSpace(schemaBackupHint)
                    ? ""
                    : $"\n\nRevisa respaldos previos a la migración en:\n{schemaBackupHint}";

                MessageBox.Show(
                    SqliteStorageMessages.ToUserMessage(ex) + hint,
                    "Error al actualizar base de datos",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                throw;
            }

            string backupPath = _shell.ShellState.Shell.Project.Repository.GetLatestUsableSQLiteBackup(databasePath);
            if (string.IsNullOrWhiteSpace(backupPath))
                throw;

            var resp = MessageBox.Show(
                $"La base SQLite principal no se pudo abrir o parece estar dañada.\n\nBase: {Path.GetFileName(databasePath)}\nError: {ex.Message}\n\nSe encontró un backup usable:\n{Path.GetFileName(backupPath)}\nFecha: {File.GetLastWriteTime(backupPath):dd/MM/yyyy HH:mm}\n\n¿Quieres restaurar este backup y continuar?",
                "Recuperar backup SQLite",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (resp != DialogResult.Yes)
                throw;

            if (!_shell.ShellState.Shell.Project.Repository.RestoreSQLiteBackup(backupPath, databasePath))
                throw new InvalidDataException("No se pudo restaurar el backup SQLite seleccionado.");

            return _shell.ShellState.Shell.Project.Repository.LoadSQLiteSnapshot(databasePath);
        }
    }

    internal async Task<string> RotateIfNeededAsync(string dbPath, string reason, bool force, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
                return "";

            bool dueByTime = lastBackupAt == DateTime.MinValue || DateTime.Now - lastBackupAt >= BackupMinInterval;
            if (!force && !dueByTime)
                return "";

            string backupPath;
            using (_shell.ShellOps.BeginBusyOperation("Creando backup SQLite..."))
            {
                backupPath = await _shell.ShellState.Shell.Project.Repository.CreateNumberedSQLiteBackupAsync(
                    dbPath,
                    BackupSlots,
                    reason,
                    cancellationToken);
            }

            if (string.IsNullOrWhiteSpace(backupPath))
                return "";

            lastBackupAt = DateTime.Now;
            return $" · backup {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Rotación de backups SQLite", showUser: false);
            return " · backup pendiente";
        }
    }

    internal string RotateIfNeeded(string dbPath, string reason, bool force)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath))
                return "";

            bool dueByTime = lastBackupAt == DateTime.MinValue || DateTime.Now - lastBackupAt >= BackupMinInterval;
            if (!force && !dueByTime)
                return "";

            string backupPath = _shell.ShellState.Shell.Project.Repository.CreateNumberedSQLiteBackup(
                dbPath,
                BackupSlots,
                reason);

            if (string.IsNullOrWhiteSpace(backupPath))
                return "";

            lastBackupAt = DateTime.Now;
            return $" · backup {Path.GetFileName(backupPath)}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Rotación de backups SQLite", showUser: false);
            return " · backup pendiente";
        }
    }

    private static string TryGetSchemaBackupDirectory(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            return "";

        string directory = Path.Combine(
            Path.GetDirectoryName(databasePath) ?? AppContext.BaseDirectory,
            Path.GetFileName(databasePath) + ".schema_backups");

        return Directory.Exists(directory) ? directory : "";
    }
}

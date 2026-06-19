using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectAutoSaveService
{
    private readonly MainForm _shell;
    private readonly string sessionId = DateTime.Now.ToString("yyyyMMdd_HHmmss");

    private bool saveInProgress;
    private DateTime lastSavedAt = DateTime.MinValue;

    internal DateTime LastSavedAt => lastSavedAt;

    internal ProjectAutoSaveService(MainForm shell) => _shell = shell;

    internal string GetCurrentAutoSavePath()
    {
        if (!string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectPath))
        {
            return GetAutoSavePathForProject(_shell.ShellState.CurrentProjectPath);
        }

        string file = $"{_shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle())}_{sessionId}.pepro.autosave";
        return Path.Combine(ProjectStoragePaths.AutoSaveDirectory(), file);
    }

    internal string GetAutoSavePathForProject(string projectPath)
    {
        return ProjectStoragePaths.GetAutoSavePathForProject(
            projectPath,
            _shell.ShellOps.SafeFileName(_shell.ShellOps.ProjectTitle()));
    }

    internal void DeleteAutoSaveFile(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            if (File.Exists(path))
                File.Delete(path);

            string tmp = path + ".tmp";
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Eliminar autoguardado temporal", showUser: false);
        }
    }

    internal void Save(bool force, bool hasUnsavedChanges)
    {
        if (saveInProgress)
            return;

        if (!force && !hasUnsavedChanges)
            return;

        if (force && !hasUnsavedChanges)
            return;

        if (!_shell.ShellOps.HasUsefulProjectContent())
            return;

        try
        {
            saveInProgress = true;
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string path = GetCurrentAutoSavePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ProjectStoragePaths.AutoSaveDirectory());

            var json = JsonSerializer.Serialize(_shell.ShellOps.CreateProjectSnapshot(), _shell.ShellOps.ProjectJsonOptions());
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            File.Copy(tmp, path, overwrite: true);
            File.Delete(tmp);

            lastSavedAt = DateTime.Now;
            _shell.ShellPresentation.UpdateAutoSaveStatusBar();
            _shell.ShellPresentation.UpdateModernStatusBar("Autoguardado", Path.GetFileName(path), AppTheme.Green);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Autoguardado temporal", showUser: false);
            _shell.ShellPresentation.UpdateModernStatusBar("Autoguardado fallido", OperationFailureMessages.ToUserMessage(ex), AppTheme.Red);
        }
        finally
        {
            saveInProgress = false;
        }
    }

    internal void OfferRestoreLatestOnStartup(Action<string> onRestore)
    {
        try
        {
            string dir = ProjectStoragePaths.AutoSaveDirectory();
            if (!Directory.Exists(dir))
                return;

            var latest = Directory.GetFiles(dir, "*.pepro.autosave")
                .Select(path => new FileInfo(path))
                .Where(file => file.Exists && file.Length > 0)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latest == null)
                return;

            if (latest.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-30))
                return;

            var resp = MessageBox.Show(
                $"Se encontró un autoguardado no recuperado:\n\n{latest.Name}\nFecha: {latest.LastWriteTime:dd/MM/yyyy HH:mm}\n\n¿Quieres recuperar este trabajo?",
                "Recuperar autoguardado",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (resp == DialogResult.Yes)
            {
                onRestore(latest.FullName);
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

    internal bool OfferRestoreForProject(string projectPath)
    {
        try
        {
            string autosavePath = GetAutoSavePathForProject(projectPath);
            if (!File.Exists(autosavePath))
                return false;

            var projectFile = new FileInfo(projectPath);
            var autosaveFile = new FileInfo(autosavePath);
            if (!autosaveFile.Exists || autosaveFile.Length == 0)
                return false;

            if (projectFile.Exists && autosaveFile.LastWriteTimeUtc <= projectFile.LastWriteTimeUtc)
                return false;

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

            LoadFromAutoSave(autosavePath, keepProjectPath: projectPath);
            return true;
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Recuperar autoguardado del proyecto", showUser: true);
            return false;
        }
    }

    internal void LoadFromAutoSave(string autosavePath, string? keepProjectPath)
    {
        string json = File.ReadAllText(autosavePath, Encoding.UTF8);
        var data = JsonSerializer.Deserialize<ProjectFileData>(json, _shell.ShellOps.ProjectJsonOptions());
        if (data == null)
            throw new InvalidOperationException("El archivo de autoguardado no contiene un proyecto válido.");

        _shell.ShellOps.ApplyProjectSnapshot(data);
        _shell.ShellState.CurrentProjectPath = keepProjectPath ?? "";
    }
}

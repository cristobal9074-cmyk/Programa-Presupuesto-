using System;
using System.IO;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

internal sealed class ProjectLifecycleCoordinator
{
    private readonly IProjectLifecycleShell _shell;
    private readonly ProjectLifecycleService _lifecycle;
    private readonly ProjectFileDialogService _dialogs;
    private readonly ProjectOpenService _open;
    private readonly ProjectSaveService _save;

    internal ProjectLifecycleCoordinator(IProjectLifecycleShell shell, ProjectLifecycleService lifecycle)
    {
        _shell = shell;
        _lifecycle = lifecycle;
        _dialogs = new ProjectFileDialogService(shell.ShellForm);
        _open = new ProjectOpenService(shell);
        _save = new ProjectSaveService(shell);
    }

    internal ProjectFileDialogService Dialogs => _dialogs;
    internal ProjectOpenService Open => _open;

    internal async Task LoadProjectWithDialog()
    {
        try
        {
            string? path = _dialogs.PromptOpenProjectPath();
            if (path == null)
                return;

            var result = await _open.OpenAsync(path, new ProjectOpenRequest
            {
                KeepProjectPath = ProjectStoragePaths.IsSqliteProjectFile(path) ? "" : null,
                MarkDirtyAfterSqliteLoad = true,
                HubNavigation = false
            });

            _shell.ShellLayout.Status.Text = result.StatusMessage;
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Cargar proyecto", showUser: true);
        }
    }

    internal async Task SaveProjectWithDialog(bool saveAs)
    {
        try
        {
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string previousAutoSavePath = _shell.ShellPersistence.GetCurrentAutoSavePath();
            string path = _shell.ShellState.CurrentProjectPath;
            bool needDialog = saveAs || string.IsNullOrWhiteSpace(path) || !File.Exists(path);

            if (needDialog)
            {
                string? selectedPath = _dialogs.PromptSaveProjectPath(_lifecycle.SafeFileName(_lifecycle.ProjectTitle()) + ".db");
                if (selectedPath == null)
                    return;

                path = selectedPath;
            }

            var snapshot = _lifecycle.CreateProjectSnapshot();
            await _save.SaveToPathAsync(path, snapshot, previousAutoSavePath);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Guardar proyecto", showUser: true);
        }
    }

    internal async Task ExportToJsonAsync()
    {
        try
        {
            string? path = _dialogs.PromptExportJsonPath(_lifecycle.SafeFileName(_lifecycle.ProjectTitle()) + ".pepro");
            if (path == null)
                return;

            var snapshot = _lifecycle.CreateProjectSnapshot();
            using (_shell.ShellOps.BeginBusyOperation("Exportando proyecto a JSON..."))
            {
                await _shell.ShellState.Shell.Project.Repository.SaveProjectFileAsync(
                    path,
                    snapshot,
                    _lifecycle.ProjectJsonOptions());
            }

            _shell.ShellLayout.Status.Text = $"Exportado: {Path.GetFileName(path)}";
            _shell.ShellPresentation.ShowToast("Proyecto exportado", Path.GetFileName(path), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Exportar proyecto", showUser: true);
        }
    }
}

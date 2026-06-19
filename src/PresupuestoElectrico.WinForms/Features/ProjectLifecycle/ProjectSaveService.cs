using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectSaveService
{
    private readonly MainForm _shell;

    internal ProjectSaveService(MainForm shell) => _shell = shell;

    internal async Task<bool> SaveToPathAsync(string path, ProjectFileData snapshot, string previousAutoSavePath)
    {
        var technicalIssues = new TechnicalRuleValidationService().Validate(snapshot).Take(12).ToList();
        if (technicalIssues.Count > 0)
        {
            string preview = string.Join(Environment.NewLine, technicalIssues.Select(x => $"• {x.Severity}: {x.Message}"));
            var response = MessageBox.Show(
                $"La validación técnica detectó {technicalIssues.Count} observación(es):{Environment.NewLine}{Environment.NewLine}{preview}{Environment.NewLine}{Environment.NewLine}¿Quieres guardar de todos modos?",
                "Validación técnica",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (response != DialogResult.Yes)
            {
                _shell.ShellLayout.Status.Text = "Guardado cancelado por validación técnica.";
                return false;
            }
        }

        BudgetValidationResult validation;
        using (_shell.ShellOps.BeginBusyOperation("Validando presupuesto antes de guardar..."))
        {
            validation = await _shell.ShellOps.RunBackgroundAsync(
                "Validar proyecto antes de guardar",
                () => _shell.ShellState.Shell.Project.Validation.ValidateProject(snapshot));
        }

        if (validation.HasErrors)
        {
            string preview = string.Join("\n", validation.Issues
                .Where(x => x.Severity == BudgetValidationSeverity.Error)
                .Take(8)
                .Select(x => $"• {x.Code}: {x.Message}"));

            var response = MessageBox.Show(
                $"El auditor de presupuesto detectó {validation.Summary}.\n\n{preview}\n\n¿Quieres guardar de todos modos?",
                "Validación de presupuesto",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (response != DialogResult.Yes)
            {
                _shell.ShellLayout.Status.Text = $"Guardado cancelado · Validación: {validation.Summary}";
                return false;
            }
        }

        _shell.ShellState.CurrentProjectPath = path;
        _shell.ShellOps.AddRecentFile(path);
        _shell.ShellOps.SaveUserPreferences();
        _shell.ShellPersistence.MarkProjectSaved();
        _shell.ShellPersistence.DeleteAutoSaveFile(previousAutoSavePath);
        _shell.ShellPersistence.DeleteAutoSaveFile(_shell.ShellPersistence.GetCurrentAutoSavePath());
        _shell.ShellPersistence.QueueAllSQLiteScopes();
        await _shell.ShellPersistence.PersistProjectToSQLiteAsync("guardado manual", force: true, snapshotOverride: snapshot);

        _shell.ShellPresentation.RefreshChrome();
        _shell.ShellLayout.Status.Text = $"Proyecto guardado: {Path.GetFileName(path)}";
        ErrorReporter.Info("Guardar proyecto", $"Proyecto guardado correctamente: {Path.GetFileName(path)}");
        _shell.ShellPresentation.ShowToast("Proyecto guardado", Path.GetFileName(path), ToastKind.Success);
        return true;
    }
}

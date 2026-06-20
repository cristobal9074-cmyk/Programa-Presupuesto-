using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectLifecycleService projectLifecycle = null!;
    private ProjectLifecycleCoordinator projectCoordinator = null!;

    private void InitializeProjectLifecycle()
    {
        projectLifecycle = new ProjectLifecycleService(this);
        projectCoordinator = new ProjectLifecycleCoordinator(this, projectLifecycle);
    }

    private string UserDisplayName() => projectLifecycle.UserDisplayName();
    private string UserRole() => projectLifecycle.UserRole();
    private string ProjectTitle() => projectLifecycle.ProjectTitle();
    private void RefreshChrome() => projectLifecycle.RefreshChrome();
    private void NavigateAfterProjectLoad() => projectLifecycle.NavigateAfterProjectLoad();
    private ProjectFileData CreateProjectSnapshot() => projectLifecycle.CreateProjectSnapshot();
    private void ApplyProjectSnapshot(ProjectFileData data) => projectLifecycle.ApplyProjectSnapshot(data);
    private JsonSerializerOptions ProjectJsonOptions() => projectLifecycle.ProjectJsonOptions();
    private async void SaveProjectWithDialog(bool saveAs)
    {
        try { await projectCoordinator.SaveProjectWithDialog(saveAs); }
        catch (Exception ex) { ReportHandledException(ex, "GuardarProyecto", showUser: true); }
    }

    private async Task ExportToJsonAsync() => await projectCoordinator.ExportToJsonAsync();

    private async void LoadProjectWithDialog()
    {
        try { await projectCoordinator.LoadProjectWithDialog(); }
        catch (Exception ex) { ReportHandledException(ex, "AbrirProyecto", showUser: true); }
    }
    private string SafeFileName(string text) => projectLifecycle.SafeFileName(text);
    private void EditProjectSettings() => projectLifecycle.EditProjectSettings();
    private void UpdateAutoSaveStatusBar() => projectLifecycle.UpdateAutoSaveStatusBar();
    private string NormalizeBudgetStatus(string status) => projectLifecycle.NormalizeBudgetStatus(status);
    private string RemoveAccents(string text) => projectLifecycle.RemoveAccents(text);
    private void SetBudgetWorkflowStatus(string status, bool markDirty) => projectLifecycle.SetBudgetWorkflowStatus(status, markDirty);
    private void SetBudgetWorkflowStatus(string status, bool markDirty, bool addHistory, string note)
        => projectLifecycle.SetBudgetWorkflowStatus(status, markDirty, addHistory, note);
    private void UpdateBudgetStatusBar() => projectLifecycle.UpdateBudgetStatusBar();
    private void UpdateNavBarData() => projectLifecycle.UpdateNavBarData();
    private void RecalculateBudgetNow() => projectLifecycle.RecalculateBudgetNow();
    private void ShowBudgetStatusMenu(Control anchor) => projectLifecycle.ShowBudgetStatusMenu(anchor);
}

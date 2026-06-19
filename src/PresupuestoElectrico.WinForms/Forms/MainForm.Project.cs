using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectLifecycleService projectLifecycle = null!;

    private void InitializeProjectLifecycle() => projectLifecycle = new ProjectLifecycleService(this);

    private string UserDisplayName() => projectLifecycle.UserDisplayName();
    private string UserRole() => projectLifecycle.UserRole();
    private string ProjectTitle() => projectLifecycle.ProjectTitle();
    private void RefreshChrome() => projectLifecycle.RefreshChrome();
    private void NavigateAfterProjectLoad() => projectLifecycle.NavigateAfterProjectLoad();
    private ProjectFileData CreateProjectSnapshot() => projectLifecycle.CreateProjectSnapshot();
    private void ApplyProjectSnapshot(ProjectFileData data) => projectLifecycle.ApplyProjectSnapshot(data);
    private JsonSerializerOptions ProjectJsonOptions() => projectLifecycle.ProjectJsonOptions();
    private void SaveProjectWithDialog(bool saveAs) => projectLifecycle.SaveProjectWithDialog(saveAs);
    private async Task ExportToJsonAsync() => await projectLifecycle.ExportToJsonAsync();
    private void LoadProjectWithDialog() => projectLifecycle.LoadProjectWithDialog();
    private string SafeFileName(string text) => projectLifecycle.SafeFileName(text);
    private void EditProjectSettings() => projectLifecycle.EditProjectSettings();
    private void UpdateAutoSaveStatusBar() => projectLifecycle.UpdateAutoSaveStatusBar();
    private string NormalizeBudgetStatus(string status) => projectLifecycle.NormalizeBudgetStatus(status);
    private string RemoveAccents(string text) => projectLifecycle.RemoveAccents(text);
    private void SetBudgetWorkflowStatus(string status, bool markDirty) => projectLifecycle.SetBudgetWorkflowStatus(status, markDirty);
    private void SetBudgetWorkflowStatus(string status, bool markDirty, bool addHistory, string note)
        => projectLifecycle.SetBudgetWorkflowStatus(status, markDirty, addHistory, note);
    private void UpdateBudgetStatusBar() => projectLifecycle.UpdateBudgetStatusBar();
    private void HandleNavBarKpiEdit(object? sender, AppNavKpiEditArgs args) => projectLifecycle.HandleNavBarKpiEdit(sender, args);
    private void UpdateNavBarData() => projectLifecycle.UpdateNavBarData();
    private void RecalculateBudgetNow() => projectLifecycle.RecalculateBudgetNow();
    private void ShowBudgetStatusMenu(Control anchor) => projectLifecycle.ShowBudgetStatusMenu(anchor);
}

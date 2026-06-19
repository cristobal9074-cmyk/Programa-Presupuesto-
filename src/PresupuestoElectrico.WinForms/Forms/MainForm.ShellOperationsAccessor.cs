using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    internal ShellOperationsAccessor ShellOps { get; }

    internal sealed class ShellOperationsAccessor
    {
        private readonly MainForm _form;

        internal ShellOperationsAccessor(MainForm form) => _form = form;

        internal void SeedData() => _form.SeedData();
        internal void EditProjectSettings() => _form.EditProjectSettings();
        internal void RecalculateBudgetNow() => _form.RecalculateBudgetNow();
        internal void UndoLastAction() => _form.UndoLastAction();
        internal void RedoLastAction() => _form.RedoLastAction();
        internal void PushUndoPoint(string description) => _form.PushUndoPoint(description);
        internal void PushUndoPoint(string description, bool captureUiState, bool markDirty)
            => _form.PushUndoPoint(description, captureUiState, markDirty);
        internal void HandleNavBarKpiEdit(object? sender, AppNavKpiEditArgs args) => _form.HandleNavBarKpiEdit(sender, args);
        internal void ShowBudgetStatusMenu(Control anchor) => _form.ShowBudgetStatusMenu(anchor);
        internal void ChangeBudgetStatusWithDialog(string status) => _form.ChangeBudgetStatusWithDialog(status);
        internal void ShowBudgetStatusHistoryDialog() => _form.ShowBudgetStatusHistoryDialog();
        internal void EnsureBudgetStatusHistoryInitialized() => _form.EnsureBudgetStatusHistoryInitialized();
        internal void SetBudgetWorkflowStatus(string status, bool markDirty, bool addHistory, string note)
            => _form.SetBudgetWorkflowStatus(status, markDirty, addHistory, note);
        internal string UserDisplayName() => _form.UserDisplayName();
        internal string NormalizeBudgetStatus(string status) => _form.NormalizeBudgetStatus(status);
        internal string RemoveAccents(string text) => _form.RemoveAccents(text);

        internal ProjectFileData CreateProjectSnapshot() => _form.CreateProjectSnapshot();
        internal void ApplyProjectSnapshot(ProjectFileData data) => _form.ApplyProjectSnapshot(data);
        internal JsonSerializerOptions ProjectJsonOptions() => _form.ProjectJsonOptions();
        internal bool HasUsefulProjectContent() => _form.HasUsefulProjectContent();
        internal string ProjectTitle() => _form.ProjectTitle();
        internal string ProjectCurrencyLabel() => _form.ProjectCurrencyLabel();
        internal string SafeFileName(string text) => _form.SafeFileName(text);
        internal decimal ParseDecimal(string text) => _form.ParseDecimal(text);
        internal string NormalizeProjectCurrency(string? currency) => _form.NormalizeProjectCurrency(currency);
        internal void SaveUserPreferences() => UserPreferencesStore.Save(_form._prefs);
        internal void AddRecentFile(string path) => _form.AddRecentFile(path);
        internal IReadOnlyList<string> GetRecentFiles() => _form.GetRecentFiles();

        internal void InvalidateMaterialSearchIndex() => _form.InvalidateMaterialSearchIndex();
        internal void InvalidateBudgetCalculationCache(string reason) => _form.InvalidateBudgetCalculationCache(reason);
        internal void InvalidateFinalReviewCache(string reason) => _form.InvalidateFinalReviewCache(reason);
        internal FinalReviewSummary GetCachedFinalReviewSummary(bool forceRefresh = false)
            => _form.GetCachedFinalReviewSummary(forceRefresh);
        internal FinalReviewSummary BuildCurrentFinalReviewSummary(bool forceRefresh = false)
            => _form.finalReviewNavigation.BuildCurrentFinalReviewSummary(forceRefresh);

        internal (decimal Material, decimal ManoObra, decimal Total) GetProjectTotals() => _form.GetProjectTotals();
        internal CostBreakdown GetCachedBudgetCostBreakdown() => _form.GetCachedBudgetCostBreakdown();
        internal CostBreakdown GetFullCostBreakdown() => _form.GetFullCostBreakdown();
        internal BudgetVarianceSummary AnalyzeVariance() => _form.AnalyzeVariance();
        internal Color VarianceColor(decimal pct, decimal threshold) => MainForm.VarianceColor(pct, threshold);
        internal string FormatMoneyFromUf(decimal uf) => _form.FormatMoneyFromUf(uf);
        internal List<string> EvaluateProactiveAlerts() => _form.EvaluateProactiveAlerts();
        internal decimal CalculateTotalVentaUf()
        {
            try
            {
                var snapshot = _form.CreateProjectSnapshot();
                return _form.budgetPresenter.Calculate(snapshot).TotalVentaUf;
            }
            catch
            {
                return 0m;
            }
        }

        internal bool SyncingAutoApus => _form.apuAutoSync.SyncingAutoApus;
        internal void SyncAutoApusFromCubicacion() => _form.apuAutoSync.SyncAutoApusFromCubicacion();
        internal void RefreshApuPricesFromCatalog(bool notify) => _form.apuAutoSync.RefreshApuPricesFromCatalog(notify);
        internal bool WorkflowEquals(string a, string b) => _form.workflowUi.WorkflowEquals(a, b);
        internal string WorkflowDraft => MainForm.WorkflowDraft;
        internal string WorkflowReview => MainForm.WorkflowReview;
        internal string WorkflowApproved => MainForm.WorkflowApproved;

        internal void StartNewProjectWizardFromCenter() => _form.StartNewProjectWizardFromCenter();
        internal void ShowProjectSwitcherFlyout() => _form.ShowProjectSwitcherFlyout();
        internal Task LoadProjectWithProgressAsync() => _form.LoadProjectWithProgressAsync();
        internal void LoadProjectWithDialog() => _form.LoadProjectWithDialog();
        internal void SaveProjectWithDialog(bool saveAs) => _form.SaveProjectWithDialog(saveAs);
        internal void ApplyOnboardingProject(NewProjectWizardResult result) => _form.onboarding.ApplyOnboardingProject(result);
        internal void MarkOnboardingCompleted() => _form.onboarding.MarkOnboardingCompleted();

        internal void ImportItemizadoFromExcel() => _form.ImportItemizadoFromExcel();
        internal void RequestExportThroughFinalReview(string kind) => _form.finalReviewNavigation.RequestExportThroughFinalReview(kind);
        internal void ExportPdfWithDialog() => _form.ExportPdfWithDialog();
        internal void ExportExcelWithDialog() => _form.ExportExcelWithDialog();
        internal void ExportPresentationLetterDocxWithDialog() => _form.ExportPresentationLetterDocxWithDialog();
        internal void ExportCubicacionReportPdfWithDialog() => _form.ExportCubicacionReportPdfWithDialog();
        internal void ExportCubicacionReportExcelWithDialog() => _form.ExportCubicacionReportExcelWithDialog();
        internal void ExportProjectToBc3WithDialog() => _form.ExportProjectToBc3WithDialog();
        internal void ImportProjectFromBc3WithDialog() => _form.ImportProjectFromBc3WithDialog();
        internal void ApplyUserLetterheadTo(OfferPdfSettings settings) => _form.ApplyUserLetterheadTo(settings);

        internal IDisposable BeginBusyOperation(string message) => _form.BeginBusyOperation(message);
        internal Task<T> RunBackgroundAsync<T>(string context, Func<T> action, bool showProgressDialog = false)
            => _form.RunBackgroundAsync(context, action, showProgressDialog);
        internal Task RunBackgroundAsyncExport(string name, Func<object> action, bool showProgress)
            => _form.RunBackgroundAsync(name, action, showProgress);
        internal Task RunBackgroundAsyncAction(string name, Action action, bool showProgress)
            => _form.RunBackgroundAsync(name, action, showProgress);
    }
}

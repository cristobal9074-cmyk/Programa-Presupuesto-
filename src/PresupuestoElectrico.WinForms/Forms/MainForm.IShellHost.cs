using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm : IShellHost
{
    BudgetProjectSession IShellHost.ProjectSession => projectSession;
    AppServices IShellHost.Services => services;
    Panel IShellHost.Workspace => workspace;
    ProjectFileData IShellHost.ProjectData => projectSession.Data;
    string IShellHost.CurrentPageKey => currentPage;

    void IShellHost.Navigate(NavigationPage page) => Navigate(page);
    void IShellHost.ClearWorkspace() => ClearWorkspaceControls();
    void IShellHost.SetStatus(string text) => status.Text = text;
    void IShellHost.MarkProjectDirty(params string[] scopes) => MarkProjectDirty(scopes);
    void IShellHost.PushUndoPoint(string description) => PushUndoPoint(description);
    void IShellHost.RefreshChrome() => RefreshChrome();
    void IShellHost.ReportError(Exception ex, string context) => ReportHandledException(ex, context, showUser: false);
    CostBreakdown IShellHost.GetCostBreakdown() => GetCachedBudgetCostBreakdown();
    void IShellHost.ShowToast(string title, string message, global::PresupuestoElectrico.ToastKind kind, int durationMs)
        => ShowToast(title, message, (ToastKind)(int)kind, durationMs);
}

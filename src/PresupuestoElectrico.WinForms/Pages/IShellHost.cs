using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public enum ToastKind { Info, Success, Warning, Error }

/// <summary>
/// Contrato mínimo que las páginas necesitan del shell para operar sin acoplarse a MainForm.
/// Implementado explícitamente por MainForm en Forms/MainForm.IShellHost.cs.
/// </summary>
public interface IShellHost
{
    BudgetProjectSession ProjectSession { get; }
    AppServices Services { get; }
    Panel Workspace { get; }
    ProjectFileData ProjectData { get; }
    string CurrentPageKey { get; }

    void Navigate(NavigationPage page);
    void ClearWorkspace();
    void SetStatus(string text);
    void MarkProjectDirty(params string[] scopes);
    void PushUndoPoint(string description);
    void RefreshChrome();
    void ReportError(Exception ex, string context);
    CostBreakdown GetCostBreakdown();
    void ShowToast(string title, string message, ToastKind kind, int durationMs = 4200);
}

using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private ProjectHistoryService projectHistory = null!;

    private void InitializeProjectHistory() => projectHistory = new ProjectHistoryService(this);

    private void PushUndoPoint(string reason, bool captureUiState = true, bool markDirty = true)
        => projectHistory.PushUndoPoint(reason, captureUiState, markDirty);

    private void UndoLastAction() => projectHistory.UndoLastAction();

    private void RedoLastAction() => projectHistory.RedoLastAction();

    private void RebuildCurrentPageAfterHistory() => projectHistory.RebuildCurrentPageAfterHistory();

    private void MainForm_KeyDown(object? sender, KeyEventArgs e) => projectHistory.HandleKeyDown(sender, e);
}

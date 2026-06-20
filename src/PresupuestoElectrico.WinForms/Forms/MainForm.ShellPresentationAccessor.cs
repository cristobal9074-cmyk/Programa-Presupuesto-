using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    internal ShellPresentationAccessor ShellPresentation { get; }

    internal sealed class ShellPresentationAccessor
    {
        private readonly MainForm _form;

        internal ShellPresentationAccessor(MainForm form) => _form = form;

        internal void RefreshChrome() => _form.RefreshChrome();
        internal void ApplyThemeFromPreferences() => _form.ApplyThemeFromPreferences();
        internal void ApplySidebarCompactMode() => _form.ApplySidebarCompactMode();
        internal void ToggleSidebarCompactMode() => _form.ToggleSidebarCompactMode();
        internal void ApplyReadableTextLayout() => _form.ApplyReadableTextLayout();
        internal void ApplyReadableTextLayoutTo(Control form) => MainForm.ApplyReadableTextLayoutTo(form);
        internal void ApplyCurrentVisualTheme(Control root) => _form.ApplyCurrentVisualTheme(root);
        internal void ApplyCubicacionReadableLayout() => _form.ApplyCubicacionReadableLayout();
        internal bool IsHardcodedLight(Color color) => MainForm.IsHardcodedLight(color);
        internal void ShowCorporateThemeDialog() => _form.ShowCorporateThemeDialog();
        internal void ShowReportDesignerDialog() => _form.ShowReportDesignerDialog();
        internal void ShowPreferences() => _form.Navigate(NavigationPage.Preferencias);
        internal void ZoomIn() => _form.ZoomIn();
        internal void ZoomOut() => _form.ZoomOut();
        internal void ZoomReset() => _form.ZoomReset();
        internal void ShowNotificationsFlyout() => _form.ShowNotificationsFlyout();
        internal void InstallConnectivityStatusUpdates() => _form.InstallConnectivityStatusUpdates();
        internal void ShowAlertsPanel() => _form.ShowAlertsPanel();
        internal void CloseAllToasts() => _form.CloseAllToasts();
        internal void SafeBeginInvoke(Action action, Control? owner = null) => _form.SafeBeginInvoke(action, owner);

        internal Control CleanCard(string title, string subtitle) => _form.CleanCard(title, subtitle);
        internal void DrawCleanCard(Control control, Graphics graphics) => _form.DrawCleanCard(control, graphics);
        internal void DrawCard(Control control, Graphics graphics) => _form.DrawCard(control, graphics);
        internal void DrawBorder(Control control, Graphics graphics) => _form.DrawBorder(control, graphics);
        internal Button ActionButton(string text, Color back, Color fore, int width)
            => _form.ActionButton(text, back, fore, width);
        internal ModernActionButton ActionButtonWithIcon(string text, string iconGlyph, Color back, Color fore, int width)
            => _form.ActionButtonWithIcon(text, iconGlyph, back, fore, width);
        internal DataGridView MakeGrid() => _form.MakeGrid();
        internal void UpdateGridEmptyState(DataGridView grid, string key, string title, string message, string ctaText, Action? ctaAction, bool forceVisible)
            => _form.UpdateGridEmptyState(grid, key, title, message, ctaText, ctaAction, forceVisible);

        internal void UpdateModernStatusBar(string state, string detail, Color? dotColor = null)
            => _form.UpdateModernStatusBar(state, detail, dotColor);
        internal void UpdateBudgetStatusBar() => _form.UpdateBudgetStatusBar();
        internal void UpdateAlertIndicators() => _form.UpdateAlertIndicators();
        internal void UpdateAutoSaveStatusBar() => _form.UpdateAutoSaveStatusBar();
        internal void UpdateNavBarData() => _form.UpdateNavBarData();
        internal void ShowToast(string title, string message, ToastKind kind, int visibleMilliseconds = 4200)
            => _form.ShowToast(title, message, kind, visibleMilliseconds);
        internal void ReportHandledException(Exception ex, string context, bool showUser)
            => _form.ReportHandledException(ex, context, showUser);

        internal bool Confirm(string title, string message, bool isWarning = false)
            => MessageBox.Show(_form, message, title, MessageBoxButtons.YesNo,
                isWarning ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;

        internal DialogResult ConfirmYesNoCancel(string title, string message)
            => MessageBox.Show(_form, message, title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        internal void Alert(string title, string message, bool isError = false)
            => MessageBox.Show(_form, message, title, MessageBoxButtons.OK,
                isError ? MessageBoxIcon.Error : MessageBoxIcon.Warning);
    }
}

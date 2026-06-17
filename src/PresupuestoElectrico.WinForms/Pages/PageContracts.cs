namespace PresupuestoElectrico.WinForms.Pages
{
    public interface IAppPageRenderer
    {
        void Render(Control container);
    }

    public interface IShellHost
    {
        Control Workspace { get; }
        BudgetProjectSession ProjectSession { get; }
        AppServices Services { get; }
        void ShowToast(string title, string message, ToastKind kind, int durationMs = 3000);
        void Navigate(NavigationPage page);
        void ShowAlertsConfig();
        void SaveSettings();
        void MarkProjectDirty();
        void PushUndoPoint(string description, bool captureUiState = true);
        void ReportHandledException(Exception ex, string context);
    }

    public enum NavigationPage
    {
        Inicio,
        Dashboard,
        Proyecto,
        Itemizado,
        Cubicacion,
        Exportar,
        Monedas
    }

    public enum ToastKind
    {
        Success,
        Info,
        Warning,
        Error
    }
}
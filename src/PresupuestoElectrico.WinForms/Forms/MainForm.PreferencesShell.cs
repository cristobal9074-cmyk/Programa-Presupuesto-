using System.Drawing;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm : IPreferencesShell
{
    FormWindowState IPreferencesShell.WindowState
    {
        get => WindowState;
        set => WindowState = value;
    }

    Rectangle IPreferencesShell.Bounds
    {
        get => Bounds;
        set => Bounds = value;
    }

    void IPreferencesShell.ApplyCustomMaximizedBounds() => ShellLayout.ApplyCustomMaximizedBounds();

    float IPreferencesShell.FontSize
    {
        get => Font.Size;
        set => Font = AppTheme.Fonts.CachedSegoe(value);
    }

    string IPreferencesShell.CurrentPage => ShellState.CurrentPage;
    string IPreferencesShell.CurrentProjectPath => ShellState.CurrentProjectPath;

    int IPreferencesShell.MaterialGridPageSize
    {
        get => ShellState.MaterialGridPageSize;
        set => ShellState.MaterialGridPageSize = value;
    }

    int IPreferencesShell.CubicacionGridPageSize
    {
        set => ShellState.CubicacionGridPageSize = value;
    }

    bool IPreferencesShell.SidebarCompactMode
    {
        get => ShellState.SidebarCompactMode;
        set => ShellState.SidebarCompactMode = value;
    }

    void IPreferencesShell.ApplyThemeFromPreferences() => ShellPresentation.ApplyThemeFromPreferences();
    void IPreferencesShell.RefreshChrome() => ShellPresentation.RefreshChrome();
    void IPreferencesShell.SetStatus(string text) => ShellLayout.Status.Text = text;
}

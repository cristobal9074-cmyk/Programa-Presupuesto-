using System.Collections.Generic;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private UserPreferencesController userPreferences = null!;

    internal UserPreferences _prefs => userPreferences.Current;
    UserPreferences IProjectLifecycleShell.Preferences => _prefs;

    private void InitializeUserPreferences() => userPreferences = new UserPreferencesController(this);

    internal void LoadAndApplyPreferences() => userPreferences.LoadAndApplyPreferences();
    internal void ApplyLastPage() => userPreferences.ApplyLastPage();
    internal void CaptureAndSavePreferences() => userPreferences.CaptureAndSavePreferences();
    internal void ApplyGridPreferences(string gridName, DataGridView grid) => userPreferences.ApplyGridPreferences(gridName, grid);
    internal void ZoomIn() => userPreferences.ZoomIn();
    internal void ZoomOut() => userPreferences.ZoomOut();
    internal void ZoomReset() => userPreferences.ZoomReset();
    internal IReadOnlyList<string> GetRecentFiles() => userPreferences.GetRecentFiles();
    internal void ShowPreferencesDialog() => Navigate(NavigationPage.Preferencias);
    internal void ShowPreferences() => Navigate(NavigationPage.Preferencias);
    internal void ShowLetterheadDialog() => Navigate(NavigationPage.Preferencias);
    internal void AddRecentFile(string path) => userPreferences.AddRecentFile(path);
    private void ApplyUserLetterheadTo(OfferPdfSettings settings) => userPreferences.ApplyUserLetterheadTo(settings);
    private string LetterheadCompanyName() => userPreferences.LetterheadCompanyName();
    private string LetterheadContactLine() => userPreferences.LetterheadContactLine();
}

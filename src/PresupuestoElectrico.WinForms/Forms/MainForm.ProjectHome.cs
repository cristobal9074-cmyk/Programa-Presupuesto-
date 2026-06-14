using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    /// <summary>
    /// Hist.: el producto ya no tiene pantalla de bienvenida separada. La app siempre vive
    /// dentro del shell profesional y el Dashboard es la homepage activa.
    /// Este método queda como compatibilidad para loaders/historial que antes
    /// necesitaban saltar desde la pantalla de inicio al workspace.
    /// </summary>
    private void EnsureProjectWorkspaceShell()
    {
        if (main == null || main.IsDisposed || workspace == null || workspace.IsDisposed || sidebar == null || sidebar.IsDisposed)
            BuildShell();
    }

    private void BindClickRecursive(Control root, EventHandler handler)
    {
        root.Click += handler;
        foreach (Control child in root.Controls)
            BindClickRecursive(child, handler);
    }

    /// <summary>
    /// Hist.: si existe un último proyecto real, se carga silenciosamente al abrir
    /// para que el Dashboard muestre KPIs reales y no una bienvenida estática.
    /// </summary>
    private async Task TryLoadLastProjectForDashboardAsync()
    {
        try
        {
            if (HasUsefulProjectContent()) return;

            string path = _prefs.LastProjectPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

            using (BeginBusyOperation("Cargando último proyecto para el dashboard..."))
            {
                bool isSQLite = path.EndsWith(".db", StringComparison.OrdinalIgnoreCase);
                ProjectFileData data = isSQLite
                    ? await Task.Run(() => LoadSQLiteSnapshotWithBackupFallback(path))
                    : await services.ProjectRepository.LoadProjectFileAsync(path, ProjectJsonOptions());

                ApplyProjectSnapshot(data);
                AddRecentFile(path);

                if (isSQLite)
                {
                    currentProjectPath = "";
                    currentSQLiteDatabasePath = path;
                    sqliteDirtyScopes.Clear();
                    try
                    {
                        lastSQLiteSaveAt = GetCachedSQLiteLastSavedAt(path);
                    }
                    catch
                    {
                        lastSQLiteSaveAt = File.GetLastWriteTime(path);
                    }
                    UpdateSQLiteStatusBar("cargado", path);
                }
                else
                {
                    currentProjectPath = path;
                }

                MarkProjectSaved();
                UserPreferencesStore.Save(_prefs);
            }

            navigationPresenter.NavigateTo("Dashboard");
            ClearWorkspaceControls();
            BuildCustomTitleBar();
            BuildPageHeader();
            BuildSidebar();
            ShowDashboard();
            status.Text = $"Dashboard del último proyecto abierto: {Path.GetFileName(path)}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Cargar último proyecto en dashboard", showUser: false);
        }
    }
}

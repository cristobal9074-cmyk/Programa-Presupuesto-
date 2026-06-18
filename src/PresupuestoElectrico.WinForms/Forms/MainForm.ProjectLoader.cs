using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Carga asíncrona de proyectos con splash de progreso.
/// Reemplaza las llamadas directas en LoadProjectWithDialog() y LoadProjectFromSQLite().
/// </summary>
public sealed partial class MainForm
{
    // ══════════════════════════════════════════════════════════════════════
    //  ENTRADA PÚBLICA — reemplaza LoadProjectWithDialog()
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Abre el diálogo de archivo y carga el proyecto seleccionado
    /// mostrando el splash de progreso.
    /// Llama a este método en lugar del antiguo LoadProjectWithDialog().
    /// </summary>
    private async Task LoadProjectWithProgressAsync()
    {
        string path;
        bool isSQLite;

        using (var dialog = new OpenFileDialog
        {
            Title      = "Cargar proyecto",
            Filter     = "Base de datos SQLite (*.db;*.pepro.db)|*.db;*.pepro.db" +
                         "|Proyecto JSON (*.pepro;*.json)|*.pepro;*.json" +
                         "|Todos los archivos (*.*)|*.*",
            Multiselect = false
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            path     = dialog.FileName;
            isSQLite = path.EndsWith(".db", StringComparison.OrdinalIgnoreCase);
        }

        string fileName = Path.GetFileName(path);

        using var splash = new LoadingForm(fileName);
        splash.Show(this);
        splash.BringToFront();

        try
        {
            if (isSQLite)
                await LoadSQLiteWithProgressAsync(path, keepProjectPath: "", splash);
            else
                await LoadJsonWithProgressAsync(path, splash);
        }
        catch (Exception ex)
        {
            splash.Close();
            ReportHandledException(ex, "Cargar proyecto", showUser: true);
            return;
        }

        // Tiempo mínimo visible para que no parpadee en archivos pequeños
        await Task.Delay(200);
        splash.Close();
    }


    // ══════════════════════════════════════════════════════════════════════
    //  CARGA DESDE JSON / .pepro
    // ══════════════════════════════════════════════════════════════════════

    private async Task LoadJsonWithProgressAsync(string path, LoadingForm splash)
    {
        var progress = MakeProgress(splash);

        // Paso 1 — leer archivo (IO puro en background)
        progress.Report((5f, "Leyendo archivo…"));
        string json = await Task.Run(() => File.ReadAllText(path, System.Text.Encoding.UTF8));

        // Paso 2 — deserializar JSON (puede ser lento en proyectos grandes)
        progress.Report((20f, "Deserializando proyecto…"));
        ProjectFileData data = await Task.Run(() =>
        {
            var opts = ProjectJsonOptions();
            return JsonSerializer.Deserialize<ProjectFileData>(json, opts)
                   ?? throw new InvalidOperationException("El archivo no contiene un proyecto válido.");
        });

        // Paso 3 — aplicar datos en colecciones (en UI thread)
        progress.Report((55f, $"Cargando {data.Materiales?.Count ?? 0} materiales…"));
        await Task.Delay(1); // cede control para que el splash se pinte
        ApplyProjectSnapshot(data);

        // Paso 4 — reconstruir UI
        progress.Report((75f, "Reconstruyendo interfaz…"));
        await Task.Delay(1);
        currentProjectPath = path;
        AddRecentFile(path);
        UserPreferencesStore.Save(_prefs);
        MarkProjectSaved();

        progress.Report((85f, "Verificando autoguardado…"));
        bool restoredAutoSave = OfferRestoreAutosaveForProject(path);
        bool restoredSQLite   = !restoredAutoSave && await OfferRestoreSQLiteForProjectAsync(path);

        progress.Report((92f, "Construyendo vistas…"));
        await Task.Delay(1);
        EnsureProjectWorkspaceShell();
        navigationPresenter.NavigateTo("Dashboard");
        ClearWorkspaceControls();
        UpdateCustomTitleBarState();
        BuildPageHeader();
        BuildSidebar();
        pageRenderers.RenderOrDefault(NavigationPage.Dashboard);

        progress.Report((97f, "Sincronizando base de datos…"));
        await Task.Delay(1);
        QueueAllSQLiteScopes();
        await PersistProjectToSQLiteAsync("proyecto cargado", force: true);
        SyncCurrentProjectToCrm();

        progress.Report((100f, "¡Listo!"));

        status.Text = restoredAutoSave
            ? $"Proyecto cargado con autoguardado recuperado: {Path.GetFileName(path)}"
            : restoredSQLite
                ? $"Proyecto cargado con SQLite recuperado: {Path.GetFileName(path)}"
                : $"Proyecto cargado: {Path.GetFileName(path)}";
    }


    // ══════════════════════════════════════════════════════════════════════
    //  CARGA DESDE SQLITE  (.pepro.db)
    // ══════════════════════════════════════════════════════════════════════

    private async Task LoadSQLiteWithProgressAsync(
        string databasePath, string? keepProjectPath, LoadingForm splash)
    {
        var progress = MakeProgress(splash);

        progress.Report((10f, "Conectando base de datos…"));
        ProjectFileData data = await Task.Run(
            () => LoadSQLiteSnapshotWithBackupFallback(databasePath));

        progress.Report((55f, $"Cargando {data.Materiales?.Count ?? 0} materiales…"));
        await Task.Delay(1);
        ApplyProjectSnapshot(data);

        progress.Report((70f, "Aplicando datos de cubicación…"));
        await Task.Delay(1);
        currentProjectPath       = keepProjectPath ?? "";
        currentSQLiteDatabasePath = databasePath;
        AddRecentFile(databasePath);
        UserPreferencesStore.Save(_prefs);

        try
        {
            lastSQLiteSaveAt = GetCachedSQLiteLastSavedAt(databasePath);
        }
        catch
        {
            lastSQLiteSaveAt = File.Exists(databasePath)
                ? File.GetLastWriteTime(databasePath)
                : DateTime.MinValue;
        }

        sqliteDirtyScopes.Clear();

        progress.Report((85f, "Construyendo vistas…"));
        await Task.Delay(1);
        MarkProjectDirty();
        EnsureProjectWorkspaceShell();
        navigationPresenter.NavigateTo("Dashboard");
        ClearWorkspaceControls();
        UpdateCustomTitleBarState();
        BuildPageHeader();
        BuildSidebar();
        pageRenderers.RenderOrDefault(NavigationPage.Dashboard);

        progress.Report((100f, "¡Listo!"));
        UpdateSQLiteStatusBar("recuperado", databasePath);
        status.Text = $"Proyecto SQLite cargado: {Path.GetFileName(databasePath)}";
    }


    // ══════════════════════════════════════════════════════════════════════
    //  AYUDAS INTERNAS
    // ══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Devuelve un IProgress que alimenta el splash desde cualquier thread.
    /// </summary>
    private static IProgress<(float Pct, string Step)> MakeProgress(LoadingForm splash)
    {
        return new Progress<(float Pct, string Step)>(t =>
        {
            if (!splash.IsDisposed)
                splash.Report(t.Pct, t.Step);
        });
    }
}

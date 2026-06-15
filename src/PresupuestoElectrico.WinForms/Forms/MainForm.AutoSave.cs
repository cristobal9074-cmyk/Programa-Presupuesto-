using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly System.Windows.Forms.Timer autoSaveTimer = new();
    private readonly System.Windows.Forms.Timer statusClockTimer = new();
    private readonly string autoSaveSessionId = DateTime.Now.ToString("yyyyMMdd_HHmmss");
    // Debounce SQLite: guarda 8 s después del último cambio si el timer no está corriendo ya.
    private const int AutoSaveIntervalMs = 8 * 1000;
    private bool autoSaveInProgress = false;
    private bool hasUnsavedChanges = false;
    private DateTime lastAutoSaveAt = DateTime.MinValue;

    private void InitializeAutoSave()
    {
        autoSaveTimer.Interval = AutoSaveIntervalMs;
        InitializeSQLitePersistence();

        // Refresca el "guardado hace Xs" cada 10 s sin esperar a que el usuario haga algo.
        statusClockTimer.Interval = 10_000;
        statusClockTimer.Tick += (_, _) => UpdateAutoSaveStatusBar();
        statusClockTimer.Start();

        FormClosing += (_, _) =>
        {
            autoSaveTimer.Stop();
            statusClockTimer.Stop();
        };
    }

    private void MarkProjectDirty()
    {
        InvalidateFinalReviewCache(ResolveSQLiteScopeFromCurrentPage());
        hasUnsavedChanges = true;
        projectSession.MarkDirty(ResolveSQLiteScopeFromCurrentPage());
        UpdateBudgetStatusBar();
        UpdateAlertIndicators();
        if (lblStatusDot != null && !lblStatusDot.IsDisposed)
            lblStatusDot.ForeColor = AppTheme.Orange;

        ScheduleSQLiteIncrementalSave();
    }

    private void MarkProjectDirty(params string[] scopes)
    {
        InvalidateFinalReviewCache(scopes == null || scopes.Length == 0 ? ResolveSQLiteScopeFromCurrentPage() : string.Join(", ", scopes));
        hasUnsavedChanges = true;
        projectSession.MarkDirty(scopes ?? Array.Empty<string>());
        UpdateBudgetStatusBar();
        UpdateAlertIndicators();
        if (lblStatusDot != null && !lblStatusDot.IsDisposed)
            lblStatusDot.ForeColor = AppTheme.Orange;

        if (scopes != null && scopes.Length > 0)
        {
            foreach (var scope in scopes)
                QueueSQLiteDirtyScope(scope);
        }
        else
        {
            QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());
        }

        StartSQLiteAutoSaveTimer();

        // Hist. APU automático: la cubicación regenera los APUs auto-gestionados y el
        // catálogo de materiales refresca los precios de los recursos vinculados.
        if (!syncingAutoApus && scopes != null)
        {
            if (scopes.Contains("cubicacion", StringComparer.OrdinalIgnoreCase))
                SyncAutoApusFromCubicacion();
            else if (scopes.Contains("materiales", StringComparer.OrdinalIgnoreCase))
                RefreshApuPricesFromCatalog(notify: false);
        }
    }

    private async Task ForceSaveFromStatusBarAsync()
    {
        try
        {
            if (lblStatusAutosave != null && !lblStatusAutosave.IsDisposed)
            {
                lblStatusAutosave.SetState(
                    "⟳ Guardando...",
                    AppTheme.InfoSoft,
                    AppTheme.Blue,
                    AppTheme.Navy,
                    animatePulse: true);
            }

            SaveCurrentUiStateSafe();
            if (!HasUsefulProjectContent())
            {
                UpdateAutoSaveStatusBar();
                ShowToast("Autoguardado", "No hay contenido útil para guardar todavía.", ToastKind.Info, 1600);
                return;
            }

            if (sqliteDirtyScopes.Count == 0 && hasUnsavedChanges)
                QueueSQLiteDirtyScope(ResolveSQLiteScopeFromCurrentPage());

            await PersistProjectToSQLiteAsync("guardado manual desde status bar", force: true);
            lastAutoSaveAt = DateTime.Now;
            MarkProjectSaved();
            UpdateAutoSaveStatusBar();
            ShowToast("Guardado", "Proyecto guardado desde la barra de estado.", ToastKind.Success, 1800);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Guardar desde indicador de autoguardado", showUser: true);
            UpdateAutoSaveStatusBar();
        }
    }

    private void MarkProjectSaved()
    {
        hasUnsavedChanges = false;
        projectSession.MarkSaved();
        UpdateBudgetStatusBar();
        UpdateAlertIndicators();
        if (lblStatusDot != null && !lblStatusDot.IsDisposed)
            lblStatusDot.ForeColor = AppTheme.Green;
    }

    private void AutoSaveProject(bool force)
    {
        if (autoSaveInProgress) return;
        if (!force && !hasUnsavedChanges) return;
        if (force && !hasUnsavedChanges) return;
        if (!HasUsefulProjectContent()) return;

        try
        {
            autoSaveInProgress = true;
            SaveCurrentUiStateSafe();

            string path = GetCurrentAutoSavePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? AutoSaveDirectory());

            var json = JsonSerializer.Serialize(CreateProjectSnapshot(), ProjectJsonOptions());
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json, Encoding.UTF8);
            File.Copy(tmp, path, overwrite: true);
            File.Delete(tmp);

            lastAutoSaveAt = DateTime.Now;
            UpdateAutoSaveStatusBar();
            UpdateModernStatusBar("Autoguardado", Path.GetFileName(path), AppTheme.Green);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Autoguardado temporal", showUser: false);
        }
        finally
        {
            autoSaveInProgress = false;
        }
    }

    private bool HasUsefulProjectContent()
    {
        return Itemizado.Count > 0
            || Materiales.Count > 0
            || Cubicacion.Count > 0
            || Plantillas.Count > 0
            || Apus.Count > 0
            || OrdenesCambio.Count > 0
            || GetCalculadoraSnapshot().Count > 0
            || !string.Equals(ProjectTitle(), "Proyecto sin nombre", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(currentClientName?.Trim(), "Cliente sin nombre", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(currentLocation?.Trim(), "Sin ubicación", StringComparison.OrdinalIgnoreCase)
            || valorUfClp > 0
            || metrosCuadrados > 0;
    }

    private string AutoSaveDirectory()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "PresupuestoElectricoPRO", "Autosave");
    }

    private string GetCurrentAutoSavePath()
    {
        if (!string.IsNullOrWhiteSpace(currentProjectPath))
            return GetAutoSavePathForProject(currentProjectPath);

        string file = $"{SafeFileName(ProjectTitle())}_{autoSaveSessionId}.pepro.autosave";
        return Path.Combine(AutoSaveDirectory(), file);
    }

    private string GetAutoSavePathForProject(string projectPath)
    {
        string dir = Path.GetDirectoryName(projectPath) ?? AutoSaveDirectory();
        string name = Path.GetFileNameWithoutExtension(projectPath);
        if (string.IsNullOrWhiteSpace(name)) name = SafeFileName(ProjectTitle());
        return Path.Combine(dir, name + ".pepro.autosave");
    }

    private void DeleteAutoSaveFile(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (File.Exists(path)) File.Delete(path);
            string tmp = path + ".tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Eliminar autoguardado temporal", showUser: false);
        }
    }

    private void OfferRestoreLatestAutosaveOnStartup()
    {
        try
        {
            string dir = AutoSaveDirectory();
            if (!Directory.Exists(dir)) return;

            var latest = Directory.GetFiles(dir, "*.pepro.autosave")
                .Select(path => new FileInfo(path))
                .Where(file => file.Exists && file.Length > 0)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .FirstOrDefault();

            if (latest == null) return;
            if (latest.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-30)) return;

            var resp = MessageBox.Show(
                $"Se encontró un autoguardado no recuperado:\n\n{latest.Name}\nFecha: {latest.LastWriteTime:dd/MM/yyyy HH:mm}\n\n¿Quieres recuperar este trabajo?",
                "Recuperar autoguardado",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (resp == DialogResult.Yes)
            {
                LoadProjectFromAutoSave(latest.FullName, keepProjectPath: "");
                navigationPresenter.NavigateTo("Dashboard");
                RebuildCurrentPageAfterHistory();
                MarkProjectDirty();
                status.Text = $"Autoguardado recuperado: {latest.Name}";
            }
            else
            {
                DeleteAutoSaveFile(latest.FullName);
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Buscar autoguardado al iniciar", showUser: false);
        }
    }

    private bool OfferRestoreAutosaveForProject(string projectPath)
    {
        try
        {
            string autosavePath = GetAutoSavePathForProject(projectPath);
            if (!File.Exists(autosavePath)) return false;

            var projectFile = new FileInfo(projectPath);
            var autosaveFile = new FileInfo(autosavePath);
            if (!autosaveFile.Exists || autosaveFile.Length == 0) return false;
            if (projectFile.Exists && autosaveFile.LastWriteTimeUtc <= projectFile.LastWriteTimeUtc) return false;

            var resp = MessageBox.Show(
                $"Este proyecto tiene un autoguardado más reciente:\n\n{autosaveFile.Name}\nFecha: {autosaveFile.LastWriteTime:dd/MM/yyyy HH:mm}\n\n¿Quieres recuperar la versión autoguardada?",
                "Recuperar autoguardado",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (resp != DialogResult.Yes)
            {
                DeleteAutoSaveFile(autosavePath);
                return false;
            }

            LoadProjectFromAutoSave(autosavePath, keepProjectPath: projectPath);
            MarkProjectDirty();
            return true;
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Recuperar autoguardado del proyecto", showUser: false);
            return false;
        }
    }

    private void LoadProjectFromAutoSave(string autosavePath, string? keepProjectPath)
    {
        string json = File.ReadAllText(autosavePath, Encoding.UTF8);
        var data = JsonSerializer.Deserialize<ProjectFileData>(json, ProjectJsonOptions());
        if (data == null)
            throw new InvalidOperationException("El archivo de autoguardado no contiene un proyecto válido.");

        ApplyProjectSnapshot(data);
        currentProjectPath = keepProjectPath ?? "";
    }
}

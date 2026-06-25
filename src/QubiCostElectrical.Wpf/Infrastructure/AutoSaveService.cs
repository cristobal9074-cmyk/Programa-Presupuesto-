using System.Diagnostics;
using System.IO;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Infrastructure.Diagnostics;

namespace QubiCostElectrical.Wpf.Infrastructure;

public sealed class AutoSaveService : IDisposable
{
    private readonly WpfAppHost host;
    private readonly IAppLogger? logger;
    private Timer? timer;
    private bool isSaving;
    private bool disposed;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    public AutoSaveService()
    {
        host = WpfAppHost.Current;
        logger = WpfAppHost.Logger;
    }

    public void Start()
    {
        if (disposed) return;
        Stop();
        timer = new Timer(async _ => await OnTimerAsync(), null, Interval, Interval);
    }

    public void Stop()
    {
        timer?.Change(Timeout.Infinite, Timeout.Infinite);
        timer?.Dispose();
        timer = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Stop();
    }

    public static string GetAutoSavePath(string projectPath)
    {
        if (!string.IsNullOrWhiteSpace(projectPath))
            return projectPath + ".autosave";

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QubiCostElectrical", "Autosave",
            Guid.NewGuid().ToString("N") + ProjectFileTypes.CurrentExtension + ProjectFileTypes.AutoSaveSuffix);
    }

    public static string GetAutoSaveRecoveryDir()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QubiCostElectrical", "Autosave");
    }

    private async Task OnTimerAsync()
    {
        if (disposed || isSaving) return;
        if (!host.Session.IsDirty) return;
        if (string.IsNullOrWhiteSpace(host.Session.CurrentProjectPath) &&
            !host.ProjectWorkspace.HasOpenProject)
            return;

        isSaving = true;
        try
        {
            var snapshot = host.Session.CreateSnapshot();
            var path = host.Session.CurrentProjectPath;

            var autoSavePath = GetAutoSavePath(path);
            var dir = Path.GetDirectoryName(autoSavePath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            var options = ProjectJsonSerializer.Options;
            var result = await SafeSaveService.SaveJsonFileAsync(autoSavePath, snapshot, options);

            if (result.IsSuccess)
            {
                Debug.WriteLine($"[AutoSave] Autoguardado completado: {autoSavePath}");
            }
            else
            {
                logger?.Warning("AutoSave", $"No se pudo autoguardar: {result.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            logger?.Error("AutoSave", "Error en autoguardado", ex);
        }
        finally
        {
            isSaving = false;
        }
    }

    public static DateTime? GetAutoSaveTimestamp(string projectPath)
    {
        var path = GetAutoSavePath(projectPath);
        if (!File.Exists(path)) return null;
        return File.GetLastWriteTimeUtc(path);
    }

    public static bool IsAutoSaveNewer(string projectPath)
    {
        var autoPath = GetAutoSavePath(projectPath);
        if (!File.Exists(autoPath)) return false;

        var projectFile = projectPath;
        if (!File.Exists(projectFile)) return false;

        return File.GetLastWriteTimeUtc(autoPath) > File.GetLastWriteTimeUtc(projectFile);
    }

    public static void DeleteAutoSave(string projectPath)
    {
        try
        {
            var path = GetAutoSavePath(projectPath);
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AutoSave] No se pudo eliminar autosave: {ex.Message}");
        }
    }
}

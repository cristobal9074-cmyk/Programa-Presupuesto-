using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace QubiCostElectrical.Wpf.Infrastructure;

public sealed record ProjectLockData
{
    public string MachineName { get; init; } = "";
    public int ProcessId { get; init; }
    public string InstanceId { get; init; } = "";
    public DateTime CreatedAtUtc { get; init; }
    public DateTime LastHeartbeatUtc { get; init; }
    public string NormalizedPath { get; init; } = "";
}

public enum LockCheckResult
{
    NotLocked,
    LockedBySameMachineAlive,
    LockedBySameMachineDead,
    LockedByOtherMachine
}

public sealed class ProjectLockService : IDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string instanceId = Guid.NewGuid().ToString("N");
    private Timer? heartbeatTimer;
    private string? currentLockPath;
    private bool disposed;

    public ProjectLockService()
    {
        heartbeatTimer = new Timer(_ => UpdateHeartbeat(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
    }

    public string? CurrentLockPath => currentLockPath;

    public LockCheckResult CheckLock(string projectPath)
    {
        var lockPath = GetLockPath(projectPath);
        if (!File.Exists(lockPath))
            return LockCheckResult.NotLocked;

        try
        {
            var json = File.ReadAllText(lockPath);
            var data = JsonSerializer.Deserialize<ProjectLockData>(json, JsonOpts);
            if (data == null)
                return LockCheckResult.NotLocked;

            if (data.MachineName == Environment.MachineName)
            {
                if (IsProcessAlive(data.ProcessId))
                    return LockCheckResult.LockedBySameMachineAlive;
                else
                    return LockCheckResult.LockedBySameMachineDead;
            }
            else
            {
                return LockCheckResult.LockedByOtherMachine;
            }
        }
        catch
        {
            return LockCheckResult.NotLocked;
        }
    }

    public bool TryAcquireLock(string projectPath)
    {
        ReleaseLock();

        var lockPath = GetLockPath(projectPath);
        try
        {
            var data = new ProjectLockData
            {
                MachineName = Environment.MachineName,
                ProcessId = Environment.ProcessId,
                InstanceId = instanceId,
                CreatedAtUtc = DateTime.UtcNow,
                LastHeartbeatUtc = DateTime.UtcNow,
                NormalizedPath = Path.GetFullPath(projectPath)
            };

            var json = JsonSerializer.Serialize(data, JsonOpts);
            var dir = Path.GetDirectoryName(lockPath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(lockPath, json);
            currentLockPath = lockPath;
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ProjectLock] No se pudo adquirir lock: {ex.Message}");
            return false;
        }
    }

    public void ReleaseLock()
    {
        if (currentLockPath == null) return;
        try
        {
            if (File.Exists(currentLockPath))
                File.Delete(currentLockPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ProjectLock] No se pudo liberar lock: {ex.Message}");
        }
        currentLockPath = null;
    }

    public void RemoveStaleLock(string projectPath)
    {
        var lockPath = GetLockPath(projectPath);
        try
        {
            if (File.Exists(lockPath))
                File.Delete(lockPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ProjectLock] No se pudo eliminar lock obsoleto: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        heartbeatTimer?.Dispose();
        heartbeatTimer = null;
        ReleaseLock();
    }

    private static string GetLockPath(string projectPath)
    {
        return projectPath + ".lock";
    }

    private void UpdateHeartbeat()
    {
        if (currentLockPath == null) return;
        try
        {
            if (!File.Exists(currentLockPath)) return;

            var json = File.ReadAllText(currentLockPath);
            var data = JsonSerializer.Deserialize<ProjectLockData>(json, JsonOpts);
            if (data == null) return;

            data = data with { LastHeartbeatUtc = DateTime.UtcNow };
            json = JsonSerializer.Serialize(data, JsonOpts);
            File.WriteAllText(currentLockPath, json);
        }
        catch
        {
        }
    }

    private static bool IsProcessAlive(int processId)
    {
        try
        {
            var proc = Process.GetProcessById(processId);
            return !proc.HasExited;
        }
        catch
        {
            return false;
        }
    }
}

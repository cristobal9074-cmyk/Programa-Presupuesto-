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

public enum ProjectLockState
{
    NotLocked,
    OwnLock,
    LocalMachineAlive,
    LocalMachineDead,
    RemoteRecent,
    HeartbeatExpired,
    Corrupt
}

public sealed record ProjectLockInspection(
    ProjectLockState State,
    ProjectLockData? Data,
    string LockPath,
    TimeSpan? Age,
    string Message)
{
    public bool IsWritableCandidate => State is ProjectLockState.NotLocked or ProjectLockState.OwnLock or ProjectLockState.LocalMachineDead or ProjectLockState.HeartbeatExpired;
    public bool IsBlocked => State is ProjectLockState.LocalMachineAlive or ProjectLockState.RemoteRecent or ProjectLockState.Corrupt;
}

public sealed class ProjectLockService : IDisposable
{
    private static readonly TimeSpan HeartbeatExpiry = TimeSpan.FromMinutes(5);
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
        return InspectLock(projectPath).State switch
        {
            ProjectLockState.NotLocked => LockCheckResult.NotLocked,
            ProjectLockState.OwnLock => LockCheckResult.LockedBySameMachineAlive,
            ProjectLockState.LocalMachineAlive => LockCheckResult.LockedBySameMachineAlive,
            ProjectLockState.LocalMachineDead => LockCheckResult.LockedBySameMachineDead,
            ProjectLockState.RemoteRecent => LockCheckResult.LockedByOtherMachine,
            ProjectLockState.HeartbeatExpired => LockCheckResult.LockedByOtherMachine,
            ProjectLockState.Corrupt => LockCheckResult.LockedByOtherMachine,
            _ => LockCheckResult.NotLocked
        };
    }

    public ProjectLockInspection InspectLock(string projectPath)
    {
        var lockPath = GetLockPath(projectPath);
        if (!File.Exists(lockPath))
            return new ProjectLockInspection(ProjectLockState.NotLocked, null, lockPath, null, "No existe lock");

        try
        {
            var json = File.ReadAllText(lockPath);
            var data = JsonSerializer.Deserialize<ProjectLockData>(json, JsonOpts);
            if (data == null)
                return new ProjectLockInspection(ProjectLockState.Corrupt, null, lockPath, null, "El archivo lock no contiene datos válidos");

            TimeSpan? age = data.LastHeartbeatUtc == default ? null : DateTime.UtcNow - data.LastHeartbeatUtc;
            bool sameMachine = string.Equals(data.MachineName, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
            bool sameInstance = string.Equals(data.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase);
            bool processAlive = IsProcessAlive(data.ProcessId);

            if (sameMachine)
            {
                if (sameInstance && processAlive)
                    return new ProjectLockInspection(ProjectLockState.OwnLock, data, lockPath, age, "Lock propio");

                if (processAlive)
                    return new ProjectLockInspection(ProjectLockState.LocalMachineAlive, data, lockPath, age, "Otro proceso local activo");

                return new ProjectLockInspection(ProjectLockState.LocalMachineDead, data, lockPath, age, "Proceso local inexistente");
            }

            if (age.HasValue && age.Value > HeartbeatExpiry)
                return new ProjectLockInspection(ProjectLockState.HeartbeatExpired, data, lockPath, age, "Heartbeat expirado");

            return new ProjectLockInspection(ProjectLockState.RemoteRecent, data, lockPath, age, "Lock remoto reciente");
        }
        catch
        {
            return new ProjectLockInspection(ProjectLockState.Corrupt, null, lockPath, null, "El archivo lock está corrupto o no pudo leerse");
        }
    }

    public bool TryAcquireLock(string projectPath)
    {
        var lockPath = GetLockPath(projectPath);
        var inspection = InspectLock(projectPath);

        if (inspection.State is ProjectLockState.Corrupt or ProjectLockState.LocalMachineAlive or ProjectLockState.RemoteRecent)
            return false;

        if (inspection.State == ProjectLockState.OwnLock)
        {
            currentLockPath = lockPath;
            UpdateHeartbeat();
            return true;
        }

        if (inspection.State is ProjectLockState.LocalMachineDead or ProjectLockState.HeartbeatExpired)
        {
            try
            {
                if (File.Exists(lockPath))
                    File.Delete(lockPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ProjectLock] No se pudo retirar lock obsoleto: {ex.Message}");
                return false;
            }
        }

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
        if (currentLockPath == null)
            return;

        try
        {
            if (File.Exists(currentLockPath))
            {
                var json = File.ReadAllText(currentLockPath);
                var data = JsonSerializer.Deserialize<ProjectLockData>(json, JsonOpts);
                if (data != null && string.Equals(data.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase))
                    File.Delete(currentLockPath);
            }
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
            if (!File.Exists(lockPath))
                return;

            var json = File.ReadAllText(lockPath);
            var data = JsonSerializer.Deserialize<ProjectLockData>(json, JsonOpts);
            if (data == null)
                return;

            if (string.Equals(data.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase))
                return;

            File.Delete(lockPath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ProjectLock] No se pudo eliminar lock obsoleto: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        heartbeatTimer?.Dispose();
        heartbeatTimer = null;
        ReleaseLock();
    }

    private static string GetLockPath(string projectPath) => projectPath + ".lock";

    private void UpdateHeartbeat()
    {
        if (currentLockPath == null)
            return;

        try
        {
            if (!File.Exists(currentLockPath))
                return;

            var json = File.ReadAllText(currentLockPath);
            var data = JsonSerializer.Deserialize<ProjectLockData>(json, JsonOpts);
            if (data == null || !string.Equals(data.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase))
                return;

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

using System;
using System.IO;
using QubiCostElectrical.Wpf.Infrastructure;
using Xunit;

namespace PresupuestoElectrico.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class ProjectLockServiceTests
{
    public ProjectLockServiceTests()
    {
        QubiCostElectrical.Wpf.Infrastructure.WpfAppHost.Initialize();
    }

    [Fact]
    public void TryAcquireLock_CreatesLockFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.Delete(path);
            using var svc = new ProjectLockService();
            var acquired = svc.TryAcquireLock(path);
            Assert.True(acquired);
            Assert.True(File.Exists(path + ".lock"));
        }
        finally
        {
            if (File.Exists(path + ".lock")) File.Delete(path + ".lock");
        }
    }

    [Fact]
    public void CheckLock_ReturnsNotLocked_WhenNoLockFile()
    {
        var path = @"C:\__nonexistent__\test.pepro";
        using var svc = new ProjectLockService();
        var result = svc.CheckLock(path);
        Assert.Equal(LockCheckResult.NotLocked, result);
    }

    [Fact]
    public void CheckLock_ReturnsLockedBySameMachineAlive()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.Delete(path);
            using var svc = new ProjectLockService();
            svc.TryAcquireLock(path);
            var result = svc.CheckLock(path);
            Assert.Equal(LockCheckResult.LockedBySameMachineAlive, result);
        }
        finally
        {
            if (File.Exists(path + ".lock")) File.Delete(path + ".lock");
        }
    }

    [Fact]
    public void ReleaseLock_RemovesLockFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.Delete(path);
            using var svc = new ProjectLockService();
            svc.TryAcquireLock(path);
            Assert.True(File.Exists(path + ".lock"));
            svc.ReleaseLock();
            Assert.False(File.Exists(path + ".lock"));
        }
        finally
        {
            if (File.Exists(path + ".lock")) File.Delete(path + ".lock");
        }
    }

    [Fact]
    public void RemoveStaleLock_DeletesLockFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.Delete(path);
            using var svc = new ProjectLockService();
            svc.TryAcquireLock(path);
            Assert.True(File.Exists(path + ".lock"));
            var stale = new ProjectLockData
            {
                MachineName = Environment.MachineName,
                ProcessId = Environment.ProcessId,
                InstanceId = "stale-instance",
                CreatedAtUtc = DateTime.UtcNow.AddMinutes(-10),
                LastHeartbeatUtc = DateTime.UtcNow.AddMinutes(-10),
                NormalizedPath = Path.GetFullPath(path)
            };
            File.WriteAllText(path + ".lock", System.Text.Json.JsonSerializer.Serialize(stale));
            svc.RemoveStaleLock(path);
            Assert.False(File.Exists(path + ".lock"));
        }
        finally
        {
            if (File.Exists(path + ".lock")) File.Delete(path + ".lock");
        }
    }
}

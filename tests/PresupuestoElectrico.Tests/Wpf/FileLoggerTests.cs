using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Infrastructure.Diagnostics;
using Xunit;

namespace PresupuestoElectrico.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class FileLoggerTests
{
    public FileLoggerTests()
    {
        QubiCostElectrical.Wpf.Infrastructure.WpfAppHost.Initialize();
    }

    [Fact]
    public void WriteEntry_CreatesLogFile()
    {
        var config = new LogConfiguration();
        using var logger = new FileLogger(config);

        logger.Info("TestCategory", "Test message");
        logger.Dispose();

        var folder = config.LogsFolderPath();
        Assert.True(Directory.Exists(folder));
        var files = Directory.GetFiles(folder, "app_*.jsonl");
        Assert.NotEmpty(files);
    }

    [Fact]
    public void WriteEntry_ReturnsErrorId_ForErrorLevel()
    {
        var config = new LogConfiguration();
        var logger = new FileLogger(config);

        var errorId = logger.Error("TestCategory", "Error occurred");
        Assert.False(string.IsNullOrWhiteSpace(errorId));
        Assert.StartsWith(config.SessionId[..8], errorId);
        logger.Dispose();
    }

    [Fact]
    public void SensitiveData_IsRedacted()
    {
        var config = new LogConfiguration();
        var logger = new FileLogger(config);

        logger.Info("Test", "user@example.com logged in from 192.168.1.1");
        logger.Dispose();

        var files = Directory.GetFiles(config.LogsFolderPath(), "app_*.jsonl");
        var content = File.ReadAllText(files[0]);
        Assert.DoesNotContain("user@example.com", content);
        Assert.DoesNotContain("192.168.1.1", content);
    }

    [Fact]
    public void Dispose_RemovesAppLogSink()
    {
        var config = new LogConfiguration();
        var logger = new FileLogger(config);

        Assert.NotNull(AppLog.Sink);
        logger.Dispose();
        Assert.Null(AppLog.Sink);
    }

    [Fact]
    public void LogLevels_ProduceCorrectEntries()
    {
        var config = new LogConfiguration();
        var logger = new FileLogger(config);

        logger.Warning("WarnCat", "Warning message");
        logger.Error("ErrCat", "Error message");
        logger.Critical("CritCat", "Critical message");
        logger.Dispose();

        var files = Directory.GetFiles(config.LogsFolderPath(), "app_*.jsonl");
        var lines = File.ReadAllLines(files[0])
            .Where(l => l.Contains("WarnCat") || l.Contains("ErrCat") || l.Contains("CritCat"))
            .ToList();
        var levels = lines
            .Select(l => JsonSerializer.Deserialize<JsonElement>(l))
            .Select(e => e.GetProperty("Level").GetString())
            .ToList();
        Assert.Contains("Warning", levels);
        Assert.Contains("Error", levels);
        Assert.Contains("Critical", levels);
    }
}

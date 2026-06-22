using System.IO;
using System.Runtime.InteropServices;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Infrastructure.Diagnostics;

public sealed class LogConfiguration
{
    public const string AppName = "QubiCostElectrical";
    public const int MaxFileSizeBytes = 10 * 1024 * 1024;
    public const int RetentionDays = 30;
    public const int MaxOldFiles = 10;

    public string SessionId { get; } = Guid.NewGuid().ToString("N");
    public string AppVersion { get; }
    public string MachineName { get; }
    public string OsDescription { get; }
    public string ProcessArchitecture { get; }

    public LogConfiguration()
    {
        AppVersion = ProductVersionInfo.ProductVersionLabel;
        MachineName = Environment.MachineName;
        OsDescription = RuntimeInformation.OSDescription;
        ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString();
    }

    public string LogsFolderPath()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(baseDir, AppName, "Logs");
    }

    public string GetLogFilePath(DateTime date)
    {
        var folder = LogsFolderPath();
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"app_{date:yyyyMMdd}.jsonl");
    }
}

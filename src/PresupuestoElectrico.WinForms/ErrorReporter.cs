using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal enum AppLogLevel
{
    Info,
    Warning,
    Error,
    Critical
}

internal sealed class AppLogEntry
{
    public DateTimeOffset Timestamp { get; set; }
    public string Level { get; set; } = "Info";
    public string Context { get; set; } = "";
    public string Message { get; set; } = "";
    public string? ExceptionType { get; set; }
    public string? ExceptionMessage { get; set; }
    public string? StackTrace { get; set; }
    public string MachineName { get; set; } = Environment.MachineName;
    public string UserName { get; set; } = Environment.UserName;
    public int ProcessId { get; set; } = Environment.ProcessId;
    public int ThreadId { get; set; } = Environment.CurrentManagedThreadId;
    public string AppVersion { get; set; } = "";
    public string Framework { get; set; } = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
    public Dictionary<string, string> Properties { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

internal static class ErrorReporter
{
    private static readonly object Sync = new();
    private static readonly JsonSerializerOptions LogJsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string LogDirectory
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root)) root = AppContext.BaseDirectory;
            return Path.Combine(root, "PresupuestoElectricoPRO", "Logs");
        }
    }

    public static string CurrentLogPath => Path.Combine(LogDirectory, $"presupuesto_electrico_{AppClock.Now:yyyyMMdd}.jsonl");

    /// <summary>Nivel mínimo que se persiste. Por debajo de este, las llamadas se descartan.</summary>
    public static AppLogLevel MinimumLevel { get; set; } = AppLogLevel.Info;

    /// <summary>Días de retención de logs y reportes de crash. Más antiguos se eliminan al iniciar.</summary>
    public static int RetentionDays { get; set; } = 30;

    /// <summary>
    /// Conecta el façade <see cref="AppLog"/> (visible desde Domain/Application/Infrastructure)
    /// con este reporter y limpia logs vencidos. Llamar una vez al arrancar.
    /// </summary>
    public static void Initialize()
    {
        AppLog.Sink = (severity, context, message, ex, properties) =>
            Log(MapSeverity(severity), context, message, ex, properties);
        CleanupOldLogs();
    }

    private static AppLogLevel MapSeverity(AppLogSeverity severity) => severity switch
    {
        AppLogSeverity.Warning => AppLogLevel.Warning,
        AppLogSeverity.Error => AppLogLevel.Error,
        AppLogSeverity.Critical => AppLogLevel.Critical,
        _ => AppLogLevel.Info
    };

    /// <summary>Elimina logs y crash reports con más de <see cref="RetentionDays"/> días.</summary>
    public static void CleanupOldLogs()
    {
        try
        {
            if (RetentionDays <= 0 || !Directory.Exists(LogDirectory)) return;
            DateTime cutoff = AppClock.Now.AddDays(-RetentionDays);
            foreach (string file in Directory.EnumerateFiles(LogDirectory))
            {
                string ext = Path.GetExtension(file);
                bool isLog = ext.Equals(".jsonl", StringComparison.OrdinalIgnoreCase)
                          || ext.Equals(".txt", StringComparison.OrdinalIgnoreCase);
                if (!isLog) continue;
                if (File.GetLastWriteTime(file) < cutoff)
                {
                    try { File.Delete(file); } catch { /* archivo en uso: se reintenta otro día */ }
                }
            }
        }
        catch
        {
            // La limpieza es best-effort: nunca debe impedir el arranque.
        }
    }

    public static string Info(string context, string message, IReadOnlyDictionary<string, string>? properties = null)
        => Log(AppLogLevel.Info, context, message, null, properties);

    public static string Warning(string context, string message, Exception? ex = null, IReadOnlyDictionary<string, string>? properties = null)
        => Log(AppLogLevel.Warning, context, message, ex, properties);

    public static string Error(string context, string message, Exception? ex = null, IReadOnlyDictionary<string, string>? properties = null)
        => Log(AppLogLevel.Error, context, message, ex, properties);

    public static string Critical(string context, string message, Exception? ex = null, IReadOnlyDictionary<string, string>? properties = null)
        => Log(AppLogLevel.Critical, context, message, ex, properties);

    public static string Log(AppLogLevel level, string context, string message, Exception? ex = null, IReadOnlyDictionary<string, string>? properties = null)
    {
        if (level < MinimumLevel) return string.Empty;

        var entry = new AppLogEntry
        {
            Timestamp = DateTimeOffset.Now,
            Level = level.ToString(),
            Context = context ?? "",
            Message = message ?? "",
            ExceptionType = ex?.GetType().FullName,
            ExceptionMessage = ex?.Message,
            StackTrace = ex?.ToString(),
            ThreadId = Environment.CurrentManagedThreadId,
            AppVersion = ProductVersionInfo.ProductVersion
        };

        if (properties != null)
        {
            foreach (var kv in properties)
                entry.Properties[kv.Key] = kv.Value;
        }

        string line = JsonSerializer.Serialize(entry, LogJsonOptions);
        string[] targets =
        [
            CurrentLogPath,
            Path.Combine(Path.GetTempPath(), "PresupuestoElectricoPRO", "Logs", $"presupuesto_electrico_{AppClock.Now:yyyyMMdd}.jsonl")
        ];

        lock (Sync)
        {
            foreach (string path in targets)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
                    return path;
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (SecurityException)
                {
                }
                catch (IOException)
                {
                }
            }
        }

        return string.Empty;
    }

    public static string Write(Exception ex, string context)
    {
        return Error(context, ex.Message, ex);
    }

    public static string WriteCritical(Exception ex, string context)
    {
        return Critical(context, ex.Message, ex);
    }

    public static string ExportPlainTextCrashReport(Exception ex, string context)
    {
        Directory.CreateDirectory(LogDirectory);
        string path = Path.Combine(LogDirectory, $"crash_{AppClock.Now:yyyyMMdd_HHmmss_fff}.txt");
        var sb = new StringBuilder();
        sb.AppendLine("Presupuesto Eléctrico PRO - reporte de diagnóstico");
        sb.AppendLine($"Fecha: {AppClock.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Contexto: {context}");
        sb.AppendLine($"Versión: {ProductVersionInfo.ProductVersionLabel}");
        sb.AppendLine($"Proceso: {Process.GetCurrentProcess().ProcessName} ({Environment.ProcessId})");
        sb.AppendLine($"Hilo: {Thread.CurrentThread.ManagedThreadId}");
        sb.AppendLine(new string('-', 80));
        sb.AppendLine(ex.ToString());
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static void Show(Exception ex, string context)
    {
        string path;
        try
        {
            path = Write(ex, context);
            ExportPlainTextCrashReport(ex, context);
        }
        catch (Exception logEx)
        {
            path = "No se pudo escribir el archivo de log: " + logEx.Message;
        }

        MessageBox.Show(
            $"Ocurrió un error en: {context}\n\nDetalle: {ex.Message}\n\nSe generó un registro para revisión:\n{path}",
            "Presupuesto Eléctrico PRO",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}

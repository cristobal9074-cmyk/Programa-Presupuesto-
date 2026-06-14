using System;
using System.Collections.Generic;

namespace PresupuestoElectrico;

public enum AppLogSeverity
{
    Info,
    Warning,
    Error,
    Critical
}

/// <summary>
/// Façade de logging visible desde todas las capas (Domain no tiene dependencias, así que
/// Application, Infrastructure y WinForms pueden emitir registros sin acoplarse a la UI).
///
/// El destino real (archivo, consola, etc.) se conecta en el arranque vía <see cref="Sink"/>.
/// Si nadie conecta un sink, las llamadas son no-op y nunca lanzan: loguear jamás debe
/// tumbar la operación de negocio.
/// </summary>
public static class AppLog
{
    /// <summary>
    /// (severidad, contexto, mensaje, excepción opcional, propiedades opcionales).
    /// La capa de presentación lo conecta a <c>ErrorReporter</c>.
    /// </summary>
    public static Action<AppLogSeverity, string, string, Exception?, IReadOnlyDictionary<string, string>?>? Sink { get; set; }

    public static void Info(string context, string message, IReadOnlyDictionary<string, string>? properties = null)
        => Emit(AppLogSeverity.Info, context, message, null, properties);

    public static void Warning(string context, string message, Exception? ex = null, IReadOnlyDictionary<string, string>? properties = null)
        => Emit(AppLogSeverity.Warning, context, message, ex, properties);

    public static void Error(string context, string message, Exception? ex = null, IReadOnlyDictionary<string, string>? properties = null)
        => Emit(AppLogSeverity.Error, context, message, ex, properties);

    public static void Critical(string context, string message, Exception? ex = null, IReadOnlyDictionary<string, string>? properties = null)
        => Emit(AppLogSeverity.Critical, context, message, ex, properties);

    private static void Emit(AppLogSeverity severity, string context, string message, Exception? ex, IReadOnlyDictionary<string, string>? properties)
    {
        var sink = Sink;
        if (sink is null) return;
        try
        {
            sink(severity, context ?? "", message ?? "", ex, properties);
        }
        catch
        {
            // El logging nunca debe propagar fallos al flujo de negocio.
        }
    }
}

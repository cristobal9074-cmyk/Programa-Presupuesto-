namespace PresupuestoElectrico;

public static class UiErrorPolicy
{
    public static bool ShouldNotifyUser(Exception ex, string context, bool showUser)
    {
        if (ShouldForceNotify(ex))
            return true;

        if (!showUser)
            return false;

        return !IsCosmeticContext(context);
    }

    public static bool ShouldForceNotify(Exception ex)
    {
        if (ex is ProjectOperationException)
            return true;

        if (OperationFailureMessages.IsFileInUse(ex))
            return true;

        if (SqliteStorageMessages.IsDatabaseLocked(ex)
            || SqliteStorageMessages.IsSchemaNewerThanApp(ex)
            || SqliteStorageMessages.IsMigrationFailure(ex))
            return true;

        return false;
    }

    public static bool IsCosmeticContext(string context)
    {
        if (string.IsNullOrWhiteSpace(context))
            return false;

        return Contains(context, "Ajuste visual")
               || Contains(context, "Invalidar CubicaciÃ³n virtual")
               || Contains(context, "indicador de completitud")
               || Contains(context, "barra de completitud")
               || Contains(context, "NavegaciÃ³n de grilla")
               || Contains(context, "NavegaciÃ³n hacia atrÃ¡s")
               || Contains(context, "Seleccionar fila de cubicaciÃ³n")
               || Contains(context, "visibilidad de zonas")
               || Contains(context, "Actualizar barra de fÃ³rmula")
               || Contains(context, "Mostrar columna de cubicaciÃ³n")
               || Contains(context, "Calcular totales de cubicaciÃ³n")
               || Contains(context, "EjecuciÃ³n diferida de interfaz")
               || Contains(context, "post navegaciÃ³n")
               || Contains(context, "Ajuste visual de ventanas")
               || Contains(context, "Ajuste visual de textos")
               || Contains(context, "Pintado del Dashboard")
               || Contains(context, "Carga diferida del Dashboard")
               || Contains(context, "Actualizar encabezado y navegaciÃ³n")
               || Contains(context, "Panel expandido de KPI")
               || Contains(context, "Guardado preventivo de pantalla")
               || Contains(context, "Redimensionar plantillas")
               || Contains(context, "RotaciÃ³n de backups")
               || Contains(context, "Eliminar autoguardado temporal");
    }

    private static bool Contains(string haystack, string needle)
        => haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);
}

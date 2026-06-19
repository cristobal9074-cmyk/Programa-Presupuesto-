using System;
using System.IO;

namespace PresupuestoElectrico;

public static class OperationFailureMessages
{
    public static string ToUserMessage(Exception ex)
    {
        if (ex is ProjectOperationException op)
            return op.UserMessage;

        for (var current = ex; current != null; current = current.InnerException)
        {
            if (current is ProjectOperationException innerOp)
                return innerOp.UserMessage;
        }

        if (SqliteStorageMessages.IsSchemaNewerThanApp(ex)
            || SqliteStorageMessages.IsMigrationFailure(ex)
            || SqliteStorageMessages.IsDatabaseLocked(ex))
            return SqliteStorageMessages.ToUserMessage(ex);

        if (IsFileInUse(ex))
        {
            return "No se pudo guardar el archivo porque está abierto en otra aplicación "
                   + "(por ejemplo Excel) o bloqueado por sincronización en la nube. "
                   + "Ciérralo e intenta de nuevo.";
        }

        return ex.Message;
    }

    public static bool IsFileInUse(Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            if (current is IOException or UnauthorizedAccessException)
                return true;
        }

        return false;
    }
}

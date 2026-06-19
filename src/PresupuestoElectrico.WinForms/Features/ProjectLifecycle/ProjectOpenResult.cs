namespace PresupuestoElectrico;

internal sealed class ProjectOpenResult
{
    internal bool RestoredAutosave { get; init; }
    internal bool RestoredSQLite { get; init; }
    internal string StatusMessage { get; init; } = "";
}

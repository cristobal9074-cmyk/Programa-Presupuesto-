using System.Text.Json;

namespace PresupuestoElectrico;

public static class ProjectJsonSerializer
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
}

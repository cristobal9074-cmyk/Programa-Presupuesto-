using System.Linq;

namespace PresupuestoElectrico;

public sealed class Bc3ProjectImporter : IProjectImporter
{
    public ProjectFileData Import(string path)
    {
        var result = Fiebdc3ProjectExchange.Import(path);

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = result.ProjectName,
                Cliente = "Importado BC3",
                FechaCreacion = AppClock.Now,
                FechaModificacion = AppClock.Now
            },
            Itemizado = result.Itemizado,
            Materiales = result.Materiales,
            Cubicacion = result.Cubicacion,
            Mediciones = result.Mediciones
        };

        data.Proyecto.TechnicalValidationRules ??= new System.Collections.Generic.List<TechnicalValidationRuleRow>();

        return data;
    }
}

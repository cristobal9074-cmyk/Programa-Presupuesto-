namespace PresupuestoElectrico;

public interface IProjectImporter
{
    ProjectFileData Import(string path);
}

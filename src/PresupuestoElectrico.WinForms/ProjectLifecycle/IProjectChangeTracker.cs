namespace PresupuestoElectrico;

public interface IProjectChangeTracker
{
    void MarkDirty(params string[] scopes);
}

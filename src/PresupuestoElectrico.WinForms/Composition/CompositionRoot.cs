namespace PresupuestoElectrico;

public static class CompositionRoot
{
    public static AppServices CreateAppServices() => AppServices.CreateDefault();
}

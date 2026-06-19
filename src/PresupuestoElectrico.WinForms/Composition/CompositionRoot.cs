namespace PresupuestoElectrico;

public static class CompositionRoot
{
    public static AppServices CreateAppServices() => new AppServicesBuilder().Build();
}

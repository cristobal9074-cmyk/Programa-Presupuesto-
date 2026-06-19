namespace PresupuestoElectrico;

public sealed record ApuPageServices(IApuService Apu)
{
    public static ApuPageServices From(AppServices services) => new(services.Apu);
}

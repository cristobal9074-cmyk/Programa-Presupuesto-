namespace PresupuestoElectrico;

public sealed record ApuPageServices(IApuService Apu, IApuTemplateStore Templates)
{
    public static ApuPageServices From(AppServices services) =>
        new(services.Apu, new ApuTemplateStore());
}

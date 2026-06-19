namespace PresupuestoElectrico;

public sealed record RevisionPageServices(
    IFinalReviewService FinalReview,
    IApuService Apu)
{
    public static RevisionPageServices From(AppServices services) => new(
        services.FinalReview,
        services.Apu);
}

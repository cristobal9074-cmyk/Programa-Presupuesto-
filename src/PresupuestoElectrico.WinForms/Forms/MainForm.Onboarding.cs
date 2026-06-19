namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private OnboardingService onboarding = null!;

    private void InitializeOnboarding() => onboarding = new OnboardingService(this);

    private void MaybeShowCompanySetup() => onboarding.MaybeShowCompanySetup();

    private void MaybeShowFirstRunWizard() => onboarding.MaybeShowFirstRunWizard();
}

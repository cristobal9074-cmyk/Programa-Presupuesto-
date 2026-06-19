namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private PageHeaderService pageHeaderService = null!;

    private void InitializePageHeader() => pageHeaderService = new PageHeaderService(this);

    private void BuildPageHeader() => pageHeaderService.BuildPageHeader();

    internal string PageTitle(string page) => pageHeaderService.PageTitle(page);
}

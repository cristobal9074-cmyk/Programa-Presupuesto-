using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Infrastructure;

public sealed class WpfAppHost
{
  public static WpfAppHost Current { get; private set; } = null!;

  public BudgetProjectSession Session { get; }
  public AppServices Services { get; }
  public IProjectWorkspaceService ProjectWorkspace { get; }
  public IDocumentsWorkspaceService Documents { get; }
  public IProjectEditWorkspaceService ProjectEdit { get; }
  public DashboardPresenter Dashboard { get; }
  public ItemizadoPresenter Itemizado { get; }
  public IItemizadoWorkspaceService ItemizadoWorkspace { get; }
  public ICurrencyConversionService Currency { get; }

  private WpfAppHost(
      BudgetProjectSession session,
      AppServices services,
      IProjectWorkspaceService projectWorkspace,
      IDocumentsWorkspaceService documents,
      IProjectEditWorkspaceService projectEdit,
      DashboardPresenter dashboard,
      ItemizadoPresenter itemizado,
      IItemizadoWorkspaceService itemizadoWorkspace)
  {
    Session = session;
    Services = services;
    ProjectWorkspace = projectWorkspace;
    Documents = documents;
    ProjectEdit = projectEdit;
    Dashboard = dashboard;
    Itemizado = itemizado;
    ItemizadoWorkspace = itemizadoWorkspace;
    Currency = services.CurrencyConversion;
  }

  public static void Initialize()
  {
    var services = AppServices.CreateDefault();
    var session = new BudgetProjectSession();
    var projectWorkspace = new ProjectWorkspaceService(session, services.ProjectRepository, services.Validation);
    var documents = new DocumentsWorkspaceService(session);
    var projectEdit = new ProjectEditWorkspaceService(session);
    var dashboardServices = new DashboardPresenterServices(
        services.BudgetCalculation,
        services.BudgetKpi,
        services.PartidaCompletion,
        services.FinalReview,
        new DashboardExecutiveService());
    var dashboard = new DashboardPresenter(dashboardServices, session);
    var itemizado = ItemizadoPresenterFactory.CreatePresenter(services, session);
    var itemizadoWorkspace = new ItemizadoWorkspaceService();
    Current = new WpfAppHost(session, services, projectWorkspace, documents, projectEdit, dashboard, itemizado, itemizadoWorkspace);
  }
}

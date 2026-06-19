using System;
using System.Threading;

namespace PresupuestoElectrico;

public sealed class AppServices
{
    public IBudgetCalculationService BudgetCalculation { get; }
    public IMaterialSearchService MaterialSearch { get; }
    public IBudgetKpiService BudgetKpi { get; }
    public ICurrencyConversionService CurrencyConversion { get; }
    public ICubicacionViewModelService CubicacionViewModel { get; }
    public IProyectoViewModelService ProyectoViewModel { get; }
    public IApuViewModelService ApuViewModel { get; }
    public IApuService Apu { get; }
    public IPurchaseListService PurchaseList { get; }
    public ITemplateService Template { get; }
    public IValidationService Validation { get; }
    public ICubicacionService Cubicacion { get; }
    public IItemizadoService Itemizado { get; }
    public IItemizadoSpreadsheetReader ItemizadoSpreadsheet { get; }
    public IMaterialSpreadsheetImporter MaterialSpreadsheet { get; }
    public ITemplateSpreadsheetService TemplateSpreadsheet { get; }
    public IPurchaseListExcelExporter PurchaseListExcel { get; }
    public ICubicacionSCExcelExporter CubicacionSCExcel { get; }
    public ImportarItemizadoUseCase ImportItemizado { get; }
    public PegarItemizadoUseCase PasteItemizado { get; }
    public IProjectRepository ProjectRepository { get; }
    public IPartidaCompletionService PartidaCompletion { get; }
    public IFinalReviewService FinalReview { get; }
    private readonly Lazy<IExcelProjectExporter> excelExporter;
    private readonly Lazy<IPdfProjectExporter> pdfExporter;
    private readonly Lazy<IPresentationLetterDocxExporter> wordLetterExporter;
    private readonly Lazy<ICubicacionReportExcelExporter> cubicacionReportExcelExporter;
    private readonly Lazy<ICubicacionReportPdfExporter> cubicacionReportPdfExporter;

    public IPriceTraceabilityService PriceTraceability { get; }
    public IExcelProjectExporter ExcelExporter => excelExporter.Value;
    public IPdfProjectExporter PdfExporter => pdfExporter.Value;
    public IPresentationLetterDocxExporter WordLetterExporter => wordLetterExporter.Value;
    public ICubicacionReportExcelExporter CubicacionReportExcelExporter => cubicacionReportExcelExporter.Value;
    public ICubicacionReportPdfExporter CubicacionReportPdfExporter => cubicacionReportPdfExporter.Value;
    public BudgetVarianceService BudgetVariance { get; }

    public PriceBankApplicationService PriceBank { get; }

    public AppServices(
        IBudgetCalculationService budgetCalculation,
        IMaterialSearchService materialSearch,
        IBudgetKpiService budgetKpi,
        ICurrencyConversionService currencyConversion,
        ICubicacionViewModelService cubicacionViewModel,
        IProyectoViewModelService proyectoViewModel,
        IApuViewModelService apuViewModel,
        IApuService apu,
        IPurchaseListService purchaseList,
        ITemplateService template,
        IValidationService validation,
        ICubicacionService cubicacion,
        IItemizadoService itemizado,
        IProjectRepository projectRepository,
        IPartidaCompletionService partidaCompletion,
        IFinalReviewService finalReview,
        IPriceTraceabilityService priceTraceability,
        IExcelProjectExporter excelExporter,
        IPdfProjectExporter pdfExporter,
        IPresentationLetterDocxExporter wordLetterExporter,
        ICubicacionReportExcelExporter cubicacionReportExcelExporter,
        ICubicacionReportPdfExporter cubicacionReportPdfExporter,
        BudgetVarianceService budgetVariance,
        PriceBankApplicationService priceBank)
    {
        BudgetCalculation = budgetCalculation;
        MaterialSearch = materialSearch;
        BudgetKpi = budgetKpi;
        CurrencyConversion = currencyConversion;
        CubicacionViewModel = cubicacionViewModel;
        ProyectoViewModel = proyectoViewModel;
        ApuViewModel = apuViewModel;
        Apu = apu;
        PurchaseList = purchaseList;
        Template = template;
        Validation = validation;
        Cubicacion = cubicacion;
        Itemizado = itemizado;
        ProjectRepository = projectRepository;
        PartidaCompletion = partidaCompletion;
        FinalReview = finalReview;
        PriceTraceability = priceTraceability;
        this.excelExporter = new Lazy<IExcelProjectExporter>(() => excelExporter, LazyThreadSafetyMode.ExecutionAndPublication);
        this.pdfExporter = new Lazy<IPdfProjectExporter>(() => pdfExporter, LazyThreadSafetyMode.ExecutionAndPublication);
        this.wordLetterExporter = new Lazy<IPresentationLetterDocxExporter>(() => wordLetterExporter, LazyThreadSafetyMode.ExecutionAndPublication);
        this.cubicacionReportExcelExporter = new Lazy<ICubicacionReportExcelExporter>(() => cubicacionReportExcelExporter, LazyThreadSafetyMode.ExecutionAndPublication);
        this.cubicacionReportPdfExporter = new Lazy<ICubicacionReportPdfExporter>(() => cubicacionReportPdfExporter, LazyThreadSafetyMode.ExecutionAndPublication);
        BudgetVariance = budgetVariance;
        PriceBank = priceBank;
    }

    private AppServices(
        IBudgetCalculationService budgetCalculation,
        IMaterialSearchService materialSearch,
        IBudgetKpiService budgetKpi,
        ICurrencyConversionService currencyConversion,
        ICubicacionViewModelService cubicacionViewModel,
        IProyectoViewModelService proyectoViewModel,
        IApuViewModelService apuViewModel,
        IApuService apu,
        IPurchaseListService purchaseList,
        ITemplateService template,
        IValidationService validation,
        ICubicacionService cubicacion,
        IItemizadoService itemizado,
        IItemizadoSpreadsheetReader itemizadoSpreadsheet,
        IMaterialSpreadsheetImporter materialSpreadsheet,
        ITemplateSpreadsheetService templateSpreadsheet,
        IPurchaseListExcelExporter purchaseListExcel,
        ICubicacionSCExcelExporter cubicacionSCExcel,
        ImportarItemizadoUseCase importItemizado,
        PegarItemizadoUseCase pasteItemizado,
        IProjectRepository projectRepository,
        IPartidaCompletionService partidaCompletion,
        IFinalReviewService finalReview,
        IPriceTraceabilityService priceTraceability,
        Lazy<IExcelProjectExporter> excelExporter,
        Lazy<IPdfProjectExporter> pdfExporter,
        Lazy<IPresentationLetterDocxExporter> wordLetterExporter,
        Lazy<ICubicacionReportExcelExporter> cubicacionReportExcelExporter,
        Lazy<ICubicacionReportPdfExporter> cubicacionReportPdfExporter,
        BudgetVarianceService budgetVariance,
        PriceBankApplicationService priceBank)
    {
        BudgetCalculation = budgetCalculation;
        MaterialSearch = materialSearch;
        BudgetKpi = budgetKpi;
        CurrencyConversion = currencyConversion;
        CubicacionViewModel = cubicacionViewModel;
        ProyectoViewModel = proyectoViewModel;
        ApuViewModel = apuViewModel;
        Apu = apu;
        PurchaseList = purchaseList;
        Template = template;
        Validation = validation;
        Cubicacion = cubicacion;
        Itemizado = itemizado;
        ItemizadoSpreadsheet = itemizadoSpreadsheet;
        MaterialSpreadsheet = materialSpreadsheet;
        TemplateSpreadsheet = templateSpreadsheet;
        PurchaseListExcel = purchaseListExcel;
        CubicacionSCExcel = cubicacionSCExcel;
        ImportItemizado = importItemizado;
        PasteItemizado = pasteItemizado;
        ProjectRepository = projectRepository;
        PartidaCompletion = partidaCompletion;
        FinalReview = finalReview;
        PriceTraceability = priceTraceability;
        this.excelExporter = excelExporter;
        this.pdfExporter = pdfExporter;
        this.wordLetterExporter = wordLetterExporter;
        this.cubicacionReportExcelExporter = cubicacionReportExcelExporter;
        this.cubicacionReportPdfExporter = cubicacionReportPdfExporter;
        BudgetVariance = budgetVariance;
        PriceBank = priceBank;
    }

    public static AppServices CreateDefault()
    {
        var budgetCalculation = new BudgetCalculationService();
        var materialSearch = new MaterialSearchService();
        var currencyConversion = new CurrencyConversionService();
        var cubicacionViewModel = new CubicacionViewModelService(budgetCalculation);
        var proyectoViewModel = new ProyectoViewModelService(budgetCalculation, cubicacionViewModel);
        var apuViewModel = new ApuViewModelService(cubicacionViewModel);
        var apu = new ApuService();
        var budgetKpi = new BudgetKpiService(budgetCalculation);
        var purchaseList = new PurchaseListService();
        var template = new TemplateService();
        var validation = new ValidationService();
        var cubicacion = new CubicacionService();
        var itemizado = new ItemizadoService();
        var itemizadoSpreadsheet = new ItemizadoSpreadsheetReader();
        var materialSpreadsheet = new MaterialSpreadsheetImporter(itemizadoSpreadsheet);
        var templateSpreadsheet = new TemplateSpreadsheetService();
        var purchaseListExcel = new PurchaseListExcelExporter();
        var cubicacionSCExcel = new CubicacionSCExcelExporter();
        var importItemizado = new ImportarItemizadoUseCase();
        var pasteItemizado = new PegarItemizadoUseCase();
        var projectRepository = new ProjectRepository();
        var partidaCompletion = new PartidaCompletionService();
        var finalReview = new FinalReviewService();
        var priceTraceability = new PriceTraceabilityService();
        var budgetVariance = new BudgetVarianceService();
        var priceBank = new PriceBankApplicationService(new PriceBankRepository());

        // Hist.: módulos pesados se crean bajo demanda. En equipos lentos reduce el tiempo
        // de apertura porque Excel/PDF/Word ya no se construyen al iniciar la app.
        var excelExporter = new Lazy<IExcelProjectExporter>(() => new ExcelExportInfrastructure(budgetCalculation, finalReview, priceTraceability, currencyConversion), LazyThreadSafetyMode.ExecutionAndPublication);
        var pdfExporter = new Lazy<IPdfProjectExporter>(() => new QuestPdfProjectExporter(budgetCalculation, currencyConversion), LazyThreadSafetyMode.ExecutionAndPublication);
        var wordLetterExporter = new Lazy<IPresentationLetterDocxExporter>(() => new PresentationLetterDocxExporter(), LazyThreadSafetyMode.ExecutionAndPublication);
        var cubicacionReportExcelExporter = new Lazy<ICubicacionReportExcelExporter>(() => new CubicacionReportExcelExporter(currencyConversion), LazyThreadSafetyMode.ExecutionAndPublication);
        var cubicacionReportPdfExporter = new Lazy<ICubicacionReportPdfExporter>(() => new QuestPdfCubicacionReportExporter(currencyConversion), LazyThreadSafetyMode.ExecutionAndPublication);

        return new AppServices(
            budgetCalculation,
            materialSearch,
            budgetKpi,
            currencyConversion,
            cubicacionViewModel,
            proyectoViewModel,
            apuViewModel,
            apu,
            purchaseList,
            template,
            validation,
            cubicacion,
            itemizado,
            itemizadoSpreadsheet,
            materialSpreadsheet,
            templateSpreadsheet,
            purchaseListExcel,
            cubicacionSCExcel,
            importItemizado,
            pasteItemizado,
            projectRepository,
            partidaCompletion,
            finalReview,
            priceTraceability,
            excelExporter,
            pdfExporter,
            wordLetterExporter,
            cubicacionReportExcelExporter,
            cubicacionReportPdfExporter,
            budgetVariance,
            priceBank);
    }
}

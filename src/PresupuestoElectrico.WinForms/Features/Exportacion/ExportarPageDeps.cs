using System;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed record ExportarPageDeps(
    BudgetProjectSession Session,
    IBudgetCalculationService BudgetCalculation,
    Func<CostBreakdown> GetCostBreakdown,
    Action<NavigationPage> Navigate,
    Action<string>? RequestExport,
    Action? ShowOfferPdfSettings,
    Action? ShowPresentationLetter,
    Action? ExportPresentationLetterDocx,
    Action? ExportCubicacionReportExcel,
    Action? ExportCubicacionReportPdf,
    Func<Task>? ExportToJson);

using System;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed record ExportarPageDeps(
    BudgetProjectSession Session,
    IBudgetCalculationService BudgetCalculation,
    Func<CostBreakdown> GetCostBreakdown,
    Action<NavigationPage> Navigate,
    Action<string>? RequestExport,
    Action? ExportBc3,
    Action? ImportBc3,
    Action? ShowOfferPdfSettings,
    Action? ShowPresentationLetter,
    Action? ExportPresentationLetterDocx,
    Action? ExportCubicacionReportExcel,
    Action? ExportCubicacionReportPdf,
    Action? ShowLetterhead,
    Action? SaveProject,
    Action? LoadProject,
    Func<Task>? ExportToJson);

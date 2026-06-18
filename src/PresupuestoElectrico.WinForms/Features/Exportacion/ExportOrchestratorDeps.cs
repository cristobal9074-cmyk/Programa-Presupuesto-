using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed record ExportOrchestratorDeps(
    IShellHost Host,
    Form OwnerForm,
    Func<ExportProjectContext> BuildExportContext,
    Func<decimal> GetOfferNetAmount,
    Func<CostBreakdown> GetCostBreakdown,
    Func<decimal> GetUfValue,
    Action<decimal> SetUfValue,
    Func<string> GetProjectTitle,
    Func<string, string> SafeFileName,
    Func<string> GetUserDisplayName,
    Func<string> GetProjectCurrencyLabel,
    Func<string> GetClientName,
    Func<string> GetBudgetStatus,
    Func<bool> IsExportAllowed,
    Action<string> RequestExportThroughFinalReview,
    Action<bool> SetExportAllowed,
    Action SaveUiState,
    Func<List<(string, decimal)>> GetAreaTotals,
    Func<List<(string, string, string, decimal, decimal)>> GetMaterialTotals,
    IReadOnlyList<PartidaWorkflowRow> PartidaWorkflow,
    Func<BudgetVarianceSummary> AnalyzeVariance,
    Func<List<string>> EvaluateAlerts,
    Func<decimal, decimal, Color> VarianceColor,
    Func<decimal, string> FormatMoneyFromUf,
    Func<decimal, string> FormatUfDelta,
    string WorkflowDraftConst,
    string WorkflowReviewConst,
    string WorkflowApprovedConst,
    Func<string, string, bool> WorkflowEquals,
    Func<OfferPdfSettings> GetOfferPdfSettings,
    Action<OfferPdfSettings> SetOfferPdfSettings,
    Func<OfferPdfSettings, OfferPdfSettings> CloneOfferPdfSettings,
    Action EnsureDefaultOfferPdfData,
    Action<OfferPdfSettings> ApplyUserLetterheadTo,
    Func<string> GetDefaultPresentationLetterText,
    Func<string, decimal> ParseDecimal,
    Action InvalidateMaterialSearchIndex,
    Func<string, Color, Color, int, Button> CreateActionButton,
    Func<DataGridView> CreateGrid,
    Func<string, string, Control> CreateCleanCard,
    Func<string, IDisposable> BeginBusyOperation,
    Func<string, Func<object>, bool, Task> RunBackgroundAsync
);

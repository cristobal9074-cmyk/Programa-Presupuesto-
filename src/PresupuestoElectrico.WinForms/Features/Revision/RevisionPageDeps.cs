using System;

namespace PresupuestoElectrico;

public sealed record RevisionPageDeps(
    BudgetProjectSession Session,
    RevisionPageServices Services,
    Func<FinalReviewSummary> GetSummary,
    Action<string, string> NavigateToCubicacionIssue,
    Action<FinalReviewIssue> NavigateToMaterialPriceIssue,
    Action EditProjectSettings,
    Action<string> MarkDirty,
    Action InvalidateCache,
    Action<string> DoExport,
    Func<string> GetPendingExport,
    IAppNavigationService Navigation,
    IRevisionPageHost Host);

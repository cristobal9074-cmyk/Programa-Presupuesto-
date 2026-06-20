using System;
using System.Linq;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    internal ShellProjectStateAccessor ShellState { get; }

    internal sealed class ShellProjectStateAccessor
    {
        private readonly MainForm _form;

        internal ShellProjectStateAccessor(MainForm form) => _form = form;

        internal BudgetProjectSession Session => _form.projectSession;
        internal ShellServices Shell => _form.shell;
        internal AppServices Services => _form.services;
        internal string CurrentPage => _form.currentPage;

        internal string CurrentProjectPath
        {
            get => _form.projectSession.CurrentProjectPath;
            set => _form.projectSession.CurrentProjectPath = value ?? "";
        }

        internal string CurrentProjectName
        {
            get => _form.projectSession.CurrentProjectName;
            set => _form.projectSession.CurrentProjectName = value;
        }

        internal string CurrentClientName
        {
            get => _form.projectSession.CurrentClientName;
            set => _form.projectSession.CurrentClientName = value;
        }

        internal string CurrentLocation
        {
            get => _form.projectSession.CurrentLocation;
            set => _form.projectSession.CurrentLocation = value;
        }

        internal string CurrentUserName
        {
            get => _form.projectSession.CurrentUserName;
            set => _form.projectSession.CurrentUserName = value;
        }

        internal string CurrentUserRole
        {
            get => _form.projectSession.CurrentUserRole;
            set => _form.projectSession.CurrentUserRole = value;
        }

        internal string CurrentBudgetStatus
        {
            get => _form.projectSession.CurrentBudgetStatus;
            set => _form.projectSession.CurrentBudgetStatus = value;
        }

        internal DateTime ProjectModifiedAt
        {
            get => _form.projectSession.ProjectModifiedAt;
            set => _form.projectSession.ProjectModifiedAt = value;
        }

        internal DateTime ProjectCreatedAt
        {
            get => _form.projectSession.ProjectCreatedAt;
            set => _form.projectSession.ProjectCreatedAt = value;
        }

        internal DateTime FechaTipoCambio
        {
            get => _form.projectSession.FechaTipoCambio;
            set => _form.projectSession.FechaTipoCambio = value;
        }

        internal decimal ValorUfClp
        {
            get => _form.projectSession.ValorUfClp;
            set => _form.projectSession.ValorUfClp = value;
        }

        internal string ProjectCurrency
        {
            get => _form.projectSession.ProjectCurrency;
            set => _form.projectSession.ProjectCurrency = value;
        }

        internal decimal TipoCambioUsdClp
        {
            get => _form.projectSession.TipoCambioUsdClp;
            set => _form.projectSession.TipoCambioUsdClp = value;
        }

        internal bool AutoActualizarIndicadores
        {
            get => _form.projectSession.AutoActualizarIndicadores;
            set => _form.projectSession.AutoActualizarIndicadores = value;
        }

        internal decimal MetrosCuadrados
        {
            get => _form.projectSession.MetrosCuadrados;
            set => _form.projectSession.MetrosCuadrados = value;
        }

        internal decimal GastosGeneralesPct
        {
            get => _form.projectSession.GastosGeneralesPct;
            set => _form.projectSession.GastosGeneralesPct = value;
        }

        internal decimal UtilidadPct
        {
            get => _form.projectSession.UtilidadPct;
            set => _form.projectSession.UtilidadPct = value;
        }

        internal decimal HerramientasPct
        {
            get => _form.projectSession.HerramientasPct;
            set => _form.projectSession.HerramientasPct = value;
        }

        internal decimal MermasPct
        {
            get => _form.projectSession.MermasPct;
            set => _form.projectSession.MermasPct = value;
        }

        internal decimal RiesgoPct
        {
            get => _form.projectSession.RiesgoPct;
            set => _form.projectSession.RiesgoPct = value;
        }

        internal decimal DescuentoPct
        {
            get => _form.projectSession.DescuentoPct;
            set => _form.projectSession.DescuentoPct = value;
        }

        internal decimal IvaPct
        {
            get => _form.projectSession.IvaPct;
            set => _form.projectSession.IvaPct = value;
        }

        internal bool IncluirIvaEnTotal
        {
            get => _form.projectSession.IncluirIvaEnTotal;
            set => _form.projectSession.IncluirIvaEnTotal = value;
        }

        internal BudgetApuMode ApuCostingMode
        {
            get => _form.projectSession.ApuCostingMode;
            set => _form.projectSession.ApuCostingMode = value;
        }

        internal OfferPdfSettings OfferPdfSettings
        {
            get => _form.projectSession.OfferPdfSettings;
            set => _form.projectSession.OfferPdfSettings = value;
        }

        internal string CurrentItemId
        {
            get => _form.cubicacionUiState.CurrentItemId;
            set => _form.cubicacionUiState.CurrentItemId = value;
        }

        internal string CurrentTemplate => _form.cubicacionUiState.CurrentTemplate;

        internal string PartidasItemFilter
        {
            get => _form.cubicacionUiState.PartidasItemFilter;
            set => _form.cubicacionUiState.PartidasItemFilter = value ?? "";
        }

        internal bool InternalNavigation
        {
            get => _form.cubicacionUiState.InternalNavigation;
            set => _form.cubicacionUiState.InternalNavigation = value;
        }

        internal int MaterialGridPageSize
        {
            get => _form.materialesUiState.MaterialGridPageSize;
            set => _form.materialesUiState.MaterialGridPageSize = value;
        }

        internal int CubicacionGridPageSize
        {
            get => _form.cubicacionUiState.CubicacionPageSize <= 0 ? 200 : _form.cubicacionUiState.CubicacionPageSize;
            set => _form.cubicacionUiState.CubicacionPageSize = Math.Max(50, value);
        }

        internal bool SidebarCompactMode
        {
            get => _form.sidebarCompactMode;
            set => _form.sidebarCompactMode = value;
        }

        internal bool IsNavigatingPage
        {
            get => _form.isNavigatingPage;
            set => _form.isNavigatingPage = value;
        }

        internal bool ExportAllowedFromFinalReview
        {
            get => _form.finalReviewNavigation.ExportAllowedFromFinalReview;
            set => _form.finalReviewNavigation.ExportAllowedFromFinalReview = value;
        }

        internal string PendingFinalReviewExport
        {
            get => _form.finalReviewNavigation.PendingExportKind;
            set => _form.finalReviewNavigation.PendingExportKind = value;
        }

        internal string FirstNonTitleItemId()
            => _form.Itemizado.FirstOrDefault(x => !x.EsTitulo)?.Id ?? "";

        internal void ClearProjectVariables() => _form.projectVariables.Clear();
    }
}

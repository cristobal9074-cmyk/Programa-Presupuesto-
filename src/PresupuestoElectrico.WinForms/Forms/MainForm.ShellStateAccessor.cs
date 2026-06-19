using System;
using System.Collections.Generic;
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
        internal ProjectInfoRow ProjectInfo => _form.ProjectInfo;
        internal IReadOnlyList<BudgetVersionRow> BudgetVersions => _form.BudgetVersions;
        internal string ActiveBudgetVersionId => _form.activeBudgetVersionId;
        internal int ItemizadoCount => _form.Itemizado.Count;
        internal int ItemizadoNonTitleCount => _form.Itemizado.Count(x => !x.EsTitulo);
        internal int MaterialesCount => _form.Materiales.Count;
        internal int ApuCount => _form.Apus.Count;
        internal int PlantillasCount => _form.Plantillas.Count;
        internal List<MaterialRow> Materiales => _form.Materiales;
        internal IReadOnlyList<CubicacionRow> Cubicacion => _form.Cubicacion;
        internal IReadOnlyList<PartidaWorkflowRow> PartidaWorkflow => _form.PartidaWorkflow;

        internal string CurrentPage => _form.currentPage;

        internal string CurrentProjectPath
        {
            get => _form.currentProjectPath;
            set => _form.currentProjectPath = value;
        }

        internal string CurrentProjectName
        {
            get => _form.currentProjectName;
            set => _form.currentProjectName = value;
        }

        internal string CurrentClientName
        {
            get => _form.currentClientName;
            set => _form.currentClientName = value;
        }

        internal string CurrentLocation
        {
            get => _form.currentLocation;
            set => _form.currentLocation = value;
        }

        internal string CurrentUserName
        {
            get => _form.currentUserName;
            set => _form.currentUserName = value;
        }

        internal string CurrentUserRole
        {
            get => _form.currentUserRole;
            set => _form.currentUserRole = value;
        }

        internal string CurrentBudgetStatus
        {
            get => _form.currentBudgetStatus;
            set => _form.currentBudgetStatus = value;
        }

        internal DateTime ProjectModifiedAt
        {
            get => _form.projectModifiedAt;
            set => _form.projectModifiedAt = value;
        }

        internal DateTime ProjectCreatedAt
        {
            get => _form.projectCreatedAt;
            set => _form.projectCreatedAt = value;
        }

        internal DateTime FechaTipoCambio
        {
            get => _form.fechaTipoCambio;
            set => _form.fechaTipoCambio = value;
        }

        internal decimal ValorUfClp
        {
            get => _form.valorUfClp;
            set => _form.valorUfClp = value;
        }

        internal string ProjectCurrency
        {
            get => _form.projectCurrency;
            set => _form.projectCurrency = value;
        }

        internal decimal TipoCambioUsdClp
        {
            get => _form.tipoCambioUsdClp;
            set => _form.tipoCambioUsdClp = value;
        }

        internal bool AutoActualizarIndicadores
        {
            get => _form.autoActualizarIndicadores;
            set => _form.autoActualizarIndicadores = value;
        }

        internal decimal MetrosCuadrados
        {
            get => _form.metrosCuadrados;
            set => _form.metrosCuadrados = value;
        }

        internal decimal GastosGeneralesPct
        {
            get => _form.gastosGeneralesPct;
            set => _form.gastosGeneralesPct = value;
        }

        internal decimal UtilidadPct
        {
            get => _form.utilidadPct;
            set => _form.utilidadPct = value;
        }

        internal decimal HerramientasPct
        {
            get => _form.herramientasPct;
            set => _form.herramientasPct = value;
        }

        internal decimal MermasPct
        {
            get => _form.mermasPct;
            set => _form.mermasPct = value;
        }

        internal decimal RiesgoPct
        {
            get => _form.riesgoPct;
            set => _form.riesgoPct = value;
        }

        internal decimal DescuentoPct
        {
            get => _form.descuentoPct;
            set => _form.descuentoPct = value;
        }

        internal decimal IvaPct
        {
            get => _form.ivaPct;
            set => _form.ivaPct = value;
        }

        internal bool IncluirIvaEnTotal
        {
            get => _form.incluirIvaEnTotal;
            set => _form.incluirIvaEnTotal = value;
        }

        internal BudgetApuMode ApuCostingMode
        {
            get => _form.apuCostingMode;
            set => _form.apuCostingMode = value;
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

        internal OfferPdfSettings OfferPdfSettings
        {
            get => _form.offerPdfSettings;
            set => _form.offerPdfSettings = value;
        }

        internal string FirstNonTitleItemId()
            => _form.Itemizado.FirstOrDefault(x => !x.EsTitulo)?.Id ?? "";

        internal void ClearProjectVariables() => _form.projectVariables.Clear();
    }
}

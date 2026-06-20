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
        internal ProjectInfoRow ProjectInfo => _form.projectSession.ProjectInfo;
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
            get => _form.projectSession.CurrentProjectPath;
            set => _form.projectSession.CurrentProjectPath = value ?? "";
        }

        internal string CurrentProjectName
        {
            get => _form.projectSession.ProjectInfo.Nombre;
            set => _form.projectSession.ProjectInfo.Nombre = string.IsNullOrWhiteSpace(value) ? "Proyecto sin nombre" : value;
        }

        internal string CurrentClientName
        {
            get => _form.projectSession.ProjectInfo.Cliente;
            set => _form.projectSession.ProjectInfo.Cliente = string.IsNullOrWhiteSpace(value) ? "Cliente sin nombre" : value;
        }

        internal string CurrentLocation
        {
            get => _form.projectSession.ProjectInfo.Ubicacion;
            set => _form.projectSession.ProjectInfo.Ubicacion = string.IsNullOrWhiteSpace(value) ? "Sin ubicación" : value;
        }

        internal string CurrentUserName
        {
            get => _form.projectSession.ProjectInfo.UsuarioNombre;
            set => _form.projectSession.ProjectInfo.UsuarioNombre = string.IsNullOrWhiteSpace(value) ? Environment.UserName : value;
        }

        internal string CurrentUserRole
        {
            get => _form.projectSession.ProjectInfo.UsuarioRol;
            set => _form.projectSession.ProjectInfo.UsuarioRol = string.IsNullOrWhiteSpace(value) ? "Usuario" : value;
        }

        internal string CurrentBudgetStatus
        {
            get => _form.projectSession.ProjectInfo.EstadoPresupuesto;
            set => _form.projectSession.ProjectInfo.EstadoPresupuesto = string.IsNullOrWhiteSpace(value) ? "Borrador" : value;
        }

        internal DateTime ProjectModifiedAt
        {
            get => _form.projectSession.ProjectInfo.FechaModificacion;
            set => _form.projectSession.ProjectInfo.FechaModificacion = value == default ? DateTime.Now : value;
        }

        internal DateTime ProjectCreatedAt
        {
            get => _form.projectSession.ProjectInfo.FechaCreacion;
            set => _form.projectSession.ProjectInfo.FechaCreacion = value == default ? DateTime.Now : value;
        }

        internal DateTime FechaTipoCambio
        {
            get => _form.projectSession.ProjectInfo.FechaTipoCambio;
            set => _form.projectSession.ProjectInfo.FechaTipoCambio = value;
        }

        internal decimal ValorUfClp
        {
            get => _form.projectSession.ProjectInfo.ValorUfClp;
            set => _form.projectSession.ProjectInfo.ValorUfClp = value;
        }

        internal string ProjectCurrency
        {
            get => _form.projectSession.ProjectInfo.MonedaPresupuesto;
            set => _form.projectSession.ProjectInfo.MonedaPresupuesto = string.IsNullOrWhiteSpace(value) ? "UF" : value;
        }

        internal decimal TipoCambioUsdClp
        {
            get => _form.projectSession.ProjectInfo.TipoCambioUsdClp;
            set => _form.projectSession.ProjectInfo.TipoCambioUsdClp = value;
        }

        internal bool AutoActualizarIndicadores
        {
            get => _form.projectSession.ProjectInfo.AutoActualizarIndicadores;
            set => _form.projectSession.ProjectInfo.AutoActualizarIndicadores = value;
        }

        internal decimal MetrosCuadrados
        {
            get => _form.projectSession.ProjectInfo.MetrosCuadrados;
            set => _form.projectSession.ProjectInfo.MetrosCuadrados = value;
        }

        internal decimal GastosGeneralesPct
        {
            get => _form.projectSession.ProjectInfo.GastosGeneralesPct;
            set => _form.projectSession.ProjectInfo.GastosGeneralesPct = value;
        }

        internal decimal UtilidadPct
        {
            get => _form.projectSession.ProjectInfo.UtilidadPct;
            set => _form.projectSession.ProjectInfo.UtilidadPct = value;
        }

        internal decimal HerramientasPct
        {
            get => _form.projectSession.ProjectInfo.HerramientasPct;
            set => _form.projectSession.ProjectInfo.HerramientasPct = value;
        }

        internal decimal MermasPct
        {
            get => _form.projectSession.ProjectInfo.MermasPct;
            set => _form.projectSession.ProjectInfo.MermasPct = value;
        }

        internal decimal RiesgoPct
        {
            get => _form.projectSession.ProjectInfo.RiesgoPct;
            set => _form.projectSession.ProjectInfo.RiesgoPct = value;
        }

        internal decimal DescuentoPct
        {
            get => _form.projectSession.ProjectInfo.DescuentoPct;
            set => _form.projectSession.ProjectInfo.DescuentoPct = value;
        }

        internal decimal IvaPct
        {
            get => _form.projectSession.ProjectInfo.IvaPct;
            set => _form.projectSession.ProjectInfo.IvaPct = value;
        }

        internal bool IncluirIvaEnTotal
        {
            get => _form.projectSession.ProjectInfo.IncluirIvaEnTotal;
            set => _form.projectSession.ProjectInfo.IncluirIvaEnTotal = value;
        }

        internal BudgetApuMode ApuCostingMode
        {
            get => BudgetSettings.ParseApuMode(_form.projectSession.ProjectInfo.ApuCostingMode);
            set => _form.projectSession.ProjectInfo.ApuCostingMode = value.ToString();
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

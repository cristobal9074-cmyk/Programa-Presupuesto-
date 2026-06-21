using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class PageHeaderService
{
    private readonly IProjectLifecycleShell _shell;

    internal PageHeaderService(IProjectLifecycleShell shell) => _shell = shell;

    internal void BuildPageHeader()
    {
        var header = _shell.ShellLayout.Header;
        if (header == null || header.IsDisposed) return;

        header.SuspendLayout();
        header.Controls.Clear();
        header.Height = AppTheme.Metrics.PageHeaderHeight;
        header.Visible = true;
        header.Dock = DockStyle.Top;
        header.BackColor = AppTheme.Panel;

        var pageHeader = new AppPageHeader();
        pageHeader.NavigationRequested += (_, pageKey) =>
        {
            if (NavigationPageCatalog.TryFromKey(pageKey, out NavigationPage target))
                _shell.ShellNavigation.Navigate(target);
        };
        pageHeader.SaveVersionRequested += (_, _) => _shell.ShellOps.SaveProjectWithDialog(true);

        string currentPage = _shell.ShellState.CurrentPage;
        string title = PageTitle(currentPage);
        var segments = BuildBreadcrumbSegments();

        pageHeader.Update(title, segments, "");

        // Update status and version badges
        UpdateStatusBadge(pageHeader, currentPage);
        UpdateVersionBadge(pageHeader);

        header.Controls.Add(pageHeader);
        header.ResumeLayout(true);
    }

    private void UpdateStatusBadge(AppPageHeader pageHeader, string page)
    {
        string status = _shell.ShellState.CurrentBudgetStatus;
        if (string.IsNullOrWhiteSpace(status))
            status = "Borrador";

        (Color bg, Color fg) = status switch
        {
            "Completo" or "Aprobado" or "Listo" or "Vigente" or "OK" or "Revisado" or "Congelada"
                => (AppTheme.Qubi.SuccessBg, AppTheme.Qubi.SuccessText),
            "En revisión" or "Revisar" or "Cubicando" or "En revision"
                => (AppTheme.Qubi.WarningBg, AppTheme.Qubi.WarningText),
            "Sin precio"
                => (AppTheme.Qubi.ErrorBg, AppTheme.Qubi.ErrorText),
            _
                => (AppTheme.Qubi.InfoBg, AppTheme.Qubi.InfoText),
        };
        pageHeader.UpdateStatus(status, bg, fg);
    }

    private void UpdateVersionBadge(AppPageHeader pageHeader)
    {
        var session = _shell.ShellState.Session;
        var activeVersion = session.Versiones
            .FirstOrDefault(v => string.Equals(v.Id, session.ActiveVersionId, StringComparison.OrdinalIgnoreCase));
        string version = activeVersion?.Codigo?.Trim();
        if (string.IsNullOrWhiteSpace(version))
            version = "V01";

        pageHeader.UpdateVersion(version, AppTheme.Qubi.InfoBg, AppTheme.Qubi.InfoText);
    }

    internal string PageTitle(NavigationPage page) => NavigationPageCatalog.Title(page);

    internal string PageTitle(string page)
        => NavigationPageCatalog.TryFromKey(page, out NavigationPage target)
            ? NavigationPageCatalog.Title(target)
            : page;

    private string BuildHeaderProjectContextText()
    {
        string project = ShortLabel(_shell.ShellOps.ProjectTitle(), 34);
        string client = string.IsNullOrWhiteSpace(_shell.ShellState.CurrentClientName)
            ? "Cliente sin nombre"
            : ShortLabel(_shell.ShellState.CurrentClientName.Trim(), 24);
        string statusText = string.IsNullOrWhiteSpace(_shell.ShellState.CurrentBudgetStatus)
            ? "Borrador"
            : _shell.ShellState.CurrentBudgetStatus.Trim();
        string freezeText = _shell.ShellState.Session.ProjectInfo.PreciosCongelados ? "Precios congelados" : "";
        string ufText = _shell.ShellState.ValorUfClp > 0m
            ? $"UF {_shell.ShellState.ValorUfClp:N0}"
            : _shell.ShellOps.ProjectCurrencyLabel();
        return string.IsNullOrWhiteSpace(freezeText)
            ? $"{project}  |  {client}  |  {ufText}  |  {statusText}"
            : $"{project}  |  {client}  |  {ufText}  |  {statusText}  |  {freezeText}";
    }

    private IReadOnlyList<AppBreadcrumbSegment> BuildBreadcrumbSegments()
    {
        string currentPage = _shell.ShellState.CurrentPage;
        var models = new BreadcrumbBuilder().Build(
            currentPage,
            PageTitle(currentPage),
            BuildBreadcrumbDetail(currentPage),
            BreadcrumbPageLabel);

        return models
            .Select(x => new AppBreadcrumbSegment(x.Text, x.PageKey, x.IsCurrent))
            .ToList();
    }

    private string BreadcrumbPageLabel(string page)
    {
        return page switch
        {
            "Cubicacion" => "Cubicación",
            "Buscador" => "Precios",
            "ListaCompra" => "Precios > Lista de compra",
            "AuditoriaPrecios" => "Precios > Auditoría",
            "HojaCosto" => "Precios > APU",
            "RevisionFinal" => "Revisión",
            "OrdenesCambio" => "Ordenes de cambio",
            _ => PageTitle(page)
        };
    }

    private string BuildBreadcrumbDetail(string page)
    {
        if (string.Equals(page, "Cubicacion", StringComparison.OrdinalIgnoreCase))
        {
            var item = _shell.ShellState.Session.Itemizado
                .FirstOrDefault(x => string.Equals(x.Id, _shell.ShellState.CurrentItemId, StringComparison.OrdinalIgnoreCase));
            string itemNumber = item?.Item?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(itemNumber))
                return $"Partida {itemNumber}";
            if (!string.IsNullOrWhiteSpace(_shell.ShellState.CurrentItemId))
                return $"Partida {_shell.ShellState.CurrentItemId}";
        }

        if (string.Equals(page, "Plantillas", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(_shell.ShellState.CurrentTemplate))
            return _shell.ShellState.CurrentTemplate.Trim();

        if (string.Equals(page, "Buscador", StringComparison.OrdinalIgnoreCase))
            return "Materiales";

        return "";
    }

    private void AddContextualPageActions(FlowLayoutPanel flow, string page)
    {
        switch (page)
        {
            case "Itemizado":
                AddToolbarButton(flow, "Importar", 104, _shell.ShellOps.ImportItemizadoFromExcel, primary: true);
                AddToolbarButton(flow, "Nueva", 92, () =>
                {
                    _shell.ShellOps.PushUndoPoint("Nueva partida desde toolbar");
                    _shell.ShellState.Shell.Itemizado.Itemizado.AddBelow(_shell.ShellState.Session.Itemizado, -1, "NUEVA PARTIDA", "GL");
                    _shell.ShellPersistence.MarkProjectDirty("itemizado");
                }, primary: false);
                break;

            case "Cubicacion":
                AddToolbarGroupSeparator(flow);
                AddToolbarButton(flow, "Acarreo", 92, () => _shell.ShellNavigation.CubicacionPage.ShowCopyQtyZoneDialog(), primary: false);
                AddToolbarButton(flow, "Reglas", 86, () => _shell.ShellNavigation.CubicacionPage.ShowCubicacionRowRulesDialog(), primary: false);
                AddToolbarGroupSeparator(flow);
                AddToolbarButton(flow, "Buscar", 84, () => _shell.ShellNavigation.Navigate(NavigationPage.Buscador), primary: false);
                AddToolbarButton(flow, "Base", 76, () => _shell.ShellNavigation.CubicacionPage.SeedProfessionalElectricalCatalog(), primary: false);
                AddToolbarGroupSeparator(flow);
                AddToolbarMiniCaption(flow, "Ver");
                AddToolbarButton(flow, "Full", 72, _shell.ShellNavigation.ToggleActiveGridFullScreen, primary: false);
                AddToolbarButton(flow, "Memoria", 94, _shell.ShellOps.ExportCubicacionReportPdfWithDialog, primary: false);
                break;

            case "CubicacionSC":
                break;

            case "Buscador":
                AddToolbarButton(flow, "Importar", 104, () => _shell.ShellNavigation.Navigate(NavigationPage.Buscador), primary: true);
                AddToolbarButton(flow, "Compra", 92, () => _shell.ShellNavigation.Navigate(NavigationPage.ListaCompra), primary: false);
                AddToolbarButton(flow, "Auditoría", 102, () => _shell.ShellNavigation.Navigate(NavigationPage.AuditoriaPrecios), primary: false);
                break;

            case "HojaCosto":
                AddToolbarButton(flow, "Revisar", 96, () => _shell.ShellNavigation.Navigate(NavigationPage.RevisionFinal), primary: true);
                AddToolbarButton(flow, "Materiales", 104, () => _shell.ShellNavigation.Navigate(NavigationPage.Buscador), primary: false);
                AddToolbarButton(flow, "Dashboard", 108, () => _shell.ShellNavigation.Navigate(NavigationPage.Dashboard), primary: false);
                break;

            case "RevisionFinal":
                AddToolbarButton(flow, "Actualizar", 118, () =>
                {
                    _shell.ShellOps.InvalidateFinalReviewCache("");
                    _shell.ShellNavigation.RenderPage(NavigationPage.RevisionFinal);
                }, primary: true);
                AddToolbarButton(flow, "Exportar", 98, () => _shell.ShellNavigation.Navigate(NavigationPage.Exportar), primary: false);
                break;

            case "Dashboard":
                AddToolbarButton(flow, "Actualizar KPI", 126, () =>
                {
                    _shell.ShellOps.InvalidateFinalReviewCache("");
                    _shell.ShellNavigation.ClearWorkspaceControls();
                    _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);
                }, primary: true);
                AddToolbarButton(flow, "Revisión", 98, () => _shell.ShellNavigation.Navigate(NavigationPage.RevisionFinal), primary: false);
                break;

            case "Exportar":
                AddToolbarButton(flow, "Excel final", 105, () => _shell.ShellOps.RequestExportThroughFinalReview("Excel"), primary: true);
                AddToolbarButton(flow, "PDF oferta", 104, () => _shell.ShellOps.RequestExportThroughFinalReview("PDF"), primary: false);
                AddToolbarButton(flow, "Word carta", 108, _shell.ShellOps.ExportPresentationLetterDocxWithDialog, primary: false);
                AddToolbarButton(flow, "Memoria PDF", 122, _shell.ShellOps.ExportCubicacionReportPdfWithDialog, primary: false);
                AddToolbarButton(flow, "Memoria Excel", 130, _shell.ShellOps.ExportCubicacionReportExcelWithDialog, primary: false);
                break;

            case "Proyecto":
            case "Monedas":
                AddToolbarButton(flow, "Editar", 92, _shell.ShellOps.EditProjectSettings, primary: true);
                AddToolbarButton(flow, "Prefs", 82, () => _shell.ShellNavigation.Navigate(NavigationPage.Preferencias), primary: false);
                break;

            default:
                AddToolbarButton(flow, "Itemizado", 106, () => _shell.ShellNavigation.Navigate(NavigationPage.Itemizado), primary: true);
                AddToolbarButton(flow, "Cubicar", 92, () => _shell.ShellNavigation.Navigate(NavigationPage.Cubicacion), primary: false);
                break;
        }
    }

    private FlowLayoutPanel CreateToolbarFlow(FlowDirection direction)
        => new ToolbarBuilder().CreateFlow(direction);

    private void AddToolbarCaption(FlowLayoutPanel flow, string text)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            Width = 132,
            Height = 30,
            Margin = AppTheme.Pad(0, 1, AppTheme.SpaceSM, 1),
            Font = AppTheme.Fonts.Table(FontStyle.Bold),
            ForeColor = AppTheme.Muted,
            BackColor = AppTheme.Panel,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        flow.Controls.Add(label);
    }

    private void AddToolbarMiniCaption(FlowLayoutPanel flow, string text)
        => flow.Controls.Add(new ToolbarBuilder().CreateMiniCaption(text));

    private void AddToolbarGroupSeparator(FlowLayoutPanel flow)
        => flow.Controls.Add(new ToolbarBuilder().CreateSeparator());

    private Button AddToolbarButton(FlowLayoutPanel flow, string text, int width, Action onClick, bool primary)
    {
        var button = _shell.ShellPresentation.ActionButton(
            text,
            primary ? AppTheme.Navy : AppTheme.Panel,
            primary ? AppTheme.OnPrimary : AppTheme.Navy,
            width);
        button.Height = AppTheme.Metrics.ButtonHeight;
        button.MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight);
        button.Margin = AppTheme.Pad(3, 3, 3, 3);
        button.Click += (_, _) => onClick();
        flow.Controls.Add(button);
        return button;
    }

    private static string ShortLabel(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return "General";
        text = text.Trim();
        return text.Length <= max ? text : text.Substring(0, Math.Max(0, max - 1)) + "…";
    }
}

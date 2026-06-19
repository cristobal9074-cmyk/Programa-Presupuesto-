using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class PageHeaderService
{
    private readonly MainForm _shell;
    private AppPageHeader? _pageHeader;

    internal PageHeaderService(MainForm shell) => _shell = shell;

    internal void BuildPageHeader()
    {
        var header = _shell.ShellLayout.Header;
        header.Controls.Clear();
        header.Height = 0;
        header.Visible = false;

        _pageHeader = new AppPageHeader();
        _pageHeader.NavigationRequested += (_, page) => _shell.ShellNavigation.Navigate(page);
        _pageHeader.EditProjectRequested += (_, _) => _shell.ShellOps.EditProjectSettings();
        _pageHeader.SearchRequested += (_, _) => _shell.ShellNavigation.ShowGlobalCommandPalette();
        _pageHeader.BuildContextualActionsRequested += (_, flow) => AddContextualPageActions(flow, _shell.ShellState.CurrentPage);

        _pageHeader.Update(
            PageTitle(_shell.ShellState.CurrentPage),
            BuildBreadcrumbSegments(),
            BuildHeaderProjectContextText());

        header.Controls.Add(_pageHeader);
    }

    internal string PageTitle(NavigationPage page) => NavigationService.Title(page);

    internal string PageTitle(string page)
        => NavigationService.TryFromKey(page, out NavigationPage target)
            ? NavigationService.Title(target)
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
        string ufText = _shell.ShellState.ValorUfClp > 0m
            ? $"UF {_shell.ShellState.ValorUfClp:N0}"
            : _shell.ShellOps.ProjectCurrencyLabel();
        return $"{project}  |  {client}  |  {ufText}  |  {statusText}";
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
                    _shell.ShellState.Services.Itemizado.AddBelow(_shell.ShellState.Session.Itemizado, -1, "NUEVA PARTIDA", "GL");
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
            primary ? Color.White : AppTheme.Navy,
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

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private AppPageHeader? pageHeader;

    private void BuildPageHeader()
    {
        header.Controls.Clear();
        // Hist.: la franja de página fue ocultada (height=0) para ganar espacio en workspace.
        // El componente se construye igual para facilitar re-habilitación futura.
        header.Height = 0;
        header.Visible = false;

        pageHeader = new AppPageHeader();
        pageHeader.NavigationRequested += (_, page) => Navigate(page);
        pageHeader.EditProjectRequested += (_, _) => EditProjectSettings();
        pageHeader.SearchRequested += (_, _) => ShowGlobalCommandPalette();
        pageHeader.BuildContextualActionsRequested += (_, flow) => AddContextualPageActions(flow, currentPage);

        pageHeader.Update(
            PageTitle(currentPage),
            BuildBreadcrumbSegments(),
            BuildHeaderProjectContextText());

        header.Controls.Add(pageHeader);
    }

    private string BuildHeaderProjectContextText()
    {
        string project = ShortLabel(ProjectTitle(), 34);
        string client = string.IsNullOrWhiteSpace(currentClientName)
            ? "Cliente sin nombre"
            : ShortLabel(currentClientName.Trim(), 24);
        string statusText = string.IsNullOrWhiteSpace(currentBudgetStatus) ? "Borrador" : currentBudgetStatus.Trim();
        string ufText = valorUfClp > 0m ? $"UF {valorUfClp:N0}" : ProjectCurrencyLabel();
        return $"{project}  |  {client}  |  {ufText}  |  {statusText}";
    }

    private IReadOnlyList<AppBreadcrumbSegment> BuildBreadcrumbSegments()
    {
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
            "Cubicacion"      => "Cubicación",
            "Buscador"        => "Precios",
            "ListaCompra"     => "Precios > Lista de compra",
            "AuditoriaPrecios"=> "Precios > Auditoría",
            "HojaCosto"       => "Precios > APU",
            "RevisionFinal"   => "Revisión",
            "OrdenesCambio"   => "Ordenes de cambio",
            _                 => PageTitle(page)
        };
    }

    private string BuildBreadcrumbDetail(string page)
    {
        if (string.Equals(page, "Cubicacion", StringComparison.OrdinalIgnoreCase))
        {
            var item = Itemizado.FirstOrDefault(x => string.Equals(x.Id, currentItemId, StringComparison.OrdinalIgnoreCase));
            string itemNumber = item?.Item?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(itemNumber))
                return $"Partida {itemNumber}";
            if (!string.IsNullOrWhiteSpace(currentItemId))
                return $"Partida {currentItemId}";
        }

        if (string.Equals(page, "Plantillas", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(currentTemplate))
            return currentTemplate.Trim();

        if (string.Equals(page, "Buscador", StringComparison.OrdinalIgnoreCase))
            return "Materiales";

        return "";
    }

    private void AddContextualPageActions(FlowLayoutPanel flow, string page)
    {
        switch (page)
        {
            case "Itemizado":
                AddToolbarButton(flow, "Importar", 104, ImportItemizadoFromExcel, primary: true);
                AddToolbarButton(flow, "Nueva", 92, () => { PushUndoPoint("Nueva partida desde toolbar"); services.Itemizado.AddBelow(Itemizado, -1, "NUEVA PARTIDA", "GL"); MarkProjectDirty("itemizado"); }, primary: false);
                break;

            case "Cubicacion":
                AddToolbarGroupSeparator(flow);
                AddToolbarButton(flow, "Acarreo", 92, ShowCopyQtyZoneDialog, primary: false);
                AddToolbarButton(flow, "Reglas", 86, ShowCubicacionRowRulesDialog, primary: false);
                AddToolbarGroupSeparator(flow);
                AddToolbarButton(flow, "Buscar", 84, () => Navigate("Buscador"), primary: false);
                AddToolbarButton(flow, "Base", 76, SeedProfessionalElectricalCatalog, primary: false);
                AddToolbarGroupSeparator(flow);
                AddToolbarMiniCaption(flow, "Ver");
                AddToolbarButton(flow, "Full", 72, ToggleActiveGridFullScreen, primary: false);
                AddToolbarButton(flow, "Memoria", 94, ExportCubicacionReportPdfWithDialog, primary: false);
                break;

            case "CubicacionSC":
                break;

            case "Buscador":
                AddToolbarButton(flow, "Importar", 104, () => Navigate("Buscador"), primary: true);
                AddToolbarButton(flow, "Compra", 92, () => Navigate("ListaCompra"), primary: false);
                AddToolbarButton(flow, "Auditoría", 102, () => Navigate("AuditoriaPrecios"), primary: false);
                break;

            case "HojaCosto":
                AddToolbarButton(flow, "Revisar", 96, () => Navigate("RevisionFinal"), primary: true);
                AddToolbarButton(flow, "Materiales", 104, () => Navigate("Buscador"), primary: false);
                AddToolbarButton(flow, "Dashboard", 108, () => Navigate("Dashboard"), primary: false);
                break;

            case "RevisionFinal":
                AddToolbarButton(flow, "Actualizar", 118, () => { InvalidateFinalReviewCache(); pageRenderers.RenderOrDefault(NavigationPage.RevisionFinal); }, primary: true);
                AddToolbarButton(flow, "Exportar", 98, () => Navigate("Exportar"), primary: false);
                break;

            case "Dashboard":
                AddToolbarButton(flow, "Actualizar KPI", 126, () => { InvalidateFinalReviewCache(); ClearWorkspaceControls(); pageRenderers.RenderOrDefault(NavigationPage.Dashboard); }, primary: true);
                AddToolbarButton(flow, "Revisión", 98, () => Navigate("RevisionFinal"), primary: false);
                break;

            case "Exportar":
                AddToolbarButton(flow, "Excel final", 105, () => RequestExportThroughFinalReview("Excel"), primary: true);
                AddToolbarButton(flow, "PDF oferta", 104, () => RequestExportThroughFinalReview("PDF"), primary: false);
                AddToolbarButton(flow, "Word carta", 108, ExportPresentationLetterDocxWithDialog, primary: false);
                AddToolbarButton(flow, "Memoria PDF", 122, ExportCubicacionReportPdfWithDialog, primary: false);
                AddToolbarButton(flow, "Memoria Excel", 130, ExportCubicacionReportExcelWithDialog, primary: false);
                break;

            case "Proyecto":
            case "Monedas":
                AddToolbarButton(flow, "Editar", 92, EditProjectSettings, primary: true);
                AddToolbarButton(flow, "Prefs", 82, () => Navigate("Preferencias"), primary: false);
                break;

            default:
                AddToolbarButton(flow, "Itemizado", 106, () => Navigate("Itemizado"), primary: true);
                AddToolbarButton(flow, "Cubicar", 92, () => Navigate("Cubicacion"), primary: false);
                break;
        }
    }

    internal string PageTitle(string page)
        => NavigationService.Title(NavigationService.FromKey(page));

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
        var button = ActionButton(text, primary ? AppTheme.Navy : AppTheme.Panel, primary ? Color.White : AppTheme.Navy, width);
        button.Height = AppTheme.Metrics.ButtonHeight;
        button.MinimumSize = new Size(0, AppTheme.Metrics.ButtonHeight);
        button.Margin = AppTheme.Pad(3, 3, 3, 3);
        button.Click += (_, _) => onClick();
        flow.Controls.Add(button);
        return button;
    }
}

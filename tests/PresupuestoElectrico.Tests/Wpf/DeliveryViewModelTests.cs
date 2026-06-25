using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Delivery;
using QubiCostElectrical.Wpf.Infrastructure;
using Xunit;

namespace PresupuestoElectrico.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class DeliveryViewModelTests
{
    public DeliveryViewModelTests()
    {
        WpfAppHost.Initialize();
    }

    [Fact]
    public void InitialState_NoProject_ShowsEmptyState()
    {
        var vm = new DeliveryViewModel(WpfAppHost.Current);

        Assert.False(vm.HasProject);
        Assert.Equal("Sin proyecto abierto.", vm.SummaryText);
        Assert.Equal("Abre un proyecto para preparar la oferta.", vm.DeliverySummaryText);
        Assert.False(vm.PreviewCommand.CanExecute(null));
        Assert.False(vm.DeliverCommand.CanExecute(null));
    }

    [Fact]
    public void CanExport_ReturnsFalse_WhenBlockersPresent()
    {
        var host = WpfAppHost.Current;
        host.Session.NewProject("blockers-test");
        host.Session.CurrentProjectPath = "blockers-test.qce";
        host.Session.ProjectInfo.Nombre = "Proyecto con bloqueos";
        host.Session.ProjectInfo.Cliente = "Cliente A";
        host.Session.Itemizado.Add(new ItemizadoRow { Id = "T1", Item = "1", Descripcion = "Título 1", EsTitulo = true });
        host.Session.Itemizado.Add(new ItemizadoRow { Id = "P1", Item = "1.1", ParentId = "T1", Descripcion = "Partida 1", Unidad = "GL" });
        host.Session.Cubicacion.Add(new CubicacionRow { ItemId = "P1", Codigo = "MAT01", Descripcion = "Material 1", Cantidad = 10m, MatUf = 1m, Unidad = "UN" });

        var vm = new DeliveryViewModel(WpfAppHost.Current);

        Assert.True(vm.HasProject);
        Assert.True(vm.Blockers > 0, $"Expected blockers due to missing APUs, got Blockers={vm.Blockers}");
        Assert.False(vm.PreviewCommand.CanExecute(null));
        Assert.False(vm.DeliverCommand.CanExecute(null));
        Assert.Equal("Revisar antes de exportar", vm.ExportReadinessText);
    }

    [Fact]
    public void CanExport_ReturnsFalse_WhenNoDocumentsSelected()
    {
        var host = WpfAppHost.Current;
        host.Session.NewProject("no-docs-test");
        host.Session.CurrentProjectPath = "no-docs-test.qce";
        host.Session.ProjectInfo.Nombre = "Sin documentos";
        host.Session.Itemizado.Add(new ItemizadoRow { Id = "P1", Item = "1.1", Descripcion = "Partida 1" });
        host.Session.Cubicacion.Add(new CubicacionRow { ItemId = "P1", Codigo = "MAT01", Cantidad = 10m, MatUf = 1m });

        var vm = new DeliveryViewModel(WpfAppHost.Current);

        foreach (var doc in vm.DocumentSelector.Documents)
            doc.IsSelected = false;

        vm.Refresh();

        Assert.False(vm.PreviewCommand.CanExecute(null));
        Assert.False(vm.DeliverCommand.CanExecute(null));
        Assert.Equal("Selecciona al menos un documento para incluir en la entrega.", vm.DeliverySummaryText);
    }

    [Fact]
    public void DocumentSelector_HasSixDocuments_AllSelectedByDefault()
    {
        var selector = new DeliveryDocumentSelectorVm();

        Assert.Equal(6, selector.Documents.Count);
        Assert.All(selector.Documents, d => Assert.True(d.IsSelected));
    }

    [Fact]
    public void DocumentSelector_GetSelectedDocumentIds_ReturnsOnlySelected()
    {
        var selector = new DeliveryDocumentSelectorVm();

        selector.Documents[1].IsSelected = false;
        selector.Documents[3].IsSelected = false;

        var ids = selector.GetSelectedDocumentIds();

        Assert.Equal(4, ids.Length);
        Assert.Contains("OfferPdf", ids);
        Assert.Contains("LetterDocx", ids);
        Assert.Contains("MemoriaPdf", ids);
        Assert.Contains("ReporteCSEC", ids);
    }

    [Fact]
    public void IsBusy_StartsFalse()
    {
        var vm = new DeliveryViewModel(WpfAppHost.Current);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public void Refresh_UpdatesProjectTitleAndClient()
    {
        var host = WpfAppHost.Current;
        host.Session.NewProject("refresh-test");
        host.Session.ProjectInfo.Nombre = "Proyecto actualizado";
        host.Session.ProjectInfo.Cliente = "Cliente B";

        var vm = new DeliveryViewModel(WpfAppHost.Current);

        Assert.Equal("Proyecto actualizado", vm.ProjectTitle);
        Assert.Equal("Cliente B", vm.ClientName);
    }

    [Fact]
    public void ExportResult_ClearResetsState()
    {
        var result = new DeliveryExportResultVm();
        result.SetResults(new[]
        {
            new DeliveryExportResult("OfferPdf", true, "output.pdf")
        });

        Assert.True(result.HasResults);
        Assert.Equal(1, result.SuccessCount);

        result.Clear();

        Assert.False(result.HasResults);
        Assert.Equal(0, result.SuccessCount);
        Assert.Null(result.PreviewFilePath);
    }

    [Fact]
    public void OfferSettings_LoadFromSession_Roundtrips()
    {
        var host = WpfAppHost.Current;
        host.Session.NewProject("settings-test");
        host.Session.OfferPdfSettings.CompanyName = "Mi Empresa SpA";
        host.Session.OfferPdfSettings.ValidityDays = 45;

        var vm = new DeliveryViewModel(WpfAppHost.Current);

        Assert.Equal("Mi Empresa SpA", vm.OfferSettings.CompanyName);
        Assert.Equal(45, vm.OfferSettings.ValidityDays);
    }

    [Fact]
    public void DocumentSelector_SelectionChanged_FiresEvent()
    {
        var selector = new DeliveryDocumentSelectorVm();
        var fired = false;
        selector.SelectionChanged += (_, _) => fired = true;

        selector.Documents[0].IsSelected = false;

        Assert.True(fired);
    }
}

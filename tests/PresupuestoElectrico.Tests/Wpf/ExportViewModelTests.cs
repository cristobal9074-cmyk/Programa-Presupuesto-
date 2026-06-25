using System;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Features.Export;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Navigation;
using QubiCostElectrical.Wpf.Shell;
using Xunit;

namespace PresupuestoElectrico.Tests.Wpf;

[Collection(WpfHostCollectionDefinition.Name)]
public sealed class ExportViewModelTests
{
    public ExportViewModelTests()
    {
        WpfAppHost.Initialize();
    }

    // 1. Construcción — no lanza excepción
    [Fact]
    public void Constructor_DoesNotThrow()
    {
        var ex = Record.Exception(() => new ExportViewModel(WpfAppHost.Current));
        Assert.Null(ex);
    }

    // 2. Todos los comandos de exportación no son nulos
    [Fact]
    public void Constructor_ExportCommands_NotNull()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);

        Assert.NotNull(vm.ExportOfferPdfCommand);
        Assert.NotNull(vm.ExportExcelCommand);
        Assert.NotNull(vm.ExportLetterCommand);
        Assert.NotNull(vm.ExportMemoriaExcelCommand);
        Assert.NotNull(vm.ExportMemoriaPdfCommand);
        Assert.NotNull(vm.ExportScTechnicalReportCommand);
        Assert.NotNull(vm.ExportJsonCommand);
        Assert.NotNull(vm.ExportPackageCommand);
        Assert.NotNull(vm.PreviewOfferCommand);
    }

    // 3. CanExport sin proyecto abierto = false
    [Fact]
    public void CanExport_WithoutProject_IsFalse()
    {
        WpfAppHost.Initialize();
        var vm = new ExportViewModel(WpfAppHost.Current);

        // Sin proyecto abierto los comandos de exportación están deshabilitados
        Assert.False(vm.ExportOfferPdfCommand.CanExecute(null));
        Assert.False(vm.ExportExcelCommand.CanExecute(null));
        Assert.False(vm.ExportLetterCommand.CanExecute(null));
        Assert.False(vm.ExportMemoriaExcelCommand.CanExecute(null));
        Assert.False(vm.ExportMemoriaPdfCommand.CanExecute(null));
        Assert.False(vm.ExportScTechnicalReportCommand.CanExecute(null));
        Assert.False(vm.ExportJsonCommand.CanExecute(null));
        Assert.False(vm.ExportPackageCommand.CanExecute(null));
        Assert.False(vm.PreviewOfferCommand.CanExecute(null));
    }

    // 4. CanExport: el guard usa HasOpenProject — verifica que el WorkspaceService lo reporta correctamente
    [Fact]
    public void CanExport_GuardUsesHasOpenProject()
    {
        WpfAppHost.Initialize();
        var host = WpfAppHost.Current;

        // Sin proyecto: HasOpenProject = false
        host.Session.CurrentProjectPath = "";
        Assert.False(host.ProjectWorkspace.HasOpenProject);

        // Con proyecto: HasOpenProject = true
        host.Session.NewProject("export-guard-test");
        host.Session.CurrentProjectPath = "export-guard-test.qce";
        Assert.True(host.ProjectWorkspace.HasOpenProject);
    }

    // 5. Actions tiene exactamente 8 entradas tras Refresh
    [Fact]
    public void Actions_HasEightEntries()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        Assert.Equal(8, vm.Actions.Count);
    }

    // 6. PackageItems tiene exactamente 7 entradas
    [Fact]
    public void PackageItems_HasSevenEntries()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        Assert.Equal(7, vm.PackageItems.Count);
    }

    // 7. ScopeModes tiene exactamente 3 modos
    [Fact]
    public void ScopeModes_HasThreeEntries()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        Assert.Equal(3, vm.ScopeModes.Count);
        Assert.Contains("Completo", vm.ScopeModes);
        Assert.Contains("Partida", vm.ScopeModes);
        Assert.Contains("Área", vm.ScopeModes);
    }

    // 8. Sin proyecto abierto — SummaryText indica sin proyecto
    [Fact]
    public void SummaryText_WithoutProject_IndicatesNoProject()
    {
        WpfAppHost.Initialize();
        var vm = new ExportViewModel(WpfAppHost.Current);

        Assert.Contains("Sin proyecto", vm.SummaryText, StringComparison.OrdinalIgnoreCase);
    }

    // 9. SummaryText sin proyecto indica estado sin proyecto
    [Fact]
    public void SummaryText_WithoutProject_IsDefaultMessage()
    {
        WpfAppHost.Initialize();
        var vm = new ExportViewModel(WpfAppHost.Current);

        // Sin proyecto: "Sin proyecto abierto."
        Assert.Equal("Sin proyecto abierto.", vm.SummaryText);
    }

    [Fact]
    public void PreviewStatusText_WithoutProject_ExplainsPreviewIsBlocked()
    {
        WpfAppHost.Initialize();
        var vm = new ExportViewModel(WpfAppHost.Current);

        Assert.Contains("Abre un proyecto", vm.PreviewStatusText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Sin vista previa generada.", vm.PreviewFileText);
    }

    // 10. ProjectTitle refleja info del proyecto
    [Fact]
    public void ProjectTitle_WithProject_ReflectsProjectName()
    {
        WpfAppHost.Initialize();
        var host = WpfAppHost.Current;
        host.Session.NewProject("export-title-test");
        host.Session.ProjectInfo.Nombre = "Edificio Torres del Mar";

        var vm = new ExportViewModel(WpfAppHost.Current);
        vm.Refresh();

        Assert.Equal("Edificio Torres del Mar", vm.ProjectTitle);
    }

    // 11. ClientName refleja info del proyecto
    [Fact]
    public void ClientName_WithProject_ReflectsClientName()
    {
        WpfAppHost.Initialize();
        var host = WpfAppHost.Current;
        host.Session.NewProject("export-client-test");
        host.Session.ProjectInfo.Cliente = "Inmobiliaria Ejemplo";

        var vm = new ExportViewModel(WpfAppHost.Current);
        vm.Refresh();

        Assert.Equal("Inmobiliaria Ejemplo", vm.ClientName);
    }

    // 12. SelectedScopeMode por defecto es Completo
    [Fact]
    public void SelectedScopeMode_Default_IsCompleto()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        Assert.Equal("Completo", vm.SelectedScopeMode);
    }

    // 13. IsPartidaScope false por defecto
    [Fact]
    public void IsPartidaScope_Default_IsFalse()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        Assert.False(vm.IsPartidaScope);
    }

    // 14. IsAreaScope false por defecto
    [Fact]
    public void IsAreaScope_Default_IsFalse()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        Assert.False(vm.IsAreaScope);
    }

    // 15. Cambiar scope a Partida actualiza IsPartidaScope
    [Fact]
    public void SelectedScopeMode_SetPartida_UpdatesIsPartidaScope()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        vm.SelectedScopeMode = "Partida";

        Assert.True(vm.IsPartidaScope);
        Assert.False(vm.IsAreaScope);
    }

    // 16. Cambiar scope a Área actualiza IsAreaScope
    [Fact]
    public void SelectedScopeMode_SetArea_UpdatesIsAreaScope()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        vm.SelectedScopeMode = "Área";

        Assert.True(vm.IsAreaScope);
        Assert.False(vm.IsPartidaScope);
    }

    // 17. ExportScopeSummaryText Completo — texto por defecto
    [Fact]
    public void ExportScopeSummaryText_Completo_ContainsCompleto()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        vm.SelectedScopeMode = "Completo";

        Assert.Contains("completa", vm.ExportScopeSummaryText, StringComparison.OrdinalIgnoreCase);
    }

    // 18. ExportScopeSummaryText Partida sin selección — pide seleccionar
    [Fact]
    public void ExportScopeSummaryText_Partida_NoSelection_AsksToSelect()
    {
        WpfAppHost.Initialize();
        var vm = new ExportViewModel(WpfAppHost.Current);
        vm.SelectedScopeMode = "Partida";
        vm.SelectedPartida = null;

        Assert.Contains("partida", vm.ExportScopeSummaryText, StringComparison.OrdinalIgnoreCase);
    }

    // 19. ExportScopeSummaryText Área sin selección — pide seleccionar
    [Fact]
    public void ExportScopeSummaryText_Area_NoSelection_AsksToSelect()
    {
        WpfAppHost.Initialize();
        var vm = new ExportViewModel(WpfAppHost.Current);
        vm.SelectedScopeMode = "Área";
        vm.SelectedArea = "";

        Assert.Contains("área", vm.ExportScopeSummaryText, StringComparison.OrdinalIgnoreCase);
    }

    // 20. ExportActionVm — propiedades expuestas correctamente
    [Fact]
    public void ExportActionVm_ExposesProperties()
    {
        var cmd = new RelayCommand(() => { });
        var action = new ExportActionVm("Mi acción", "Descripción larga", "Exportar PDF", cmd, true);

        Assert.Equal("Mi acción", action.Title);
        Assert.Equal("Descripción larga", action.Description);
        Assert.Equal("Exportar PDF", action.ButtonText);
        Assert.True(action.Primary);
        Assert.Equal("PDF", action.IconText);
    }

    // 21. ExportActionVm — ícono derivado del texto del botón
    [Fact]
    public void ExportActionVm_IconText_DerivedFromButtonText()
    {
        var cmd = new RelayCommand(() => { });

        var pdf = new ExportActionVm("T", "D", "Exportar PDF", cmd);
        var xls = new ExportActionVm("T", "D", "Exportar Excel", cmd);
        var doc = new ExportActionVm("T", "D", "Exportar DOCX", cmd);
        var zip = new ExportActionVm("T", "D", "Crear ZIP", cmd);

        Assert.Equal("PDF", pdf.IconText);
        Assert.Equal("XLS", xls.IconText);
        Assert.Equal("DOC", doc.IconText);
        Assert.Equal("ZIP", zip.IconText);
    }

    // 22. ExportPackageItemVm — propiedades expuestas correctamente
    [Fact]
    public void ExportPackageItemVm_ExposesProperties()
    {
        var item = new ExportPackageItemVm("PDF de oferta", "Documento principal");

        Assert.Equal("PDF de oferta", item.Title);
        Assert.Equal("Documento principal", item.Description);
    }

    // 23. Refresh es idempotente — no lanza excepción
    [Fact]
    public void Refresh_CalledTwice_DoesNotThrow()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        var ex = Record.Exception(() => { vm.Refresh(); vm.Refresh(); });
        Assert.Null(ex);
    }

    // 24. Refresh repuebla Actions (no acumula)
    [Fact]
    public void Refresh_DoesNotAccumulateActions()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);
        int first = vm.Actions.Count;
        vm.Refresh();
        Assert.Equal(first, vm.Actions.Count);
    }

    // 25. StateText por defecto es Borrador
    [Fact]
    public void StateText_Default_IsBorrador()
    {
        WpfAppHost.Initialize();
        var vm = new ExportViewModel(WpfAppHost.Current);

        Assert.Equal("Borrador", vm.StateText);
    }

    // 26. Export registrado en ShellRouteCatalog con grupo Entrega
    [Fact]
    public void Export_RegisteredInShellRouteCatalog()
    {
        var info = ShellRouteCatalog.Get(ShellRoute.Export);
        Assert.Equal("Entrega", info.Group);
        Assert.Contains("exportación", info.Title, StringComparison.OrdinalIgnoreCase);
    }

    // 27. Sin referencias a System.Windows.Forms ni a WinForms legacy
    [Fact]
    public void ExportViewModel_HasNoWinFormsReference()
    {
        var type = typeof(ExportViewModel);
        var referencedAssemblies = type.Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(referencedAssemblies, a =>
            a.Name != null &&
            (a.Name.Contains("System.Windows.Forms", StringComparison.OrdinalIgnoreCase) ||
             a.Name.Contains("PresupuestoElectrico.WinForms", StringComparison.OrdinalIgnoreCase)));
    }

    // 28. CorporateThemeText y ReportTemplateText no son nulos
    [Fact]
    public void CorporateThemeText_And_ReportTemplateText_AreNotNull()
    {
        var vm = new ExportViewModel(WpfAppHost.Current);

        Assert.NotNull(vm.CorporateThemeText);
        Assert.NotNull(vm.ReportTemplateText);
        Assert.NotEmpty(vm.CorporateThemeText);
        Assert.NotEmpty(vm.ReportTemplateText);
    }
}

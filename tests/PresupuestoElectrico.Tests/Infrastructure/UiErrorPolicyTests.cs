using System.IO;
using Xunit;

namespace PresupuestoElectrico.Tests.Infrastructure;

public sealed class UiErrorPolicyTests
{
    [Fact]
    public void ShouldNotifyUser_CosmeticContextWithShowUser_DoesNotNotify()
    {
        var ex = new InvalidOperationException("layout glitch");

        Assert.False(UiErrorPolicy.ShouldNotifyUser(ex, "Ajuste visual de cubicaciÃ³n", showUser: true));
    }

    [Fact]
    public void ShouldNotifyUser_UserAction_ShowsToast()
    {
        var ex = new InvalidOperationException("fallÃ³ importaciÃ³n");

        Assert.True(UiErrorPolicy.ShouldNotifyUser(ex, "Importar plantillas", showUser: true));
    }

    [Fact]
    public void ShouldForceNotify_FileInUse_EvenWhenShowUserFalse()
    {
        var ex = new IOException("sharing violation");

        Assert.True(UiErrorPolicy.ShouldNotifyUser(ex, "Autoguardado temporal", showUser: false));
    }

    [Fact]
    public void ShouldForceNotify_ProjectOperationException_Always()
    {
        var ex = new ProjectOperationException(ProjectOperationKind.ExcelImport, "Archivo invÃ¡lido");

        Assert.True(UiErrorPolicy.ShouldNotifyUser(ex, "Ajuste visual", showUser: false));
    }
}

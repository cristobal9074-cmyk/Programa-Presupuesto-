using System.IO;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class UiErrorPolicyTests
{
    [Fact]
    public void ShouldNotifyUser_CosmeticContextWithShowUser_DoesNotNotify()
    {
        var ex = new InvalidOperationException("layout glitch");

        Assert.False(UiErrorPolicy.ShouldNotifyUser(ex, "Ajuste visual de cubicación", showUser: true));
    }

    [Fact]
    public void ShouldNotifyUser_UserAction_ShowsToast()
    {
        var ex = new InvalidOperationException("falló importación");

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
        var ex = new ProjectOperationException(ProjectOperationKind.ExcelImport, "Archivo inválido");

        Assert.True(UiErrorPolicy.ShouldNotifyUser(ex, "Ajuste visual", showUser: false));
    }
}

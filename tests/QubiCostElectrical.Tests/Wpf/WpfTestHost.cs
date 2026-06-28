using QubiCostElectrical;
using QubiCostElectrical.Wpf.Auth;
using QubiCostElectrical.Wpf.Infrastructure;

namespace QubiCostElectrical.Tests.Wpf;

/// <summary>
/// Bootstrap del host WPF para pruebas unitarias (sesión admin, sin login UI).
/// </summary>
public static class WpfTestHost
{
    public static void EnsureInitialized()
    {
        WpfAppHost.Initialize();
        SessionManager.SetSession(new UserSession
        {
            Account = new UserAccount
            {
                DisplayName = "Pruebas unitarias",
                Email = "test@qubicost.local",
                Role = UserRole.Admin,
                IsActive = true
            }
        });
    }
}

public sealed class WpfHostFixture
{
    public WpfHostFixture() => WpfTestHost.EnsureInitialized();
}

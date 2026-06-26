using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Auth;

public static class SessionManager
{
    private static UserSession? _current;

    public static UserSession? Current
    {
        get => _current;
        private set
        {
            _current = value;
            CurrentChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    public static bool IsLoggedIn => _current?.IsValid == true;

    public static string UserDisplayName => _current?.DisplayName ?? "";
    public static string UserInitials => _current?.Initials ?? "US";
    public static string UserEmail => _current?.Email ?? "";

    public static event EventHandler? CurrentChanged;

    public static void SetSession(UserSession session)
    {
        Current = session;
    }

    public static void ClearSession()
    {
        Current = null;
    }
}

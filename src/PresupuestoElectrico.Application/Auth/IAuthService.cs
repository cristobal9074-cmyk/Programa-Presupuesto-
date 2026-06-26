namespace PresupuestoElectrico;

public enum AuthError
{
    InvalidCredentials,
    AccountLocked,
    AccountInactive,
    PinTooShort,
    UserNotFound,
    SessionExpired,
    TokenInvalid
}

public interface IAuthService
{
    Task<Result<UserSession, AuthError>> LoginAsync(string email, string pin, bool remember);
    void Logout();
    Task<UserSession?> TryRestoreSessionAsync();
    bool IsFirstUser();
    Task<Result<UserSession, AuthError>> CreateFirstUserAsync(string email, string pin, string displayName);
}

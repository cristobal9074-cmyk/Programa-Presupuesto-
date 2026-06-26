using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PresupuestoElectrico;

public sealed class AuthService : IAuthService, IDisposable
{
    private readonly SqliteAuthStore _store;
    private UserSession? _currentSession;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private static readonly TimeSpan TokenExpiration = TimeSpan.FromDays(30);

    private string SessionTokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PresupuestoElectricoPRO",
        ".session_token");

    public AuthService()
    {
        _store = new SqliteAuthStore();
    }

    internal AuthService(SqliteAuthStore store)
    {
        _store = store;
    }

    public Task<Result<UserSession, AuthError>> LoginAsync(string email, string pin, bool remember)
    {
        var user = _store.FindByEmail(email);
        if (user == null)
            return Task.FromResult(Result<UserSession, AuthError>.Failure(AuthError.UserNotFound));

        if (!user.IsActive)
            return Task.FromResult(Result<UserSession, AuthError>.Failure(AuthError.AccountInactive));

        if (user.LockedUntil.HasValue && user.LockedUntil.Value > AppClock.Now)
            return Task.FromResult(Result<UserSession, AuthError>.Failure(AuthError.AccountLocked));

        if (!PinHasher.Verify(pin, user.PinHash))
        {
            _store.RecordFailedAttempt(email);
            return Task.FromResult(Result<UserSession, AuthError>.Failure(AuthError.InvalidCredentials));
        }

        _store.ResetFailedAttempts(email);
        _store.UpdateLastLogin(email);

        user.LastLoginAt = AppClock.Now;
        user.FailedAttempts = 0;
        user.LockedUntil = null;

        var session = new UserSession { Account = user };
        _currentSession = session;

        if (remember)
            PersistSessionToken(session);

        return Task.FromResult(Result<UserSession, AuthError>.Success(session));
    }

    public void Logout()
    {
        _currentSession = null;
        DeleteSessionToken();
    }

    public Task<UserSession?> TryRestoreSessionAsync()
    {
        try
        {
            var tokenPath = SessionTokenPath;
            if (!File.Exists(tokenPath))
                return Task.FromResult<UserSession?>(null);

            var encrypted = File.ReadAllBytes(tokenPath);
            var json = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);

            var tokenData = JsonSerializer.Deserialize<SessionTokenData>(json, JsonOpts);
            if (tokenData == null)
            {
                DeleteSessionToken();
                return Task.FromResult<UserSession?>(null);
            }

            if (AppClock.Now > tokenData.ExpiresAt)
            {
                DeleteSessionToken();
                return Task.FromResult<UserSession?>(null);
            }

            var user = _store.FindByEmail(tokenData.Email);
            if (user == null || !user.IsActive)
            {
                DeleteSessionToken();
                return Task.FromResult<UserSession?>(null);
            }

            var session = new UserSession { Account = user };
            _currentSession = session;
            return Task.FromResult<UserSession?>(session);
        }
        catch
        {
            DeleteSessionToken();
            return Task.FromResult<UserSession?>(null);
        }
    }

    public bool IsFirstUser()
    {
        return !_store.AnyUsersExist();
    }

    public Task<Result<UserSession, AuthError>> CreateFirstUserAsync(string email, string pin, string displayName)
    {
        if (!IsFirstUser())
            return Task.FromResult(Result<UserSession, AuthError>.Failure(AuthError.TokenInvalid));

        if (pin.Length < 4 || pin.Length > 6)
            return Task.FromResult(Result<UserSession, AuthError>.Failure(AuthError.PinTooShort));

        var user = new UserAccount
        {
            Email = email,
            PinHash = PinHasher.Hash(pin),
            DisplayName = displayName,
            Role = UserRole.Admin
        };

        _store.CreateUser(user);

        var session = new UserSession { Account = user };
        _currentSession = session;
        return Task.FromResult(Result<UserSession, AuthError>.Success(session));
    }

    private void PersistSessionToken(UserSession session)
    {
        try
        {
            var data = new SessionTokenData
            {
                Email = session.Email,
                ExpiresAt = AppClock.Now.Add(TokenExpiration)
            };

            var json = JsonSerializer.Serialize(data, JsonOpts);
            var encrypted = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(json),
                null,
                DataProtectionScope.CurrentUser);

            var dir = Path.GetDirectoryName(SessionTokenPath)!;
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(SessionTokenPath, encrypted);
        }
        catch
        {
        }
    }

    private void DeleteSessionToken()
    {
        try
        {
            if (File.Exists(SessionTokenPath))
                File.Delete(SessionTokenPath);
        }
        catch
        {
        }
    }

    private sealed class SessionTokenData
    {
        public string Email { get; set; } = "";
        public DateTime ExpiresAt { get; set; }
    }

    public void Dispose()
    {
        _store.Dispose();
    }
}

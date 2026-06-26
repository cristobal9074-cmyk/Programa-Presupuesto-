using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public sealed class SqliteAuthStore : IDisposable
{
    private readonly string _connectionString;

    public SqliteAuthStore()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PresupuestoElectricoPRO");
        Directory.CreateDirectory(folder);
        _connectionString = $"Data Source={Path.Combine(folder, "auth.db")}";
        EnsureSchema();
    }

    internal SqliteAuthStore(string connectionString)
    {
        _connectionString = connectionString;
        EnsureSchema();
    }

    private void EnsureSchema()
    {
        using var conn = CreateConnection();
        SqliteStoreHelpers.Execute(conn, null, @"
            CREATE TABLE IF NOT EXISTS users (
                id TEXT PRIMARY KEY,
                email TEXT NOT NULL UNIQUE,
                pin_hash TEXT NOT NULL,
                display_name TEXT NOT NULL,
                role TEXT NOT NULL DEFAULT 'Estimator',
                is_active INTEGER NOT NULL DEFAULT 1,
                created_at TEXT NOT NULL,
                last_login_at TEXT,
                failed_attempts INTEGER NOT NULL DEFAULT 0,
                locked_until TEXT
            )");
    }

    public UserAccount? FindByEmail(string email)
    {
        using var conn = CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, email, pin_hash, display_name, role, is_active, created_at, last_login_at, failed_attempts, locked_until FROM users WHERE email = @email";
        cmd.Parameters.AddWithValue("@email", email);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        return MapUser(reader);
    }

    public bool AnyUsersExist()
    {
        using var conn = CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM users";
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    public void CreateUser(UserAccount user)
    {
        using var conn = CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO users (id, email, pin_hash, display_name, role, is_active, created_at)
            VALUES (@id, @email, @pin_hash, @display_name, @role, @is_active, @created_at)";
        cmd.Parameters.AddWithValue("@id", user.Id.ToString());
        cmd.Parameters.AddWithValue("@email", user.Email);
        cmd.Parameters.AddWithValue("@pin_hash", user.PinHash);
        cmd.Parameters.AddWithValue("@display_name", user.DisplayName);
        cmd.Parameters.AddWithValue("@role", user.Role.ToString());
        cmd.Parameters.AddWithValue("@is_active", user.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("@created_at", user.CreatedAt.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public void RecordFailedAttempt(string email)
    {
        using var conn = CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE users
            SET failed_attempts = failed_attempts + 1,
                locked_until = CASE WHEN failed_attempts + 1 >= 5 THEN datetime('now', '+15 minutes') ELSE locked_until END
            WHERE email = @email";
        cmd.Parameters.AddWithValue("@email", email);
        cmd.ExecuteNonQuery();
    }

    public void ResetFailedAttempts(string email)
    {
        using var conn = CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE users SET failed_attempts = 0, locked_until = NULL WHERE email = @email";
        cmd.Parameters.AddWithValue("@email", email);
        cmd.ExecuteNonQuery();
    }

    public void UpdateLastLogin(string email)
    {
        using var conn = CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE users SET last_login_at = @now WHERE email = @email";
        cmd.Parameters.AddWithValue("@now", AppClock.Now.ToString("O"));
        cmd.Parameters.AddWithValue("@email", email);
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection CreateConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private static UserAccount MapUser(SqliteDataReader reader)
    {
        var lockedUntilStr = reader["locked_until"] as string;
        return new UserAccount
        {
            Id = Guid.Parse(reader["id"].ToString()!),
            Email = reader["email"].ToString()!,
            PinHash = reader["pin_hash"].ToString()!,
            DisplayName = reader["display_name"].ToString()!,
            Role = Enum.Parse<UserRole>(reader["role"].ToString()!),
            IsActive = Convert.ToInt32(reader["is_active"]) == 1,
            CreatedAt = DateTime.Parse(reader["created_at"].ToString()!),
            LastLoginAt = reader["last_login_at"] is string lastLogin ? DateTime.Parse(lastLogin) : null,
            FailedAttempts = Convert.ToInt32(reader["failed_attempts"]),
            LockedUntil = lockedUntilStr is { Length: > 0 } ? DateTime.Parse(lockedUntilStr) : null
        };
    }

    public void Dispose()
    {
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public sealed class ClientCrmRow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Nombre { get; set; } = "";
    public string Rut { get; set; } = "";
    public string Contacto { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Email { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string Notas { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class ClientCrmStatsRow
{
    public string ClientId { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Rut { get; set; } = "";
    public string Contacto { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Email { get; set; } = "";
    public int Proyectos { get; set; }
    public int Aprobados { get; set; }
    public decimal TasaAprobacionPct { get; set; }
    public decimal ValorTotalUf { get; set; }
    public DateTime LastProjectAt { get; set; } = DateTime.MinValue;
}

/// <summary>
/// CRM mínimo global de clientes.
/// Se guarda fuera del .pepro en %LOCALAPPDATA%\PresupuestoElectricoPRO\crm_clientes.db.
/// </summary>
public static class ClientCrmStore
{
    private const int LatestSchemaVersion = 2;

    public static string DatabasePath
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(root, "PresupuestoElectricoPRO", "crm_clientes.db");
        }
    }

    public static IReadOnlyList<ClientCrmRow> GetClients()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT id, nombre, rut, contacto, telefono, email, direccion, notas, created_at, updated_at
            FROM clients
            ORDER BY nombre COLLATE NOCASE;
            """;

        using var reader = cmd.ExecuteReader();
        var list = new List<ClientCrmRow>();
        while (reader.Read())
        {
        list.Add(new ClientCrmRow
            {
                Id = ReadText(reader, 0),
                Nombre = ReadText(reader, 1),
                Rut = CrmDataProtector.Unprotect(ReadText(reader, 2)),
                Contacto = CrmDataProtector.Unprotect(ReadText(reader, 3)),
                Telefono = CrmDataProtector.Unprotect(ReadText(reader, 4)),
                Email = CrmDataProtector.Unprotect(ReadText(reader, 5)),
                Direccion = CrmDataProtector.Unprotect(ReadText(reader, 6)),
                Notas = CrmDataProtector.Unprotect(ReadText(reader, 7)),
                CreatedAt = ReadDate(reader, 8),
                UpdatedAt = ReadDate(reader, 9),
            });
        }
        return list;
    }

    public static IReadOnlyList<string> GetClientNames()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT nombre FROM clients ORDER BY nombre COLLATE NOCASE;";
        using var reader = cmd.ExecuteReader();
        var list = new List<string>();
        while (reader.Read())
        {
            string name = ReadText(reader, 0);
            if (!string.IsNullOrWhiteSpace(name)) list.Add(name);
        }
        return list;
    }

    public static ClientCrmRow? FindClientByName(string name)
    {
        string clean = CleanName(name);
        if (string.IsNullOrWhiteSpace(clean)) return null;

        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT id, nombre, rut, contacto, telefono, email, direccion, notas, created_at, updated_at
            FROM clients
            WHERE normalized_name = $normalized
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$normalized", NormalizeName(clean));
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        return new ClientCrmRow
        {
            Id = ReadText(reader, 0),
            Nombre = ReadText(reader, 1),
            Rut = CrmDataProtector.Unprotect(ReadText(reader, 2)),
            Contacto = CrmDataProtector.Unprotect(ReadText(reader, 3)),
            Telefono = CrmDataProtector.Unprotect(ReadText(reader, 4)),
            Email = CrmDataProtector.Unprotect(ReadText(reader, 5)),
            Direccion = CrmDataProtector.Unprotect(ReadText(reader, 6)),
            Notas = CrmDataProtector.Unprotect(ReadText(reader, 7)),
            CreatedAt = ReadDate(reader, 8),
            UpdatedAt = ReadDate(reader, 9),
        };
    }

    public static string UpsertClient(ClientCrmRow client)
    {
        if (client == null) throw new ArgumentNullException(nameof(client));
        string name = CleanName(client.Nombre);
        if (string.IsNullOrWhiteSpace(name) || name.Equals("Cliente sin nombre", StringComparison.OrdinalIgnoreCase))
            return "";

        string normalized = NormalizeName(name);
        string now = DateTime.UtcNow.ToString("O");
        using var cn = Open();

        string existingId = "";
        using (var find = cn.CreateCommand())
        {
            find.CommandText = "SELECT id FROM clients WHERE normalized_name = $normalized LIMIT 1;";
            find.Parameters.AddWithValue("$normalized", normalized);
            existingId = Convert.ToString(find.ExecuteScalar(), CultureInfo.InvariantCulture) ?? "";
        }

        if (string.IsNullOrWhiteSpace(existingId))
        {
            string id = string.IsNullOrWhiteSpace(client.Id) ? Guid.NewGuid().ToString("N") : client.Id;
            using var insert = cn.CreateCommand();
            insert.CommandText = """
                INSERT INTO clients (id, nombre, normalized_name, rut, contacto, telefono, email, direccion, notas, created_at, updated_at)
                VALUES ($id, $nombre, $normalized, $rut, $contacto, $telefono, $email, $direccion, $notas, $created, $updated);
                """;
            insert.Parameters.AddWithValue("$id", id);
            insert.Parameters.AddWithValue("$nombre", name);
            insert.Parameters.AddWithValue("$normalized", normalized);
            insert.Parameters.AddWithValue("$rut", CrmDataProtector.Protect(Trim(client.Rut)));
            insert.Parameters.AddWithValue("$contacto", CrmDataProtector.Protect(Trim(client.Contacto)));
            insert.Parameters.AddWithValue("$telefono", CrmDataProtector.Protect(Trim(client.Telefono)));
            insert.Parameters.AddWithValue("$email", CrmDataProtector.Protect(Trim(client.Email)));
            insert.Parameters.AddWithValue("$direccion", CrmDataProtector.Protect(Trim(client.Direccion)));
            insert.Parameters.AddWithValue("$notas", CrmDataProtector.Protect(Trim(client.Notas)));
            insert.Parameters.AddWithValue("$created", now);
            insert.Parameters.AddWithValue("$updated", now);
            insert.ExecuteNonQuery();
            return id;
        }
        else
        {
            using var update = cn.CreateCommand();
            update.CommandText = """
                UPDATE clients
                SET nombre = $nombre,
                    rut = CASE WHEN $rut <> '' THEN $rut ELSE rut END,
                    contacto = CASE WHEN $contacto <> '' THEN $contacto ELSE contacto END,
                    telefono = CASE WHEN $telefono <> '' THEN $telefono ELSE telefono END,
                    email = CASE WHEN $email <> '' THEN $email ELSE email END,
                    direccion = CASE WHEN $direccion <> '' THEN $direccion ELSE direccion END,
                    notas = CASE WHEN $notas <> '' THEN $notas ELSE notas END,
                    updated_at = $updated
                WHERE id = $id;
                """;
            update.Parameters.AddWithValue("$id", existingId);
            update.Parameters.AddWithValue("$nombre", name);
            update.Parameters.AddWithValue("$rut", CrmDataProtector.Protect(Trim(client.Rut)));
            update.Parameters.AddWithValue("$contacto", CrmDataProtector.Protect(Trim(client.Contacto)));
            update.Parameters.AddWithValue("$telefono", CrmDataProtector.Protect(Trim(client.Telefono)));
            update.Parameters.AddWithValue("$email", CrmDataProtector.Protect(Trim(client.Email)));
            update.Parameters.AddWithValue("$direccion", CrmDataProtector.Protect(Trim(client.Direccion)));
            update.Parameters.AddWithValue("$notas", CrmDataProtector.Protect(Trim(client.Notas)));
            update.Parameters.AddWithValue("$updated", now);
            update.ExecuteNonQuery();
            return existingId;
        }
    }

    public static string UpsertClientName(string name)
    {
        return UpsertClient(new ClientCrmRow { Nombre = name });
    }

    public static void UpsertProjectSnapshot(string clientName, string projectPath, string projectName, string status, decimal totalVentaUf, DateTime modifiedAt)
    {
        string clientId = UpsertClientName(clientName);
        if (string.IsNullOrWhiteSpace(clientId)) return;

        string safeProjectName = string.IsNullOrWhiteSpace(projectName) ? "Proyecto sin nombre" : projectName.Trim();
        string safeStatus = string.IsNullOrWhiteSpace(status) ? "Borrador" : status.Trim();
        string safePath = (projectPath ?? "").Trim();
        string projectKey = !string.IsNullOrWhiteSpace(safePath)
            ? NormalizeName(safePath)
            : "sin_ruta_" + NormalizeName(safeProjectName);
        string id = Guid.NewGuid().ToString("N");
        string now = DateTime.UtcNow.ToString("O");

        using var cn = Open();
        if (!string.IsNullOrWhiteSpace(safePath))
        {
            using var cleanup = cn.CreateCommand();
            cleanup.CommandText = "DELETE FROM client_projects WHERE client_id = $client_id AND project_key = $draft_key;";
            cleanup.Parameters.AddWithValue("$client_id", clientId);
            cleanup.Parameters.AddWithValue("$draft_key", "sin_ruta_" + NormalizeName(safeProjectName));
            cleanup.ExecuteNonQuery();
        }

        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO client_projects
                (id, client_id, project_key, project_path, project_name, status, total_venta_uf, modified_at, updated_at)
            VALUES
                ($id, $client_id, $project_key, $project_path, $project_name, $status, $total_venta_uf, $modified_at, $updated_at)
            ON CONFLICT(project_key) DO UPDATE SET
                client_id = excluded.client_id,
                project_path = excluded.project_path,
                project_name = excluded.project_name,
                status = excluded.status,
                total_venta_uf = excluded.total_venta_uf,
                modified_at = excluded.modified_at,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$client_id", clientId);
        cmd.Parameters.AddWithValue("$project_key", projectKey);
        cmd.Parameters.AddWithValue("$project_path", safePath);
        cmd.Parameters.AddWithValue("$project_name", safeProjectName);
        cmd.Parameters.AddWithValue("$status", safeStatus);
        cmd.Parameters.AddWithValue("$total_venta_uf", (double)totalVentaUf);
        cmd.Parameters.AddWithValue("$modified_at", modifiedAt.ToUniversalTime().ToString("O"));
        cmd.Parameters.AddWithValue("$updated_at", now);
        cmd.ExecuteNonQuery();
    }

    public static IReadOnlyList<ClientCrmStatsRow> GetClientStats()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT
                c.id,
                c.nombre,
                c.rut,
                c.contacto,
                c.telefono,
                c.email,
                COUNT(p.id) AS proyectos,
                SUM(CASE WHEN lower(p.status) LIKE '%aprob%' THEN 1 ELSE 0 END) AS aprobados,
                COALESCE(SUM(p.total_venta_uf), 0) AS valor_total_uf,
                COALESCE(MAX(p.modified_at), '') AS last_project_at
            FROM clients c
            LEFT JOIN client_projects p ON p.client_id = c.id
            GROUP BY c.id, c.nombre, c.rut, c.contacto, c.telefono, c.email
            ORDER BY c.nombre COLLATE NOCASE;
            """;

        using var reader = cmd.ExecuteReader();
        var list = new List<ClientCrmStatsRow>();
        while (reader.Read())
        {
            int proyectos = ReadInt(reader, 6);
            int aprobados = ReadInt(reader, 7);
            list.Add(new ClientCrmStatsRow
            {
                ClientId = ReadText(reader, 0),
                Nombre = ReadText(reader, 1),
                Rut = CrmDataProtector.Unprotect(ReadText(reader, 2)),
                Contacto = CrmDataProtector.Unprotect(ReadText(reader, 3)),
                Telefono = CrmDataProtector.Unprotect(ReadText(reader, 4)),
                Email = CrmDataProtector.Unprotect(ReadText(reader, 5)),
                Proyectos = proyectos,
                Aprobados = aprobados,
                TasaAprobacionPct = proyectos > 0 ? (decimal)aprobados / proyectos * 100m : 0m,
                ValorTotalUf = ReadDecimal(reader, 8),
                LastProjectAt = ReadDate(reader, 9),
            });
        }
        return list;
    }

    public static IReadOnlyList<(string ProjectName, string Status, decimal TotalVentaUf, DateTime ModifiedAt, string ProjectPath)> GetProjectsForClient(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId)) return Array.Empty<(string, string, decimal, DateTime, string)>();
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT project_name, status, total_venta_uf, modified_at, project_path
            FROM client_projects
            WHERE client_id = $client_id
            ORDER BY modified_at DESC;
            """;
        cmd.Parameters.AddWithValue("$client_id", clientId);
        using var reader = cmd.ExecuteReader();
        var list = new List<(string ProjectName, string Status, decimal TotalVentaUf, DateTime ModifiedAt, string ProjectPath)>();
        while (reader.Read())
        {
            list.Add((ReadText(reader, 0), ReadText(reader, 1), ReadDecimal(reader, 2), ReadDate(reader, 3), ReadText(reader, 4)));
        }
        return list;
    }

    public static void DeleteClient(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId)) return;
        using var cn = Open();
        using var tx = cn.BeginTransaction();
        try
        {
            using (var p = cn.CreateCommand())
            {
                p.Transaction = tx;
                p.CommandText = "DELETE FROM client_projects WHERE client_id = $id;";
                p.Parameters.AddWithValue("$id", clientId);
                p.ExecuteNonQuery();
            }
            using (var c = cn.CreateCommand())
            {
                c.Transaction = tx;
                c.CommandText = "DELETE FROM clients WHERE id = $id;";
                c.Parameters.AddWithValue("$id", clientId);
                c.ExecuteNonQuery();
            }
            tx.Commit();
        }
        catch (Exception ex)
        {
            AppLog.Error("CRM", $"Falló el borrado del cliente '{clientId}'; se revierte la transacción", ex);
            tx.Rollback();
            throw;
        }
    }

    private static SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var cn = new SqliteConnection($"Data Source={DatabasePath}");
        cn.Open();
        EnsureSchema(cn);
        return cn;
    }

    private static void EnsureSchema(SqliteConnection cn)
    {
        using var pragma = cn.CreateCommand();
        pragma.CommandText = "PRAGMA user_version;";
        int version = Convert.ToInt32(pragma.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (version > LatestSchemaVersion)
            return;

        using var tx = cn.BeginTransaction();
        try
        {
            Execute(cn, tx, SchemaV1);
            if (version < 2)
            {
                MigrateToEncryption(cn, tx);
                Execute(cn, tx, "PRAGMA user_version = 2;");
            }
            else
            {
                Execute(cn, tx, $"PRAGMA user_version = {LatestSchemaVersion};");
            }
            tx.Commit();
        }
        catch (Exception ex)
        {
            AppLog.Critical("CRM", "Falló la creación/migración del esquema de la base CRM; se revierte la transacción", ex);
            tx.Rollback();
            throw;
        }
    }

    private const string SchemaV1 = """
        CREATE TABLE IF NOT EXISTS clients (
            id TEXT PRIMARY KEY,
            nombre TEXT NOT NULL,
            normalized_name TEXT NOT NULL UNIQUE,
            rut TEXT NOT NULL DEFAULT '',
            contacto TEXT NOT NULL DEFAULT '',
            telefono TEXT NOT NULL DEFAULT '',
            email TEXT NOT NULL DEFAULT '',
            direccion TEXT NOT NULL DEFAULT '',
            notas TEXT NOT NULL DEFAULT '',
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS client_projects (
            id TEXT PRIMARY KEY,
            client_id TEXT NOT NULL,
            project_key TEXT NOT NULL UNIQUE,
            project_path TEXT NOT NULL DEFAULT '',
            project_name TEXT NOT NULL DEFAULT '',
            status TEXT NOT NULL DEFAULT 'Borrador',
            total_venta_uf REAL NOT NULL DEFAULT 0,
            modified_at TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            FOREIGN KEY(client_id) REFERENCES clients(id) ON DELETE CASCADE
        );

        CREATE INDEX IF NOT EXISTS idx_clients_name ON clients(nombre COLLATE NOCASE);
        CREATE INDEX IF NOT EXISTS idx_client_projects_client ON client_projects(client_id);
        CREATE INDEX IF NOT EXISTS idx_client_projects_modified ON client_projects(modified_at);
        """;

    private static void MigrateToEncryption(SqliteConnection cn, SqliteTransaction? tx)
    {
        using var select = cn.CreateCommand();
        select.Transaction = tx;
        select.CommandText = "SELECT id, rut, contacto, telefono, email, direccion, notas FROM clients;";
        using var reader = select.ExecuteReader();
        while (reader.Read())
        {
            string id = reader.GetString(0);
            string rut = CrmDataProtector.Protect(ReadText(reader, 1));
            string contacto = CrmDataProtector.Protect(ReadText(reader, 2));
            string telefono = CrmDataProtector.Protect(ReadText(reader, 3));
            string email = CrmDataProtector.Protect(ReadText(reader, 4));
            string direccion = CrmDataProtector.Protect(ReadText(reader, 5));
            string notas = CrmDataProtector.Protect(ReadText(reader, 6));

            using var update = cn.CreateCommand();
            update.Transaction = tx;
            update.CommandText = """
                UPDATE clients SET rut = $rut, contacto = $contacto, telefono = $telefono,
                    email = $email, direccion = $direccion, notas = $notas
                WHERE id = $id;
                """;
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$rut", rut);
            update.Parameters.AddWithValue("$contacto", contacto);
            update.Parameters.AddWithValue("$telefono", telefono);
            update.Parameters.AddWithValue("$email", email);
            update.Parameters.AddWithValue("$direccion", direccion);
            update.Parameters.AddWithValue("$notas", notas);
            update.ExecuteNonQuery();
        }
    }

    private static void Execute(SqliteConnection cn, SqliteTransaction? tx, string sql)
    {
        using var cmd = cn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static string CleanName(string name)
    {
        return string.Join(" ", (name ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
    }

    private static string NormalizeName(string value)
    {
        string clean = CleanName(value).Normalize(NormalizationForm.FormD);
        var chars = clean.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray();
        return new string(chars).Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }

    private static string Trim(string? value) => (value ?? "").Trim();

    private static string ReadText(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? "" : reader.GetString(index);

    private static int ReadInt(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? 0 : Convert.ToInt32(reader.GetValue(index), CultureInfo.InvariantCulture);

    private static decimal ReadDecimal(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? 0m : Convert.ToDecimal(reader.GetValue(index), CultureInfo.InvariantCulture);

    private static DateTime ReadDate(SqliteDataReader reader, int index)
    {
        string raw = ReadText(reader, index);
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value))
            return value.ToLocalTime();
        return DateTime.MinValue;
    }
}

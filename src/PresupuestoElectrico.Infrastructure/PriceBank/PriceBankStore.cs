using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

/// <summary>
/// Banco de precios central, persistente y compartido entre todos los proyectos.
/// Vive fuera de cada .pepro en %LOCALAPPDATA%\PresupuestoElectricoPRO\banco_precios.db,
/// igual que el CRM. La clave es el código de material normalizado.
/// </summary>
public sealed class PriceBankStore : IPriceBankStore
{
    private const int LatestSchemaVersion = 1;
    private readonly string databasePath;

    public PriceBankStore(string? databasePath = null)
    {
        this.databasePath = string.IsNullOrWhiteSpace(databasePath) ? GetDefaultDatabasePath() : databasePath;
    }

    public string DatabasePath => databasePath;

    public IReadOnlyList<PriceBankEntry> GetAll()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT codigo, descripcion, unidad, categoria, mat_uf, mo_uf, moneda, proveedor, marca, fecha_precio, origen_precio, proyecto_origen, actualizado_en FROM price_bank ORDER BY codigo;";
        return ReadAll(cmd);
    }

    public PriceBankEntry? GetByCodigo(string codigo)
    {
        string code = (codigo ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(code)) return null;

        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT codigo, descripcion, unidad, categoria, mat_uf, mo_uf, moneda, proveedor, marca, fecha_precio, origen_precio, proyecto_origen, actualizado_en FROM price_bank WHERE codigo = $c;";
        cmd.Parameters.AddWithValue("$c", code);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public IReadOnlyList<PriceBankEntry> Search(string text)
    {
        string q = (text ?? "").Trim();
        if (string.IsNullOrEmpty(q)) return GetAll();

        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT codigo, descripcion, unidad, categoria, mat_uf, mo_uf, moneda, proveedor, marca, fecha_precio, origen_precio, proyecto_origen, actualizado_en FROM price_bank WHERE codigo LIKE $q OR UPPER(descripcion) LIKE $q OR UPPER(categoria) LIKE $q ORDER BY codigo;";
        cmd.Parameters.AddWithValue("$q", "%" + q.ToUpperInvariant() + "%");
        return ReadAll(cmd);
    }

    /// <summary>Inserta o actualiza una entrada (upsert por código).</summary>
    public void Upsert(PriceBankEntry entry)
    {
        if (entry == null) return;
        using var cn = Open();
        using var tx = cn.BeginTransaction();
        try
        {
            UpsertCore(cn, tx, entry);
            tx.Commit();
        }
        catch (Exception ex)
        {
            AppLog.Error("BancoPrecios", $"Falló el upsert del código '{entry.Codigo}'", ex);
            tx.Rollback();
            throw;
        }
    }

    /// <summary>Upsert masivo en una sola transacción (importar un proyecto al banco).</summary>
    public int UpsertMany(IEnumerable<PriceBankEntry> entries)
    {
        if (entries == null) return 0;
        using var cn = Open();
        using var tx = cn.BeginTransaction();
        int count = 0;
        try
        {
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Codigo)) continue;
                UpsertCore(cn, tx, entry);
                count++;
            }
            tx.Commit();
            return count;
        }
        catch (Exception ex)
        {
            AppLog.Error("BancoPrecios", "Falló el upsert masivo de precios; se revierte la transacción", ex);
            tx.Rollback();
            throw;
        }
    }

    public int Count()
    {
        using var cn = Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM price_bank;";
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private void UpsertCore(SqliteConnection cn, SqliteTransaction tx, PriceBankEntry entry)
    {
        using var cmd = cn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO price_bank (codigo, descripcion, unidad, categoria, mat_uf, mo_uf, moneda, proveedor, marca, fecha_precio, origen_precio, proyecto_origen, actualizado_en)
            VALUES ($codigo, $descripcion, $unidad, $categoria, $mat, $mo, $moneda, $proveedor, $marca, $fecha, $origen, $proyecto, $actualizado)
            ON CONFLICT(codigo) DO UPDATE SET
                descripcion = excluded.descripcion,
                unidad = excluded.unidad,
                categoria = excluded.categoria,
                mat_uf = excluded.mat_uf,
                mo_uf = excluded.mo_uf,
                moneda = excluded.moneda,
                proveedor = excluded.proveedor,
                marca = excluded.marca,
                fecha_precio = excluded.fecha_precio,
                origen_precio = excluded.origen_precio,
                proyecto_origen = excluded.proyecto_origen,
                actualizado_en = excluded.actualizado_en;
            """;
        cmd.Parameters.AddWithValue("$codigo", (entry.Codigo ?? "").Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("$descripcion", entry.Descripcion ?? "");
        cmd.Parameters.AddWithValue("$unidad", entry.Unidad ?? "");
        cmd.Parameters.AddWithValue("$categoria", entry.Categoria ?? "");
        cmd.Parameters.AddWithValue("$mat", entry.MatUf);
        cmd.Parameters.AddWithValue("$mo", entry.MoUf);
        cmd.Parameters.AddWithValue("$moneda", string.IsNullOrWhiteSpace(entry.MonedaPrecio) ? "UF" : entry.MonedaPrecio);
        cmd.Parameters.AddWithValue("$proveedor", entry.Proveedor ?? "");
        cmd.Parameters.AddWithValue("$marca", entry.Marca ?? "");
        cmd.Parameters.AddWithValue("$fecha", entry.FechaPrecio.ToString("o", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$origen", string.IsNullOrWhiteSpace(entry.OrigenPrecio) ? "Banco de precios" : entry.OrigenPrecio);
        cmd.Parameters.AddWithValue("$proyecto", entry.ProyectoOrigen ?? "");
        cmd.Parameters.AddWithValue("$actualizado", AppClock.Now.ToString("o", CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();
    }

    private static List<PriceBankEntry> ReadAll(SqliteCommand cmd)
    {
        var list = new List<PriceBankEntry>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(Map(reader));
        return list;
    }

    private static PriceBankEntry Map(SqliteDataReader r) => new()
    {
        Codigo = ReadText(r, 0),
        Descripcion = ReadText(r, 1),
        Unidad = ReadText(r, 2),
        Categoria = ReadText(r, 3),
        MatUf = ReadDecimal(r, 4),
        MoUf = ReadDecimal(r, 5),
        MonedaPrecio = ReadText(r, 6),
        Proveedor = ReadText(r, 7),
        Marca = ReadText(r, 8),
        FechaPrecio = ReadDate(r, 9),
        OrigenPrecio = ReadText(r, 10),
        ProyectoOrigen = ReadText(r, 11),
        ActualizadoEn = ReadDate(r, 12)
    };

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var cn = new SqliteConnection($"Data Source={DatabasePath}");
        cn.Open();
        EnsureSchema(cn);
        return cn;
    }

    private static string GetDefaultDatabasePath()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(root)) root = AppContext.BaseDirectory;
        return Path.Combine(root, "PresupuestoElectricoPRO", "banco_precios.db");
    }

    private static void EnsureSchema(SqliteConnection cn)
    {
        using var pragma = cn.CreateCommand();
        pragma.CommandText = "PRAGMA user_version;";
        int version = Convert.ToInt32(pragma.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (version >= LatestSchemaVersion) return;

        using var tx = cn.BeginTransaction();
        try
        {
            Execute(cn, tx, """
                CREATE TABLE IF NOT EXISTS price_bank (
                    codigo TEXT PRIMARY KEY,
                    descripcion TEXT NOT NULL DEFAULT '',
                    unidad TEXT NOT NULL DEFAULT '',
                    categoria TEXT NOT NULL DEFAULT '',
                    mat_uf REAL NOT NULL DEFAULT 0,
                    mo_uf REAL NOT NULL DEFAULT 0,
                    moneda TEXT NOT NULL DEFAULT 'UF',
                    proveedor TEXT NOT NULL DEFAULT '',
                    marca TEXT NOT NULL DEFAULT '',
                    fecha_precio TEXT NOT NULL DEFAULT '',
                    origen_precio TEXT NOT NULL DEFAULT '',
                    proyecto_origen TEXT NOT NULL DEFAULT '',
                    actualizado_en TEXT NOT NULL DEFAULT ''
                );
                CREATE INDEX IF NOT EXISTS idx_price_bank_desc ON price_bank(descripcion COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS idx_price_bank_cat ON price_bank(categoria COLLATE NOCASE);
                """);
            Execute(cn, tx, $"PRAGMA user_version = {LatestSchemaVersion};");
            tx.Commit();
        }
        catch (Exception ex)
        {
            AppLog.Critical("BancoPrecios", "Falló la creación del esquema del banco de precios; se revierte", ex);
            tx.Rollback();
            throw;
        }
    }

    private static void Execute(SqliteConnection cn, SqliteTransaction? tx, string sql)
    {
        using var cmd = cn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static string ReadText(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? "" : reader.GetString(index);

    private static decimal ReadDecimal(SqliteDataReader reader, int index) => reader.IsDBNull(index) ? 0m : Convert.ToDecimal(reader.GetValue(index), CultureInfo.InvariantCulture);

    private static DateTime ReadDate(SqliteDataReader reader, int index)
    {
        string raw = ReadText(reader, index);
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value))
            return value.ToLocalTime();
        return DateTime.MinValue;
    }
}

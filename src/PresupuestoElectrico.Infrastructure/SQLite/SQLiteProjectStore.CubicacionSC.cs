using System;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static partial class SQLiteProjectStore
{
    private static void InsertCubicacionSC(SqliteConnection connection, SqliteTransaction transaction, System.Collections.Generic.List<CuadroCargaSCRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_sc (id, sort_order, nombre, json, updated_at)
            VALUES ($id, $sort_order, $nombre, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                nombre = excluded.nombre,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$nombre"].Value = row.Nombre ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionScConfig(SqliteConnection connection, SqliteTransaction transaction, CubicacionScConfig config, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_sc_config (id, json, updated_at)
            VALUES (1, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(config, JsonOptions));
        cmd.Parameters.AddWithValue("$updated_at", now);
        cmd.ExecuteNonQuery();
    }

    private static CubicacionScConfig ReadCubicacionScConfig(SqliteConnection connection)
    {
        if (!TableExistsStatic(connection, "cubicacion_sc_config")) return CubicacionScConfig.Default();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT json FROM cubicacion_sc_config WHERE id = 1;";
        object? value = cmd.ExecuteScalar();
        if (value == null || value == DBNull.Value) return CubicacionScConfig.Default();

        var config = JsonSerializer.Deserialize<CubicacionScConfig>(Convert.ToString(value) ?? "{}", JsonOptions);
        return config ?? CubicacionScConfig.Default();
    }
}

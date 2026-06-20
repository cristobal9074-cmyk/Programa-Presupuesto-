using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static partial class SQLiteProjectStore
{
    private static void InsertZonas(SqliteConnection connection, SqliteTransaction transaction, List<ZonaProyecto> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO zonas (id, sort_order, json, updated_at)
            VALUES ($id, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertMediciones(SqliteConnection connection, SqliteTransaction transaction, List<MeasurementLineRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO mediciones (id, item_id, cubicacion_row_id, zona_offset, sort_order, json, updated_at)
            VALUES ($id, $item_id, $cubicacion_row_id, $zona_offset, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                item_id = excluded.item_id,
                cubicacion_row_id = excluded.cubicacion_row_id,
                zona_offset = excluded.zona_offset,
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$cubicacion_row_id", SqliteType.Text);
        cmd.Parameters.Add("$zona_offset", SqliteType.Integer);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$cubicacion_row_id"].Value = row.CubicacionRowId ?? "";
            cmd.Parameters["$zona_offset"].Value = row.ZonaOffset;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static List<ZonaProyecto> ReadZonas(SqliteConnection connection)
        => ReadJsonRows<ZonaProyecto>(connection, "SELECT json FROM zonas ORDER BY sort_order, id;");

    private static List<MeasurementLineRow> ReadMediciones(SqliteConnection connection)
        => ReadJsonRows<MeasurementLineRow>(connection, "SELECT json FROM mediciones ORDER BY sort_order, id;");
}

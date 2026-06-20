using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

[System.Obsolete("Legacy. Calculadora fue retirada. Solo se mantiene para compatibilidad con proyectos existentes.")]
internal static class SqliteCalcStore
{
    internal static void Save(SqliteConnection connection, SqliteTransaction transaction, List<CalcCellRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO calculadora (row_idx, col_idx, value, updated_at)
            VALUES ($row_idx, $col_idx, $value, $updated_at)
            ON CONFLICT(row_idx, col_idx) DO UPDATE SET
                value = excluded.value,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$row_idx", SqliteType.Integer);
        cmd.Parameters.Add("$col_idx", SqliteType.Integer);
        cmd.Parameters.Add("$value", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        foreach (var row in rows)
        {
            cmd.Parameters["$row_idx"].Value = row.Row;
            cmd.Parameters["$col_idx"].Value = row.Col;
            cmd.Parameters["$value"].Value = row.Value ?? "";
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    internal static void DeleteMissing(SqliteConnection connection, SqliteTransaction transaction, List<CalcCellRow> rows)
    {
        var current = rows
            .Select(x => $"{x.Row}:{x.Col}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existing = new List<(int Row, int Col)>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = "SELECT row_idx, col_idx FROM calculadora;";
            using var reader = read.ExecuteReader();
            while (reader.Read())
                existing.Add((reader.GetInt32(0), reader.GetInt32(1)));
        }

        using var delete = connection.CreateCommand();
        delete.Transaction = transaction;
        delete.CommandText = "DELETE FROM calculadora WHERE row_idx = $row_idx AND col_idx = $col_idx;";
        delete.Parameters.Add("$row_idx", SqliteType.Integer);
        delete.Parameters.Add("$col_idx", SqliteType.Integer);
        delete.Prepare();

        foreach (var cell in existing)
        {
            if (current.Contains($"{cell.Row}:{cell.Col}")) continue;
            delete.Parameters["$row_idx"].Value = cell.Row;
            delete.Parameters["$col_idx"].Value = cell.Col;
            delete.ExecuteNonQuery();
        }
    }

    internal static List<CalcCellRow> Load(SqliteConnection connection)
    {
        var rows = new List<CalcCellRow>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT row_idx, col_idx, value FROM calculadora ORDER BY row_idx, col_idx;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new CalcCellRow
            {
                Row = reader.GetInt32(0),
                Col = reader.GetInt32(1),
                Value = reader.GetString(2)
            });
        }
        return rows;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static partial class SQLiteProjectStore
{
    private static void InsertCubicacion(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion (id, sort_order, item_id, codigo, descripcion, unidad, cantidad, mat_uf, mo_uf, area, json, updated_at)
            VALUES ($id, $sort_order, $item_id, $codigo, $descripcion, $unidad, $cantidad, $mat_uf, $mo_uf, $area, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                item_id = excluded.item_id,
                codigo = excluded.codigo,
                descripcion = excluded.descripcion,
                unidad = excluded.unidad,
                cantidad = excluded.cantidad,
                mat_uf = excluded.mat_uf,
                mo_uf = excluded.mo_uf,
                area = excluded.area,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$codigo", SqliteType.Text);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad", SqliteType.Text);
        cmd.Parameters.Add("$cantidad", SqliteType.Real);
        cmd.Parameters.Add("$mat_uf", SqliteType.Real);
        cmd.Parameters.Add("$mo_uf", SqliteType.Real);
        cmd.Parameters.Add("$area", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$codigo"].Value = row.Codigo ?? "";
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad"].Value = row.Unidad ?? "";
            cmd.Parameters["$cantidad"].Value = (double)row.Cantidad;
            cmd.Parameters["$mat_uf"].Value = (double)row.MatUf;
            cmd.Parameters["$mo_uf"].Value = (double)row.MoUf;
            cmd.Parameters["$area"].Value = row.Area ?? "General";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertPlantillas(SqliteConnection connection, SqliteTransaction transaction, List<TemplateRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO plantillas (nombre, sort_order, descripcion, unidad_base, area, json, updated_at)
            VALUES ($nombre, $sort_order, $descripcion, $unidad_base, $area, $json, $updated_at)
            ON CONFLICT(nombre) DO UPDATE SET
                sort_order = excluded.sort_order,
                descripcion = excluded.descripcion,
                unidad_base = excluded.unidad_base,
                area = excluded.area,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad_base", SqliteType.Text);
        cmd.Parameters.Add("$area", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            string name = string.IsNullOrWhiteSpace(row.Nombre) ? $"Plantilla {i + 1}" : row.Nombre.Trim();
            while (!used.Add(name)) name = name + "_" + used.Count.ToString("000");
            row.Nombre = name;

            cmd.Parameters["$nombre"].Value = row.Nombre;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad_base"].Value = row.UnidadBase ?? "";
            cmd.Parameters["$area"].Value = row.Area ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertConjuntosElectricos(SqliteConnection connection, SqliteTransaction transaction, List<ConjuntoElectricoRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO conjuntos_electricos (id, sort_order, codigo, nombre, tipo, json, updated_at)
            VALUES ($id, $sort_order, $codigo, $nombre, $tipo, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                codigo = excluded.codigo,
                nombre = excluded.nombre,
                tipo = excluded.tipo,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$codigo", SqliteType.Text);
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$tipo", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$codigo"].Value = row.Codigo ?? "";
            cmd.Parameters["$nombre"].Value = row.Nombre ?? "";
            cmd.Parameters["$tipo"].Value = row.TipoConjunto ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionComposition(SqliteConnection connection, SqliteTransaction transaction, ProjectFileData data, string now)
    {
        var recursos = data.CubicacionRecursos ?? new List<CubicacionRecursoRow>();
        InsertCubicacionRecursos(connection, transaction, recursos, now);
        DeleteMissingKeys(connection, transaction, "cubicacion_recursos", "id", recursos.Select(x => x.Id));

        var zonas = data.CubicacionZonaCantidades ?? new List<CubicacionZonaCantidadRow>();
        InsertCubicacionZonaCantidades(connection, transaction, zonas, now);
        DeleteMissingKeys(connection, transaction, "cubicacion_zona_cantidades", "id", zonas.Select(x => x.Id));

        var valorizaciones = data.CubicacionValorizaciones ?? new List<CubicacionValorizacionRow>();
        InsertCubicacionValorizaciones(connection, transaction, valorizaciones, now);
        DeleteMissingKeys(connection, transaction, "cubicacion_valorizaciones", "id", valorizaciones.Select(x => x.Id));

        var links = data.PartidaApuVinculos ?? new List<PartidaApuVinculoRow>();
        InsertPartidaApuVinculos(connection, transaction, links, now);
        DeleteMissingKeys(connection, transaction, "partida_apu_vinculos", "item_id", links.Select(x => x.ItemId));
    }

    private static void InsertCubicacionRecursos(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionRecursoRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_recursos (id, item_id, sort_order, json, updated_at)
            VALUES ($id, $item_id, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                item_id = excluded.item_id,
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionZonaCantidades(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionZonaCantidadRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_zona_cantidades (id, recurso_id, item_id, sort_order, json, updated_at)
            VALUES ($id, $recurso_id, $item_id, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                recurso_id = excluded.recurso_id,
                item_id = excluded.item_id,
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$recurso_id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$recurso_id"].Value = row.RecursoId ?? "";
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionValorizaciones(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionValorizacionRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_valorizaciones (id, recurso_id, item_id, json, updated_at)
            VALUES ($id, $recurso_id, $item_id, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                recurso_id = excluded.recurso_id,
                item_id = excluded.item_id,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$recurso_id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$recurso_id"].Value = row.RecursoId ?? "";
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertPartidaApuVinculos(SqliteConnection connection, SqliteTransaction transaction, List<PartidaApuVinculoRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO partida_apu_vinculos (item_id, apu_id, json, updated_at)
            VALUES ($item_id, $apu_id, $json, $updated_at)
            ON CONFLICT(item_id) DO UPDATE SET
                apu_id = excluded.apu_id,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$apu_id", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.ItemId)) continue;
            cmd.Parameters["$item_id"].Value = row.ItemId;
            cmd.Parameters["$apu_id"].Value = row.ApuId ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }
}

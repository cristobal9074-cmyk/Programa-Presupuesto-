using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static partial class SQLiteProjectStore
{
    private static void InsertVersiones(SqliteConnection connection, SqliteTransaction transaction, List<BudgetVersionRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO versiones (id, sort_order, codigo, nombre, estado, json, updated_at)
            VALUES ($id, $sort_order, $codigo, $nombre, $estado, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                codigo = excluded.codigo,
                nombre = excluded.nombre,
                estado = excluded.estado,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$codigo", SqliteType.Text);
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$estado", SqliteType.Text);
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
            cmd.Parameters["$estado"].Value = row.Estado ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertApus(SqliteConnection connection, SqliteTransaction transaction, List<ApuRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO apu (id, sort_order, item_id, descripcion, unidad, precio_unit_uf, estado, fuente_precio, proveedor, fecha_precio, json, updated_at)
            VALUES ($id, $sort_order, $item_id, $descripcion, $unidad, $precio_unit_uf, $estado, $fuente_precio, $proveedor, $fecha_precio, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                item_id = excluded.item_id,
                descripcion = excluded.descripcion,
                unidad = excluded.unidad,
                precio_unit_uf = excluded.precio_unit_uf,
                estado = excluded.estado,
                fuente_precio = excluded.fuente_precio,
                proveedor = excluded.proveedor,
                fecha_precio = excluded.fecha_precio,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad", SqliteType.Text);
        cmd.Parameters.Add("$precio_unit_uf", SqliteType.Real);
        cmd.Parameters.Add("$estado", SqliteType.Text);
        cmd.Parameters.Add("$fuente_precio", SqliteType.Text);
        cmd.Parameters.Add("$proveedor", SqliteType.Text);
        cmd.Parameters.Add("$fecha_precio", SqliteType.Text);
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
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad"].Value = row.Unidad ?? "";
            cmd.Parameters["$precio_unit_uf"].Value = (double)row.PrecioUnitUf;
            cmd.Parameters["$estado"].Value = row.Estado ?? EstadoRecurso.OK;
            cmd.Parameters["$fuente_precio"].Value = row.FuentePrecio ?? "";
            cmd.Parameters["$proveedor"].Value = row.Proveedor ?? "";
            cmd.Parameters["$fecha_precio"].Value = (row.FechaPrecio == DateTime.MinValue ? DateTime.Today : row.FechaPrecio).ToString("yyyy-MM-dd");
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertOrdenesCambio(SqliteConnection connection, SqliteTransaction transaction, List<ChangeOrderRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO ordenes_cambio (id, sort_order, numero, titulo, estado, delta_costo_uf, delta_venta_uf, json, updated_at)
            VALUES ($id, $sort_order, $numero, $titulo, $estado, $delta_costo_uf, $delta_venta_uf, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                numero = excluded.numero,
                titulo = excluded.titulo,
                estado = excluded.estado,
                delta_costo_uf = excluded.delta_costo_uf,
                delta_venta_uf = excluded.delta_venta_uf,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$numero", SqliteType.Text);
        cmd.Parameters.Add("$titulo", SqliteType.Text);
        cmd.Parameters.Add("$estado", SqliteType.Text);
        cmd.Parameters.Add("$delta_costo_uf", SqliteType.Real);
        cmd.Parameters.Add("$delta_venta_uf", SqliteType.Real);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            if (string.IsNullOrWhiteSpace(row.Numero)) row.Numero = $"OC-{i + 1:000}";
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$numero"].Value = row.Numero ?? "";
            cmd.Parameters["$titulo"].Value = row.Titulo ?? "";
            cmd.Parameters["$estado"].Value = row.Estado ?? EstadoPartida.Borrador;
            cmd.Parameters["$delta_costo_uf"].Value = (double)row.DeltaCostoUf;
            cmd.Parameters["$delta_venta_uf"].Value = (double)row.DeltaVentaUf;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }
}
